namespace CampusMarketplace.Api.Models
{
    public class MediaContent
    {
        public MediaAsset Asset { get; set; } = new();

        public Stream Content { get; set; } = Stream.Null;
    }
}
