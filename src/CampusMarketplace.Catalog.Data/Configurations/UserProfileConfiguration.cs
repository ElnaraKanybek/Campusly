using CampusMarketplace.Catalog.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CampusMarketplace.Catalog.Data.Configurations
{
    public sealed class UserProfileConfiguration : IEntityTypeConfiguration<UserProfile>
    {
        public void Configure(EntityTypeBuilder<UserProfile> builder)
        {
            builder.HasIndex(u => u.Email).IsUnique();

            // An empty subject means "not linked to the identity provider yet", so only linked profiles are unique.
            builder.HasIndex(u => u.IdentitySubject)
                .IsUnique()
                .HasFilter("[IdentitySubject] <> ''");
        }
    }
}
