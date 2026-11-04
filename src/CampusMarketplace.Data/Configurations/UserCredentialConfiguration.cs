using CampusMarketplace.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CampusMarketplace.Data.Configurations
{
    public sealed class UserCredentialConfiguration : IEntityTypeConfiguration<UserCredential>
    {
        public void Configure(EntityTypeBuilder<UserCredential> builder)
        {
            builder.HasIndex(c => c.Email).IsUnique();
            builder.HasIndex(c => c.UserId).IsUnique();
            builder.HasOne<UserProfile>().WithOne().HasForeignKey<UserCredential>(c => c.UserId).OnDelete(DeleteBehavior.Restrict);
        }
    }
}
