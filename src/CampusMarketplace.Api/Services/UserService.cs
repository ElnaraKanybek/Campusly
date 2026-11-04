using CampusMarketplace.Api.Authorization;
using CampusMarketplace.Api.Contracts;
using CampusMarketplace.Data.Repositories;
using CampusMarketplace.Domain.Entities;
using CampusMarketplace.Domain.Exceptions;
using CampusMarketplace.Domain.Services;
using System.Net.Mail;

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

        public async Task<UserProfile> Create(CreateUserRequest request)
        {
            UserRules.ValidateProfile(request.FirstName, request.LastName, request.Campus, request.PhoneNumber, request.Bio);
            var userId = currentUser.UserId;
            var tokenEmail = currentUser.Email ?? throw new UnauthorizedAccessException("The sign-in token has no email claim.");
            UserRules.ValidateEmail(tokenEmail);

            if (await repository.GetById(userId) is not null)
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
