using CampusMarketplace.Messaging.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CampusMarketplace.Messaging.Data.Configurations
{
    public sealed class MessageConfiguration : IEntityTypeConfiguration<Message>
    {
        public void Configure(EntityTypeBuilder<Message> builder)
        {
            builder.Property(m => m.Body).IsRequired().HasMaxLength(2000);
            builder.HasIndex(m => new { m.ConversationId, m.SentAt });
        }
    }
}
