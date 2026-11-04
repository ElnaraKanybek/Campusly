using CampusMarketplace.Api.Contracts;
using CampusMarketplace.Domain.Entities;

namespace CampusMarketplace.Api.Controllers
{
    public static class DtoMappings
    {
        private const int SnippetLength = 150;

        public static CategoryItemDto ToDto(this Category category)
        {
            return new CategoryItemDto(category.Id, category.Name, category.Slug, category.Description, category.IsActive);
        }

        public static CategoryOptionItemDto ToOptionDto(this Category category)
        {
            return new CategoryOptionItemDto(category.Id, category.Name);
        }

        public static UserItemDto ToDto(this UserProfile user)
        {
            return new UserItemDto(user.Id, user.Email, user.FirstName, user.LastName, user.Campus, user.PhoneNumber, user.Bio, user.IsActive, user.CreatedAt);
        }

        public static UserSummaryDto ToSummaryDto(this UserProfile user)
        {
            return new UserSummaryDto(user.Id, user.FirstName, user.LastName, user.Campus);
        }

        public static RegisterResultDto ToDto(this UserCredential credential)
        {
            return new RegisterResultDto(credential.UserId, credential.Email);
        }

        public static TokenDto ToDto(this AuthTokens tokens)
        {
            return new TokenDto(tokens.AccessToken, tokens.AccessTokenExpiresAt, tokens.RefreshToken, tokens.RefreshTokenExpiresAt, tokens.UserId);
        }

        public static ValidateTokenResultDto ToDto(this TokenValidationResult result)
        {
            return new ValidateTokenResultDto(result.IsValid, result.UserId, result.Email, result.ExpiresAt);
        }

        public static ListingItemDto ToDto(this Listing listing)
        {
            return new ListingItemDto(listing.Id, listing.Title, listing.Description, listing.Price, listing.Condition, listing.CategoryId, listing.SellerId, listing.Campus, listing.CreatedAt, listing.UpdatedAt);
        }

        public static SearchResultItemDto ToSearchResultDto(this Listing listing)
        {
            var snippet = listing.Description.Length > SnippetLength
                ? listing.Description[..SnippetLength]
                : listing.Description;

            return new SearchResultItemDto(listing.Id, listing.Title, snippet, listing.Price, listing.Condition.ToString(), listing.CategoryId, listing.Campus, listing.CreatedAt);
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

        public static FilterOptionItemDto ToDto(this FilterOption option)
        {
            return new FilterOptionItemDto(option.Value, option.DisplayName);
        }

        public static PriceRangeItemDto ToDto(this PriceRangePreset preset)
        {
            return new PriceRangeItemDto(preset.Label, preset.MinPrice, preset.MaxPrice);
        }

        public static FilterOptionsDto ToDto(this FilterOptions options)
        {
            return new FilterOptionsDto(
                options.Conditions.Select(o => o.ToDto()).ToList(),
                options.Campuses.Select(o => o.ToDto()).ToList(),
                options.PriceRanges.Select(p => p.ToDto()).ToList(),
                options.Categories.Select(c => c.ToOptionDto()).ToList());
        }

        public static FilterValidationDto ToDto(this FilterValidationResult result)
        {
            var normalized = new FilterCriteriaRequest(result.MinPrice, result.MaxPrice, result.Condition, result.CategoryId, result.Campus);
            return new FilterValidationDto(result.IsValid, result.Errors, normalized);
        }

        public static MediaAssetItemDto ToDto(this MediaAsset asset)
        {
            return new MediaAssetItemDto(asset.Id, asset.ListingId, asset.OriginalFileName, asset.ContentType, asset.SizeBytes, asset.DisplayOrder, asset.UploadedAt, $"/api/media/{asset.Id}/content");
        }

        public static ConversationItemDto ToDto(this Conversation conversation, int unreadCount = 0)
        {
            return new ConversationItemDto(conversation.Id, conversation.ListingId, conversation.BuyerId, conversation.SellerId, conversation.CreatedAt, conversation.LastMessageAt, unreadCount);
        }

        public static ConversationItemDto ToDto(this ConversationWithUnread item)
        {
            return item.Conversation.ToDto(item.UnreadCount);
        }

        public static MessageItemDto ToDto(this Message message)
        {
            return new MessageItemDto(message.Id, message.ConversationId, message.SenderId, message.Body, message.SentAt, message.ReadAt);
        }
    }
}
