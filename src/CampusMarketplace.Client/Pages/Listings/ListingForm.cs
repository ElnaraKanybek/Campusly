using CampusMarketplace.Client.Models;

namespace CampusMarketplace.Client.Pages.Listings
{
    // Deliberately no validation attributes: the limits are only hinted in the HTML, and the API stays
    // the single authority, so its own 400 message is what the user sees.
    public sealed class ListingForm
    {
        public static readonly IReadOnlyList<(string Value, string Label)> Conditions =
        [
            ("New", "New"),
            ("LikeNew", "Like new"),
            ("Good", "Good"),
            ("Fair", "Fair"),
            ("Poor", "Poor")
        ];

        public string? Title { get; set; }

        public string? Description { get; set; }

        public decimal? Price { get; set; }

        public string? Condition { get; set; }

        public int? CategoryId { get; set; }

        public string? Campus { get; set; }

        // The form can only be sent when a price and a category were chosen; every other rule is the API's.
        public string? MissingFieldMessage()
        {
            if (Price is null)
            {
                return "Enter a price between 0 and 100000.";
            }

            if (CategoryId is null)
            {
                return "Choose a category.";
            }

            return null;
        }

        public CreateListingBody ToCreate()
        {
            return new CreateListingBody(Title ?? string.Empty, Description ?? string.Empty, Price ?? 0, Condition ?? string.Empty, CategoryId ?? 0, Campus ?? string.Empty);
        }

        public UpdateListingBody ToUpdate()
        {
            return new UpdateListingBody(Title ?? string.Empty, Description ?? string.Empty, Price ?? 0, Condition ?? string.Empty, CategoryId ?? 0, Campus ?? string.Empty);
        }

        public static ListingForm From(ListingItem listing)
        {
            return new ListingForm
            {
                Title = listing.Title,
                Description = listing.Description,
                Price = listing.Price,
                Condition = listing.Condition,
                CategoryId = listing.CategoryId,
                Campus = listing.Campus
            };
        }
    }
}
