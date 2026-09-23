using System.Net.Mail;
using CampusMarketplace.Api.DTOs;
using CampusMarketplace.Api.Exceptions;
using CampusMarketplace.Api.Models;
using CampusMarketplace.Api.Repositories;

namespace CampusMarketplace.Api.Services
{
    public sealed class UserService(IUserRepository repository) : IUserService
    {
        public async Task<List<UserProfile>> GetAll(string? email)
        {
            if (string.IsNullOrWhiteSpace(email))
            {
                return await repository.GetAllActive();
            }

            var user = await repository.GetByEmail(NormalizeEmail(email));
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
            Validate(request.FirstName, request.LastName, request.Campus, request.PhoneNumber, request.Bio);
            ValidateEmail(request.Email);

            var email = NormalizeEmail(request.Email);
            if (await repository.GetByEmail(email) is not null)
            {
                throw new ConflictException($"A user with email '{email}' already exists.");
            }

            var now = DateTime.UtcNow;
            var user = new UserProfile
            {
                Id = Guid.NewGuid(),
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
            Validate(request.FirstName, request.LastName, request.Campus, request.PhoneNumber, request.Bio);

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

        private static void Validate(string firstName, string lastName, string campus, string? phoneNumber, string? bio)
        {
            if (string.IsNullOrWhiteSpace(firstName) || firstName.Trim().Length > 50)
            {
                throw new InvalidOperationException("First name is required and cannot exceed 50 characters.");
            }

            if (string.IsNullOrWhiteSpace(lastName) || lastName.Trim().Length > 50)
            {
                throw new InvalidOperationException("Last name is required and cannot exceed 50 characters.");
            }

            if (string.IsNullOrWhiteSpace(campus) || campus.Trim().Length > 50)
            {
                throw new InvalidOperationException("Campus is required and cannot exceed 50 characters.");
            }

            if (phoneNumber is not null && phoneNumber.Trim().Length > 20)
            {
                throw new InvalidOperationException("Phone number cannot exceed 20 characters.");
            }

            if (bio is not null && bio.Trim().Length > 500)
            {
                throw new InvalidOperationException("Bio cannot exceed 500 characters.");
            }
        }

        private static void ValidateEmail(string email)
        {
            if (string.IsNullOrWhiteSpace(email) || email.Trim().Length > 256)
            {
                throw new InvalidOperationException("Email is required and cannot exceed 256 characters.");
            }

            if (!MailAddress.TryCreate(email.Trim(), out var address) || address.Address != email.Trim())
            {
                throw new InvalidOperationException("Email is not a valid email address.");
            }
        }

        private static string NormalizeEmail(string email)
        {
            return email.Trim().ToLowerInvariant();
        }

        private static string? TrimToNull(string? value)
        {
            return string.IsNullOrWhiteSpace(value) ? null : value.Trim();
        }
    }
}
