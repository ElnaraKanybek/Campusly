using CampusMarketplace.Listings.Api.Contracts;
using CampusMarketplace.Listings.Domain.Entities;
using CampusMarketplace.Listings.Domain.Services;

namespace CampusMarketplace.Listings.Api.Controllers
{
    public static class DtoMappings
    {
        public static ListingItemDto ToDto(this Listing listing)
        {
            return new ListingItemDto(listing.Id, listing.Title, listing.Description, listing.Price, listing.Condition, listing.CategoryId, listing.SellerId, listing.Campus, listing.CreatedAt, listing.UpdatedAt);
        }

        public static SearchResultItemDto ToSearchResultDto(this Listing listing)
        {
            return new SearchResultItemDto(listing.Id, listing.Title, SearchRules.Snippet(listing.Description), listing.Price, listing.Condition.ToString(), listing.CategoryId, listing.Campus, listing.CreatedAt);
        }

        public static PagedResultDto<SearchResultItemDto> ToSearchResultDto(this PagedResult<Listing> result)
        {
            return new PagedResultDto<SearchResultItemDto>(result.Items.Select(l => l.ToSearchResultDto()).ToList(), result.Page, result.PageSize, result.TotalCount, result.TotalPages);
        }

        public static AvailabilityItemDto ToDto(this ItemAvailability item)
        {
            return new AvailabilityItemDto(item.ListingId, item.Status, item.SellerId, item.ReservedByUserId, item.ReservedUntil, item.UpdatedAt);
        }

        public static AvailabilityHistoryDto ToDto(this AvailabilityHistory history)
        {
            return new AvailabilityHistoryDto(history.FromStatus, history.ToStatus, history.ChangedByUserId, history.ChangedAt);
        }

        public static MediaAssetItemDto ToDto(this MediaAsset asset)
        {
            return new MediaAssetItemDto(asset.Id, asset.ListingId, asset.OriginalFileName, asset.ContentType, asset.SizeBytes, asset.DisplayOrder, asset.UploadedAt, $"/api/media/{asset.Id}/content");
        }
    }
}
