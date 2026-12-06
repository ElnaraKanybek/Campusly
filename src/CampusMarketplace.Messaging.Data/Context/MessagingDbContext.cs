using CampusMarketplace.Messaging.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace CampusMarketplace.Messaging.Data.Context
{
    public class MessagingDbContext(DbContextOptions<MessagingDbContext> options) : DbContext(options)
    {
        public DbSet<Conversation> Conversations => Set<Conversation>();

        public DbSet<Message> Messages => Set<Message>();

        protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder)
        {
            configurationBuilder.Properties<DateTime>().HaveConversion<UtcDateTimeConverter>();
            configurationBuilder.Properties<DateTime?>().HaveConversion<UtcDateTimeConverter>();
        }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            modelBuilder.ApplyConfigurationsFromAssembly(typeof(MessagingDbContext).Assembly);
        }
    }
}
