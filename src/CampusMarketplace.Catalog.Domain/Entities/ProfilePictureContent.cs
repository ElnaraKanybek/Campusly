namespace CampusMarketplace.Catalog.Domain.Entities
{
    public sealed class ProfilePictureContent
    {
        public required Stream Content { get; init; }

        public required string ContentType { get; init; }
    }
}
