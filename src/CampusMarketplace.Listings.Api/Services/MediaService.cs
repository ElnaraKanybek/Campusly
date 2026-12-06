using CampusMarketplace.Listings.Api.Authorization;
using CampusMarketplace.Listings.Api.Contracts;
using CampusMarketplace.Listings.Data.Repositories;
using CampusMarketplace.Listings.Data.Storage;
using CampusMarketplace.Listings.Domain.Entities;
using CampusMarketplace.Listings.Domain.Exceptions;
using CampusMarketplace.Listings.Domain.Services;

namespace CampusMarketplace.Listings.Api.Services
{
    public sealed class MediaService(
        IMediaRepository repository,
        IFileStorage fileStorage,
        IListingService listingService,
        IConfiguration configuration,
        ICurrentUser currentUser) : IMediaService
    {
        private readonly long maxFileSizeBytes = configuration.GetValue<long>("Media:MaxFileSizeBytes", 5242880);
        private readonly int maxImagesPerListing = configuration.GetValue("Media:MaxImagesPerListing", 8);
        private readonly string[] allowedContentTypes = configuration.GetSection("Media:AllowedContentTypes").Get<string[]>() ?? ["image/jpeg", "image/png", "image/webp"];

        public Task<List<MediaAsset>> GetByListing(Guid listingId)
        {
            return repository.GetByListing(listingId);
        }

        public Task<MediaAsset?> GetById(Guid id)
        {
            return repository.GetById(id);
        }

        public async Task<MediaContent?> OpenContent(Guid id)
        {
            var asset = await repository.GetById(id);
            if (asset is null)
            {
                return null;
            }

            var content = fileStorage.Open(asset.ListingId, asset.StoredFileName);
            return content is null ? null : new MediaContent { Asset = asset, Content = content };
        }

        public async Task<MediaAsset> Upload(Guid listingId, IFormFile file)
        {
            var uploadedByUserId = currentUser.UserId;

            // Authorise before looking at the file, so a non-seller learns nothing about what makes a file valid.
            await EnsureSeller(listingId, uploadedByUserId);

            var contentType = MediaRules.NormalizeContentType(file.ContentType);
            MediaRules.ValidateSize(file.Length, maxFileSizeBytes);
            MediaRules.ValidateContentType(contentType, allowedContentTypes);

            await using (var header = file.OpenReadStream())
            {
                var bytes = new byte[MediaRules.SignatureLength];
                var read = await header.ReadAtLeastAsync(bytes, bytes.Length, throwOnEndOfStream: false);
                if (!MediaRules.MatchesSignature(contentType, bytes.AsSpan(0, read)))
                {
                    throw new InvalidOperationException($"The file content is not a valid {contentType} image.");
                }
            }

            if (await repository.CountForListing(listingId) >= maxImagesPerListing)
            {
                throw new InvalidOperationException($"A listing can have at most {maxImagesPerListing} images.");
            }

            var id = Guid.NewGuid();
            var asset = new MediaAsset
            {
                Id = id,
                ListingId = listingId,
                UploadedByUserId = uploadedByUserId,
                OriginalFileName = MediaRules.OriginalName(file.FileName),
                StoredFileName = $"{id}{MediaRules.ExtensionFor(contentType)}",
                ContentType = contentType,
                SizeBytes = file.Length,
                DisplayOrder = await repository.MaxDisplayOrder(listingId) + 1,
                UploadedAt = DateTime.UtcNow
            };

            try
            {
                await using (var content = file.OpenReadStream())
                {
                    await fileStorage.Save(listingId, asset.StoredFileName, content);
                }

                await repository.Add(asset);
            }
            catch
            {
                await fileStorage.Delete(listingId, asset.StoredFileName);
                throw;
            }

            return asset;
        }

        public async Task<List<MediaAsset>> Reorder(Guid listingId, ReorderRequest request)
        {
            await EnsureSeller(listingId, currentUser.UserId);

            var assets = await repository.GetByListing(listingId);
            var orderedIds = request.OrderedIds ?? [];
            MediaRules.ValidateOrder(assets.Select(a => a.Id).ToList(), orderedIds);

            for (var index = 0; index < orderedIds.Count; index++)
            {
                assets.First(a => a.Id == orderedIds[index]).DisplayOrder = index + 1;
            }

            await repository.UpdateRange(assets);
            return assets.OrderBy(a => a.DisplayOrder).ToList();
        }

        public async Task<bool> Delete(Guid id)
        {
            var callerId = currentUser.UserId;
            var asset = await repository.GetById(id);
            if (asset is null)
            {
                return false;
            }

            await EnsureSeller(asset.ListingId, callerId);

            await repository.Delete(asset);
            await fileStorage.Delete(asset.ListingId, asset.StoredFileName);
            return true;
        }

        private async Task EnsureSeller(Guid listingId, Guid callerId)
        {
            var listing = await listingService.GetById(listingId)
                ?? throw new NotFoundException($"Listing {listingId} does not exist.");
            ListingRules.EnsureSeller(listing, callerId);
        }
    }
}
