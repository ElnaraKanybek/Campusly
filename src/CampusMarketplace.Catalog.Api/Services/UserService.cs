using CampusMarketplace.Catalog.Api.Authorization;
using CampusMarketplace.Catalog.Api.Contracts;
using CampusMarketplace.Catalog.Data.Repositories;
using CampusMarketplace.Catalog.Data.Storage;
using CampusMarketplace.Catalog.Domain.Entities;
using CampusMarketplace.Catalog.Domain.Exceptions;
using CampusMarketplace.Catalog.Domain.Services;
using Microsoft.AspNetCore.Mvc;

namespace CampusMarketplace.Catalog.Api.Services
{
    public sealed class UserService(
        IUserRepository repository,
        ICurrentUser currentUser,
        [FromKeyedServices(UserService.PictureStorageKey)] IFileStorage pictureStorage,
        IConfiguration configuration) : IUserService
    {
        public const string PictureStorageKey = "profile-pictures";

        private readonly long maxPictureBytes = configuration.GetValue("ProfilePicture:MaxFileSizeBytes", ProfilePictureRules.DefaultMaxBytes);
        private readonly string[] allowedPictureTypes = configuration.GetSection("ProfilePicture:AllowedContentTypes").Get<string[]>() ?? ["image/jpeg", "image/png", "image/webp"];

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

            // A deactivated user can no longer reach their private picture to remove it, so remove it with the account.
            var pictureFileName = user.ProfilePictureFileName;
            user.ProfilePictureFileName = null;
            user.ProfilePictureContentType = null;
            user.IsActive = false;
            user.UpdatedAt = DateTime.UtcNow;
            await repository.Update(user);

            if (pictureFileName is not null)
            {
                await TryDelete(user.Id, pictureFileName);
            }

            return true;
        }

        // Only ever acts on the caller's own profile (resolved from the token), so there is no id to tamper with.
        public async Task<UserProfile> SetProfilePicture(IFormFile file)
        {
            var user = await RequireCurrent();

            var contentType = ProfilePictureRules.NormalizeContentType(file.ContentType);
            ProfilePictureRules.ValidateSize(file.Length, maxPictureBytes);
            ProfilePictureRules.ValidateContentType(contentType, allowedPictureTypes);

            // Bounded by the size check above, so buffering the whole file is safe and lets us validate it end to end.
            var bytes = new byte[file.Length];
            await using (var stream = file.OpenReadStream())
            {
                var read = await stream.ReadAtLeastAsync(bytes, bytes.Length, throwOnEndOfStream: false);
                if (read != bytes.Length)
                {
                    throw new InvalidOperationException($"The file content is not a valid {contentType} image.");
                }
            }

            ProfilePictureRules.Validate(contentType, maxPictureBytes, bytes);

            // A new name per upload: the old file stays readable until the profile row points at the new one.
            var storedFileName = $"{Guid.NewGuid()}{ProfilePictureRules.ExtensionFor(contentType)}";
            var previousFileName = user.ProfilePictureFileName;

            try
            {
                await Storage(() => pictureStorage.Save(user.Id, storedFileName, new MemoryStream(bytes)));
            }
            catch
            {
                // A failed write can leave a truncated file behind; nothing references it, so remove it.
                await TryDelete(user.Id, storedFileName);
                throw;
            }

            user.ProfilePictureFileName = storedFileName;
            user.ProfilePictureContentType = contentType;
            user.UpdatedAt = DateTime.UtcNow;

            try
            {
                await repository.Update(user);
            }
            catch
            {
                await TryDelete(user.Id, storedFileName);
                throw;
            }

            if (previousFileName is not null)
            {
                await TryDelete(user.Id, previousFileName);
            }

            return user;
        }

        public async Task<ProfilePictureContent?> OpenProfilePicture()
        {
            var user = await RequireCurrent();
            if (user.ProfilePictureFileName is null || user.ProfilePictureContentType is null)
            {
                return null;
            }

            var content = await Storage(() => Task.FromResult(pictureStorage.Open(user.Id, user.ProfilePictureFileName)));
            return content is null ? null : new ProfilePictureContent { Content = content, ContentType = user.ProfilePictureContentType };
        }

        public async Task<bool> RemoveProfilePicture()
        {
            var user = await RequireCurrent();
            if (user.ProfilePictureFileName is null)
            {
                return false;
            }

            var storedFileName = user.ProfilePictureFileName;
            user.ProfilePictureFileName = null;
            user.ProfilePictureContentType = null;
            user.UpdatedAt = DateTime.UtcNow;
            await repository.Update(user);

            await TryDelete(user.Id, storedFileName);
            return true;
        }

        // Storage errors can name paths and accounts, so callers only ever see a fixed message.
        private static async Task<T> Storage<T>(Func<Task<T>> operation)
        {
            try
            {
                return await operation();
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
                throw new DependencyUnavailableException("Profile picture storage is unavailable. Try again later.");
            }
        }

        private static async Task Storage(Func<Task> operation)
        {
            await Storage(async () =>
            {
                await operation();
                return true;
            });
        }

        // A leftover file is harmless (nothing references it); failing the request over it would not be.
        private async Task TryDelete(Guid ownerId, string storedFileName)
        {
            try
            {
                await pictureStorage.Delete(ownerId, storedFileName);
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
            }
        }

        private static string? TrimToNull(string? value)
        {
            return string.IsNullOrWhiteSpace(value) ? null : value.Trim();
        }
    }
}
