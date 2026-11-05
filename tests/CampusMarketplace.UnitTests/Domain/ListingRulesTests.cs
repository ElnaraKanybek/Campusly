using CampusMarketplace.Domain.Entities;
using CampusMarketplace.Domain.Enums;
using CampusMarketplace.Domain.Exceptions;
using CampusMarketplace.Domain.Services;

namespace CampusMarketplace.UnitTests.Domain
{
    public class ListingRulesTests
    {
        [Theory]
        [InlineData(AvailabilityStatus.Available)]
        [InlineData(AvailabilityStatus.Reserved)]
        public void EnsureEditable_NotSold_DoesNotThrow(AvailabilityStatus status)
        {
            ListingRules.EnsureEditable(new ItemAvailability { Status = status });
        }

        [Fact]
        public void EnsureEditable_NoAvailabilityRecord_DoesNotThrow()
        {
            ListingRules.EnsureEditable(null);
        }

        [Fact]
        public void EnsureEditable_Sold_ThrowsConflict()
        {
            Assert.Throws<ConflictException>(() => ListingRules.EnsureEditable(new ItemAvailability { Status = AvailabilityStatus.Sold }));
        }

        [Theory]
        [InlineData("ab", 10)]
        [InlineData("Calculator", -1)]
        [InlineData("Calculator", 100001)]
        public void Validate_OutOfRangeValues_Throws(string title, decimal price)
        {
            Assert.Throws<InvalidOperationException>(() => ListingRules.Validate(title, null, price, ItemCondition.Good, "Downtown"));
        }

        [Fact]
        public void Validate_UndefinedCondition_Throws()
        {
            var exception = Assert.Throws<InvalidOperationException>(() => ListingRules.Validate("Calculator", null, 10, (ItemCondition)99, "Downtown"));

            Assert.Equal("Condition is not valid.", exception.Message);
        }
    }
}
