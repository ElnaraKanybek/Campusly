using CampusMarketplace.Data.Context;

namespace CampusMarketplace.Data.Repositories
{
    public sealed class UnitOfWork(CampusMarketplaceDbContext context) : IUnitOfWork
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
