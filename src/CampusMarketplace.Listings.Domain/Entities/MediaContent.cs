namespace CampusMarketplace.Listings.Domain.Entities
{
    public class MediaContent
    {
        public MediaAsset Asset { get; set; } = new();

        public Stream Content { get; set; } = Stream.Null;
    }
}
