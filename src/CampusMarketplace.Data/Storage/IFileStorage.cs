namespace CampusMarketplace.Data.Storage
{
    public interface IFileStorage
    {
        Task Save(Guid listingId, string storedFileName, Stream content);
        Stream? Open(Guid listingId, string storedFileName);
        Task Delete(Guid listingId, string storedFileName);
    }
}
