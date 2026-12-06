using CampusMarketplace.Catalog.Api.Contracts;
using CampusMarketplace.Catalog.Domain.Entities;

namespace CampusMarketplace.Catalog.Api.Controllers
{
    public static class DtoMappings
    {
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
            return new UserItemDto(user.Id, user.Email, user.FirstName, user.LastName, user.Campus, user.PhoneNumber, user.Bio, user.IsActive, user.CreatedAt, user.ProfilePictureFileName is not null);
        }

        public static UserSummaryDto ToSummaryDto(this UserProfile user)
        {
            return new UserSummaryDto(user.Id, user.FirstName, user.LastName, user.Campus);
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
    }
}
