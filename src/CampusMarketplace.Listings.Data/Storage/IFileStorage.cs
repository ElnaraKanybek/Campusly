namespace CampusMarketplace.Listings.Data.Storage
{
    public interface IFileStorage
    {
        Task Save(Guid ownerId, string storedFileName, Stream content);
        Stream? Open(Guid ownerId, string storedFileName);
        Task Delete(Guid ownerId, string storedFileName);
    }
}
