using CampusMarketplace.Domain.Entities;
using CampusMarketplace.Domain.Exceptions;
using System.Net.Mail;

namespace CampusMarketplace.Domain.Services
{
    public static class UserRules
    {
        public static void ValidateProfile(string firstName, string lastName, string campus, string? phoneNumber, string? bio)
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

        public static void ValidateEmail(string? email)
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

        public static string NormalizeEmail(string email)
        {
            return email.Trim().ToLowerInvariant();
        }

        public static void EnsureSelf(UserProfile user, Guid actingUserId)
        {
            if (user.Id != actingUserId)
            {
                throw new ForbiddenException("You can only change your own profile.");
            }
        }
    }
}
