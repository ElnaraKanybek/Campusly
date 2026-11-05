using CampusMarketplace.Api.Authorization;
using CampusMarketplace.Api.Contracts;
using CampusMarketplace.Data.Repositories;
using CampusMarketplace.Domain.Entities;
using CampusMarketplace.Domain.Exceptions;
using CampusMarketplace.Domain.Services;

namespace CampusMarketplace.Api.Services
{
    public sealed class UserService(IUserRepository repository, ICurrentUser currentUser) : IUserService
    {
        public async Task<List<UserProfile>> GetAll(string? email)
        {
            if (string.IsNullOrWhiteSpace(email))
            {
                return await repository.GetAllActive();
            }

            var user = await repository.GetByEmail(UserRules.NormalizeEmail(email));
            return user is { IsActive: true } ? [user] : [];
        }

        public async Task<UserProfile?> GetById(Guid id)
        {
            var user = await repository.GetById(id);

            // Inactive users are reported as missing so other services treat them as non-existent.
            return user is { IsActive: true } ? user : null;
        }

        public async Task<UserProfile?> GetCurrent()
        {
            var user = await repository.GetBySubject(currentUser.Subject);
            return user is { IsActive: true } ? user : null;
        }

        public async Task<UserProfile> RequireCurrent()
        {
            return await GetCurrent()
                ?? throw new NotFoundException("You don't have a profile yet. Create one with POST /api/users first.");
        }

        public async Task<UserProfile> Create(CreateUserRequest request)
        {
            UserRules.ValidateProfile(request.FirstName, request.LastName, request.Campus, request.PhoneNumber, request.Bio);
            var userId = currentUser.UserId;
            var tokenEmail = currentUser.Email ?? throw new UnauthorizedAccessException("The sign-in token has no email claim.");
            UserRules.ValidateEmail(tokenEmail);

            var subject = currentUser.Subject;
            if (await repository.GetBySubject(subject) is not null || await repository.GetById(userId) is not null)
            {
                throw new ConflictException("You already have a profile.");
            }

            var email = UserRules.NormalizeEmail(tokenEmail);
            if (await repository.GetByEmail(email) is not null)
            {
                throw new ConflictException($"A user with email '{email}' already exists.");
            }

            var now = DateTime.UtcNow;
            var user = new UserProfile
            {
                Id = userId,
                IdentitySubject = subject,
                Email = email,
                FirstName = request.FirstName.Trim(),
                LastName = request.LastName.Trim(),
                Campus = request.Campus.Trim(),
                PhoneNumber = TrimToNull(request.PhoneNumber),
                Bio = TrimToNull(request.Bio),
                IsActive = true,
                CreatedAt = now,
                UpdatedAt = now
            };

            await repository.Add(user);
            return user;
        }

        public async Task<UserProfile?> Update(Guid id, UpdateUserRequest request)
        {
            UserRules.ValidateProfile(request.FirstName, request.LastName, request.Campus, request.PhoneNumber, request.Bio);

            var user = await GetById(id);
            if (user is null)
            {
                return null;
            }

            UserRules.EnsureSelf(user, currentUser.UserId);

            user.FirstName = request.FirstName.Trim();
            user.LastName = request.LastName.Trim();
            user.Campus = request.Campus.Trim();
            user.PhoneNumber = TrimToNull(request.PhoneNumber);
            user.Bio = TrimToNull(request.Bio);
            user.UpdatedAt = DateTime.UtcNow;

            await repository.Update(user);
            return user;
        }

        public async Task<bool> Delete(Guid id)
        {
            var user = await GetById(id);
            if (user is null)
            {
                return false;
            }

            UserRules.EnsureSelf(user, currentUser.UserId);

            user.IsActive = false;
            user.UpdatedAt = DateTime.UtcNow;
            await repository.Update(user);
            return true;
        }

        private static string? TrimToNull(string? value)
        {
            return string.IsNullOrWhiteSpace(value) ? null : value.Trim();
        }
    }
}
