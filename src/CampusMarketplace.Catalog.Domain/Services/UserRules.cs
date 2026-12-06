using System.Net.Mail;
using CampusMarketplace.Catalog.Domain.Entities;
using CampusMarketplace.Catalog.Domain.Exceptions;

namespace CampusMarketplace.Catalog.Domain.Services
{
    public static class UserRules
    {
        public static void ValidateRegistration(string email, string password, string firstName, string lastName, string campus)
        {
            if (!IsValidEmail(email))
            {
                throw new InvalidOperationException("A valid email address is required.");
            }

            ValidatePassword(password);
            ValidateNames(firstName, lastName, campus);
        }

        public static void ValidateProfile(string firstName, string lastName, string campus, string? phoneNumber, string? bio)
        {
            ValidateNames(firstName, lastName, campus);

            if (phoneNumber is not null && phoneNumber.Trim().Length > 20)
            {
                throw new InvalidOperationException("Phone number cannot exceed 20 characters.");
            }

            if (bio is not null && bio.Trim().Length > 500)
            {
                throw new InvalidOperationException("Bio cannot exceed 500 characters.");
            }
        }

        public static void ValidateNames(string firstName, string lastName, string campus)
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
        }

        public static void EnsureSelf(UserProfile user, Guid actingUserId)
        {
            if (actingUserId == Guid.Empty || user.Id != actingUserId)
            {
                throw new ForbiddenException("You can only change your own profile.");
            }
        }

        public static void ValidateEmail(string email)
        {
            if (string.IsNullOrWhiteSpace(email) || email.Trim().Length > 256)
            {
                throw new InvalidOperationException("Email is required and cannot exceed 256 characters.");
            }

            if (!IsValidEmail(email))
            {
                throw new InvalidOperationException("Email is not a valid email address.");
            }
        }

        public static bool IsValidEmail(string? email)
        {
            return !string.IsNullOrWhiteSpace(email) && email.Trim().Length <= 256
                && MailAddress.TryCreate(email.Trim(), out var address) && address.Address == email.Trim();
        }

        public static void ValidatePassword(string password)
        {
            if (string.IsNullOrEmpty(password) || password.Length < 8 || password.Length > 100)
            {
                throw new InvalidOperationException("Password must be between 8 and 100 characters.");
            }
        }

        public static string NormalizeEmail(string email)
        {
            return email.Trim().ToLowerInvariant();
        }
    }
}
