namespace CampusMarketplace.Api.Repositories
{
    public interface IUnitOfWork
    {
        Task<T> InTransaction<T>(Func<Task<T>> work);
    }
}
