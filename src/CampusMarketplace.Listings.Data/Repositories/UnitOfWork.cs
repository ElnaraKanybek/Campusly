using CampusMarketplace.Listings.Data.Context;

namespace CampusMarketplace.Listings.Data.Repositories
{
    public sealed class UnitOfWork(ListingsDbContext context) : IUnitOfWork
    {
        public async Task<T> InTransaction<T>(Func<Task<T>> work)
        {
            await using var transaction = await context.Database.BeginTransactionAsync();
            try
            {
                var result = await work();
                await transaction.CommitAsync();
                return result;
            }
            catch
            {
                await transaction.RollbackAsync();

                // Entities from the failed work must not be saved by a later SaveChanges in this request.
                context.ChangeTracker.Clear();
                throw;
            }
        }
    }
}
