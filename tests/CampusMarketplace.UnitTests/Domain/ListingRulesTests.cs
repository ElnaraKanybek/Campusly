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
            var exception = Assert.Throws<ConflictException>(() => ListingRules.EnsureEditable(new ItemAvailability { Status = AvailabilityStatus.Sold }));
            Assert.Equal("This listing has been sold and can no longer be edited.", exception.Message);
        }

        [Theory]
        [InlineData("ab", 10)]
        [InlineData("Calculator", -1)]
        [InlineData("Calculator", 100001)]
        [InlineData("", 10)]
        [InlineData("   ", 10)]
        public void Validate_OutOfRangeValues_Throws(string title, decimal price)
        {
            Assert.Throws<InvalidOperationException>(() => ListingRules.Validate(title, null, price, ItemCondition.Good, "Downtown"));
        }

        [Theory]
        [InlineData("abc", 0)]
        [InlineData("Calculator", 100000)]
        [InlineData("abc", 50)]
        public void Validate_ValidBoundaryValues_DoesNotThrow(string title, decimal price)
        {
            ListingRules.Validate(title, null, price, ItemCondition.Good, "Downtown");
        }

        [Theory]
        [InlineData("abc")]
        [InlineData("1234567890123456789012345678901234567890123456789012345678901234567890123456789012345678901234567890")]
        public void Validate_TitleAt3And100Characters_DoesNotThrow(string title)
        {
            ListingRules.Validate(title, null, 10, ItemCondition.Good, "Downtown");
        }

        [Fact]
        public void Validate_DescriptionOver1000Characters_Throws()
        {
            var longDescription = new string('a', 1001);
            Assert.Throws<InvalidOperationException>(() => ListingRules.Validate("Valid Title", longDescription, 10, ItemCondition.Good, "Downtown"));
        }

        [Fact]
        public void Validate_CampusOver50Characters_Throws()
        {
            var longCampus = new string('a', 51);
            Assert.Throws<InvalidOperationException>(() => ListingRules.Validate("Valid Title", null, 10, ItemCondition.Good, longCampus));
        }

        [Fact]
        public void Validate_CampusEmpty_Throws()
        {
            Assert.Throws<InvalidOperationException>(() => ListingRules.Validate("Valid Title", null, 10, ItemCondition.Good, ""));
        }

        [Fact]
        public void Validate_CampusWhitespaceOnly_Throws()
        {
            Assert.Throws<InvalidOperationException>(() => ListingRules.Validate("Valid Title", null, 10, ItemCondition.Good, "   "));
        }

        [Fact]
        public void Validate_UndefinedCondition_Throws()
        {
            var exception = Assert.Throws<InvalidOperationException>(() => ListingRules.Validate("Calculator", null, 10, (ItemCondition)99, "Downtown"));

            Assert.Equal("Condition is not valid.", exception.Message);
        }
    }
}
