namespace CampusMarketplace.Listings.Api.Contracts
{
    public sealed record MediaAssetItemDto(Guid Id, Guid ListingId, string OriginalFileName, string ContentType, long SizeBytes, int DisplayOrder, DateTime UploadedAt, string ContentUrl);

    public sealed record ReorderRequest(List<Guid> OrderedIds);
}
