using CampusMarketplace.Api.Contracts;
using CampusMarketplace.Data.Repositories;
using CampusMarketplace.Domain.Entities;
using CampusMarketplace.Domain.Exceptions;

namespace CampusMarketplace.Api.Services
{
    public sealed class MediaService(
        IMediaRepository repository,
        IFileStorage fileStorage,
        IListingService listingService,
        IConfiguration configuration) : IMediaService
    {
        private static readonly Dictionary<string, string> Extensions = new(StringComparer.OrdinalIgnoreCase)
        {
            ["image/jpeg"] = ".jpg",
            ["image/png"] = ".png",
            ["image/webp"] = ".webp"
        };

        private readonly long maxFileSizeBytes = configuration.GetValue<long>("Media:MaxFileSizeBytes", 5242880);
        private readonly int maxImagesPerListing = configuration.GetValue("Media:MaxImagesPerListing", 8);
        private readonly string[] allowedContentTypes = configuration.GetSection("Media:AllowedContentTypes").Get<string[]>() ?? [.. Extensions.Keys];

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

        public async Task<MediaAsset> Upload(Guid listingId, Guid uploadedByUserId, IFormFile file)
        {
            var contentType = file.ContentType?.Split(';')[0].Trim().ToLowerInvariant() ?? string.Empty;
            Validate(uploadedByUserId, file, contentType);

            await using (var header = file.OpenReadStream())
            {
                var bytes = new byte[12];
                var read = await header.ReadAtLeastAsync(bytes, bytes.Length, throwOnEndOfStream: false);
                if (!MatchesSignature(contentType, bytes.AsSpan(0, read)))
                {
                    throw new InvalidOperationException($"The file content is not a valid {contentType} image.");
                }
            }

            if (await listingService.GetById(listingId) is null)
            {
                throw new NotFoundException($"Listing {listingId} does not exist.");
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
                OriginalFileName = OriginalName(file.FileName),
                StoredFileName = $"{id}{Extensions[contentType]}",
                ContentType = contentType,
                SizeBytes = file.Length,
                DisplayOrder = await repository.MaxDisplayOrder(listingId) + 1,
                UploadedAt = DateTime.UtcNow
            };

            await using (var content = file.OpenReadStream())
            {
                await fileStorage.Save(listingId, asset.StoredFileName, content);
            }

            try
            {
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
            var assets = await repository.GetByListing(listingId);
            var orderedIds = request.OrderedIds ?? [];

            if (orderedIds.Count != assets.Count || orderedIds.Distinct().Count() != orderedIds.Count
                || !orderedIds.All(id => assets.Any(a => a.Id == id)))
            {
                throw new InvalidOperationException("OrderedIds must contain each image of the listing exactly once.");
            }

            for (var index = 0; index < orderedIds.Count; index++)
            {
                assets.First(a => a.Id == orderedIds[index]).DisplayOrder = index + 1;
            }

            await repository.UpdateRange(assets);
            return assets.OrderBy(a => a.DisplayOrder).ToList();
        }

        public async Task<bool> Delete(Guid id)
        {
            var asset = await repository.GetById(id);
            if (asset is null)
            {
                return false;
            }

            await repository.Delete(asset);
            await fileStorage.Delete(asset.ListingId, asset.StoredFileName);
            return true;
        }

        private void Validate(Guid uploadedByUserId, IFormFile file, string contentType)
        {
            if (uploadedByUserId == Guid.Empty)
            {
                throw new InvalidOperationException("uploadedByUserId is required.");
            }

            if (file.Length == 0)
            {
                throw new InvalidOperationException("The file is empty.");
            }

            if (file.Length > maxFileSizeBytes)
            {
                throw new InvalidOperationException($"The file exceeds the maximum size of {maxFileSizeBytes} bytes.");
            }

            if (!allowedContentTypes.Contains(contentType, StringComparer.OrdinalIgnoreCase) || !Extensions.ContainsKey(contentType))
            {
                throw new InvalidOperationException($"Content type '{contentType}' is not allowed. Allowed: {string.Join(", ", allowedContentTypes)}.");
            }
        }

        private static string OriginalName(string? fileName)
        {
            // Browsers may send a full client path; keep only the last segment.
            var name = (fileName ?? string.Empty).Split('/', '\\').Last().Trim();
            if (name.Length == 0)
            {
                return "upload";
            }

            return name.Length > 255 ? name[..255] : name;
        }

        private static bool MatchesSignature(string contentType, ReadOnlySpan<byte> header)
        {
            return contentType switch
            {
                "image/jpeg" => header.Length >= 3 && header[0] == 0xFF && header[1] == 0xD8 && header[2] == 0xFF,
                "image/png" => header.Length >= 4 && header[0] == 0x89 && header[1] == 0x50 && header[2] == 0x4E && header[3] == 0x47,
                "image/webp" => header.Length >= 12 && header[..4].SequenceEqual("RIFF"u8) && header[8..12].SequenceEqual("WEBP"u8),
                _ => false
            };
        }
    }
}
