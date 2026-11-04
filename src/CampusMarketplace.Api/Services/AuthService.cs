using CampusMarketplace.Api.Contracts;
using CampusMarketplace.Data.Repositories;
using CampusMarketplace.Domain.Entities;
using CampusMarketplace.Domain.Exceptions;
using CampusMarketplace.Domain.Services;
using Microsoft.AspNetCore.Identity;
using System.Net.Mail;

namespace CampusMarketplace.Api.Services
{
    public sealed class AuthService(
        ICredentialRepository credentials,
        IRefreshSessionRepository sessions,
        IPasswordResetRepository resets,
        IUserService userService,
        IUnitOfWork unitOfWork,
        ITokenGenerator tokenGenerator,
        IPasswordHasher<UserCredential> passwordHasher,
        IHostEnvironment environment) : IAuthService
    {
        private const string InvalidCredentialsMessage = "Invalid email or password.";
        private const int MaxFailedLogins = 5;
        private static readonly TimeSpan LockoutDuration = TimeSpan.FromMinutes(15);
        private static readonly TimeSpan ResetTokenLifetime = TimeSpan.FromMinutes(30);

        public async Task<UserCredential> Register(RegisterRequest request)
        {
            UserRules.ValidateRegistration(request.Email, request.Password, request.FirstName, request.LastName, request.Campus);

            var email = UserRules.NormalizeEmail(request.Email);
            if (await credentials.GetByEmail(email) is not null)
            {
                throw new ConflictException("An account with this email already exists.");
            }

            // Profile and credential are saved in one transaction, so a failure never leaves half an account.
            return await unitOfWork.InTransaction(async () =>
            {
                var profile = await userService.Create(new CreateUserRequest(
                    email, request.FirstName.Trim(), request.LastName.Trim(), request.Campus.Trim(), request.PhoneNumber?.Trim(), null));

                var credential = new UserCredential
                {
                    Id = Guid.NewGuid(),
                    UserId = profile.Id,
                    Email = email,
                    CreatedAt = DateTime.UtcNow
                };
                credential.PasswordHash = passwordHasher.HashPassword(credential, request.Password);

                await credentials.Add(credential);
                return credential;
            });
        }

        public async Task<AuthTokens> Login(LoginRequest request)
        {
            if (string.IsNullOrWhiteSpace(request.Email) || string.IsNullOrEmpty(request.Password))
            {
                throw new UnauthorizedAccessException(InvalidCredentialsMessage);
            }

            var credential = await credentials.GetByEmail(UserRules.NormalizeEmail(request.Email));
            if (credential is null)
            {
                throw new UnauthorizedAccessException(InvalidCredentialsMessage);
            }

            var now = DateTime.UtcNow;
            if (credential.LockedUntil > now)
            {
                throw new LockedException($"Account is locked until {credential.LockedUntil:u}.");
            }

            var verification = passwordHasher.VerifyHashedPassword(credential, credential.PasswordHash, request.Password);
            if (verification == PasswordVerificationResult.Failed)
            {
                credential.FailedLoginCount++;
                if (credential.FailedLoginCount >= MaxFailedLogins)
                {
                    credential.FailedLoginCount = 0;
                    credential.LockedUntil = now.Add(LockoutDuration);
                    await credentials.Update(credential);
                    throw new LockedException($"Too many failed attempts. Account is locked until {credential.LockedUntil:u}.");
                }

                await credentials.Update(credential);
                throw new UnauthorizedAccessException(InvalidCredentialsMessage);
            }

            if (verification == PasswordVerificationResult.SuccessRehashNeeded)
            {
                credential.PasswordHash = passwordHasher.HashPassword(credential, request.Password);
            }

            credential.FailedLoginCount = 0;
            credential.LockedUntil = null;
            credential.LastLoginAt = now;
            await credentials.Update(credential);

            return await IssueTokens(credential);
        }

        public async Task<AuthTokens> Refresh(RefreshRequest request)
        {
            const string invalidMessage = "Invalid or expired refresh token.";
            if (string.IsNullOrWhiteSpace(request.RefreshToken))
            {
                throw new UnauthorizedAccessException(invalidMessage);
            }

            var now = DateTime.UtcNow;
            var session = await sessions.GetByTokenHash(tokenGenerator.Hash(request.RefreshToken));
            if (session is null || session.RevokedAt is not null || session.ExpiresAt <= now)
            {
                throw new UnauthorizedAccessException(invalidMessage);
            }

            var credential = await credentials.GetByUserId(session.UserId);
            if (credential is null)
            {
                throw new UnauthorizedAccessException(invalidMessage);
            }

            // Rotation: the presented token can never be used again.
            session.RevokedAt = now;
            await sessions.Update(session);

            return await IssueTokens(credential);
        }

        public async Task Logout(LogoutRequest request)
        {
            if (string.IsNullOrWhiteSpace(request.RefreshToken))
            {
                return;
            }

            var session = await sessions.GetByTokenHash(tokenGenerator.Hash(request.RefreshToken));
            if (session is null || session.RevokedAt is not null)
            {
                return;
            }

            session.RevokedAt = DateTime.UtcNow;
            await sessions.Update(session);
        }

        public async Task<string?> RequestPasswordReset(PasswordResetRequest request)
        {
            if (string.IsNullOrWhiteSpace(request.Email))
            {
                return null;
            }

            var credential = await credentials.GetByEmail(UserRules.NormalizeEmail(request.Email));
            if (credential is null)
            {
                return null;
            }

            var rawToken = tokenGenerator.CreateOpaqueToken();
            await resets.Add(new PasswordResetToken
            {
                Id = Guid.NewGuid(),
                UserId = credential.UserId,
                TokenHash = tokenGenerator.Hash(rawToken),
                ExpiresAt = DateTime.UtcNow.Add(ResetTokenLifetime)
            });

            // There is no email service in M1, so the raw token is only exposed in Development.
            return environment.IsDevelopment() ? rawToken : null;
        }

        public async Task ConfirmPasswordReset(PasswordResetConfirmRequest request)
        {
            UserRules.ValidatePassword(request.NewPassword);
            if (string.IsNullOrWhiteSpace(request.Token))
            {
                throw new InvalidOperationException("Invalid or expired reset token.");
            }

            var now = DateTime.UtcNow;
            var reset = await resets.GetByTokenHash(tokenGenerator.Hash(request.Token.Trim()));
            if (reset is null || reset.UsedAt is not null || reset.ExpiresAt <= now)
            {
                throw new InvalidOperationException("Invalid or expired reset token.");
            }

            var credential = await credentials.GetByUserId(reset.UserId)
                ?? throw new InvalidOperationException("Invalid or expired reset token.");

            credential.PasswordHash = passwordHasher.HashPassword(credential, request.NewPassword);
            credential.FailedLoginCount = 0;
            credential.LockedUntil = null;
            await credentials.Update(credential);

            reset.UsedAt = now;
            await resets.Update(reset);

            await sessions.RevokeAllForUser(credential.UserId, now);
        }

        public Task<TokenValidationResult> ValidateToken(ValidateTokenRequest request)
        {
            return tokenGenerator.ValidateAccessToken(request.AccessToken);
        }

        private async Task<AuthTokens> IssueTokens(UserCredential credential)
        {
            var (accessToken, accessExpiresAt) = tokenGenerator.CreateAccessToken(credential);
            var refreshToken = tokenGenerator.CreateOpaqueToken();
            var now = DateTime.UtcNow;

            var session = new RefreshSession
            {
                Id = Guid.NewGuid(),
                UserId = credential.UserId,
                TokenHash = tokenGenerator.Hash(refreshToken),
                CreatedAt = now,
                ExpiresAt = tokenGenerator.RefreshTokenExpiry(now)
            };
            await sessions.Add(session);

            return new AuthTokens
            {
                AccessToken = accessToken,
                AccessTokenExpiresAt = accessExpiresAt,
                RefreshToken = refreshToken,
                RefreshTokenExpiresAt = session.ExpiresAt,
                UserId = credential.UserId
            };
        }
    }
}
