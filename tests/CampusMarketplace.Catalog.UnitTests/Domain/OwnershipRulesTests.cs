using CampusMarketplace.Catalog.Domain.Entities;
using CampusMarketplace.Catalog.Domain.Exceptions;
using CampusMarketplace.Catalog.Domain.Services;

namespace CampusMarketplace.Catalog.UnitTests.Domain
{
    public class OwnershipRulesTests
    {
        private static readonly Guid OwnerId = Guid.NewGuid();
        private static readonly Guid OtherUserId = Guid.NewGuid();

        [Fact]
        public void UserEnsureSelf_Owner_DoesNotThrow()
        {
            UserRules.EnsureSelf(new UserProfile { Id = OwnerId }, OwnerId);
        }

        [Theory]
        [InlineData("empty caller")]
        [InlineData("other user")]
        public void UserEnsureSelf_NonOwner_ThrowsForbidden(string caller)
        {
            var callerId = caller == "empty caller" ? Guid.Empty : OtherUserId;

            Assert.Throws<ForbiddenException>(() => UserRules.EnsureSelf(new UserProfile { Id = OwnerId }, callerId));
        }
    }
}
