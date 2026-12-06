using CampusMarketplace.Listings.Domain.Entities;
using CampusMarketplace.Listings.Domain.Enums;
using CampusMarketplace.Listings.Domain.Exceptions;
using CampusMarketplace.Listings.Domain.Services;

namespace CampusMarketplace.Listings.UnitTests.Domain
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

        // ----- exact messages: a client shows these, so they are part of the contract -----

        [Theory]
        [InlineData("ab")]
        [InlineData("")]
        [InlineData("   ")]
        public void Validate_TitleTooShortOrBlank_ThrowsTheTitleMessage(string title)
        {
            var exception = Assert.Throws<InvalidOperationException>(() => ListingRules.Validate(title, null, 10, ItemCondition.Good, "Downtown"));

            Assert.Equal("Title must be between 3 and 100 characters.", exception.Message);
        }

        [Fact]
        public void Validate_TitleOf101Characters_ThrowsTheTitleMessage()
        {
            var exception = Assert.Throws<InvalidOperationException>(() => ListingRules.Validate(new string('a', 101), null, 10, ItemCondition.Good, "Downtown"));

            Assert.Equal("Title must be between 3 and 100 characters.", exception.Message);
        }

        [Fact]
        public void Validate_DescriptionOver1000Characters_ThrowsTheDescriptionMessage()
        {
            var exception = Assert.Throws<InvalidOperationException>(() => ListingRules.Validate("Calculator", new string('a', 1001), 10, ItemCondition.Good, "Downtown"));

            Assert.Equal("Description cannot exceed 1000 characters.", exception.Message);
        }

        [Theory]
        [InlineData("-0.01")]
        [InlineData("-1")]
        [InlineData("100000.01")]
        [InlineData("100001")]
        public void Validate_PriceOutsideRange_ThrowsThePriceMessage(string price)
        {
            var exception = Assert.Throws<InvalidOperationException>(() => ListingRules.Validate("Calculator", null, decimal.Parse(price, System.Globalization.CultureInfo.InvariantCulture), ItemCondition.Good, "Downtown"));

            Assert.Equal("Price must be between 0 and 100000.", exception.Message);
        }

        [Theory]
        [InlineData("")]
        [InlineData("   ")]
        public void Validate_BlankCampus_ThrowsTheCampusMessage(string campus)
        {
            var exception = Assert.Throws<InvalidOperationException>(() => ListingRules.Validate("Calculator", null, 10, ItemCondition.Good, campus));

            Assert.Equal("Campus is required and cannot exceed 50 characters.", exception.Message);
        }

        [Fact]
        public void Validate_CampusOf51Characters_ThrowsTheCampusMessage()
        {
            var exception = Assert.Throws<InvalidOperationException>(() => ListingRules.Validate("Calculator", null, 10, ItemCondition.Good, new string('a', 51)));

            Assert.Equal("Campus is required and cannot exceed 50 characters.", exception.Message);
        }

        // ----- the limits from the other side -----

        [Theory]
        [InlineData("0")]
        [InlineData("0.01")]
        [InlineData("99999.99")]
        [InlineData("100000")]
        public void Validate_PriceInsideRange_DoesNotThrow(string price)
        {
            ListingRules.Validate("Calculator", null, decimal.Parse(price, System.Globalization.CultureInfo.InvariantCulture), ItemCondition.Good, "Downtown");
        }

        [Theory]
        [InlineData(0)]
        [InlineData(1)]
        [InlineData(1000)]
        public void Validate_DescriptionUpTo1000Characters_DoesNotThrow(int length)
        {
            ListingRules.Validate("Calculator", new string('a', length), 10, ItemCondition.Good, "Downtown");
        }

        [Fact]
        public void Validate_NullDescription_DoesNotThrow()
        {
            ListingRules.Validate("Calculator", null, 10, ItemCondition.Good, "Downtown");
        }

        [Theory]
        [InlineData(1)]
        [InlineData(50)]
        public void Validate_CampusUpTo50Characters_DoesNotThrow(int length)
        {
            ListingRules.Validate("Calculator", null, 10, ItemCondition.Good, new string('a', length));
        }

        [Fact]
        public void Validate_EveryDefinedCondition_IsAccepted()
        {
            foreach (var condition in Enum.GetValues<ItemCondition>())
            {
                ListingRules.Validate("Calculator", null, 10, condition, "Downtown");
            }
        }

        // ----- surrounding whitespace never counts -----

        [Fact]
        public void Validate_TitleThatIsTooShortOnceTrimmed_Throws()
        {
            Assert.Throws<InvalidOperationException>(() => ListingRules.Validate("  ab  ", null, 10, ItemCondition.Good, "Downtown"));
        }

        [Fact]
        public void Validate_PaddedTitleOfThreeCharacters_DoesNotThrow()
        {
            ListingRules.Validate("  abc  ", null, 10, ItemCondition.Good, "Downtown");
        }

        [Fact]
        public void Validate_PaddedTitleThatWouldBeOver100Untrimmed_DoesNotThrow()
        {
            ListingRules.Validate("  " + new string('a', 100) + "  ", null, 10, ItemCondition.Good, "Downtown");
        }

        [Fact]
        public void Validate_PaddedDescriptionAndCampusAtTheirLimits_DoNotThrow()
        {
            ListingRules.Validate("Calculator", " " + new string('a', 1000) + " ", 10, ItemCondition.Good, " " + new string('a', 50) + " ");
        }

        // ----- order of checks: the first broken rule is the one reported -----

        [Fact]
        public void Validate_SeveralProblems_ReportsTheTitleFirst()
        {
            var exception = Assert.Throws<InvalidOperationException>(() => ListingRules.Validate("ab", new string('a', 1001), -5, (ItemCondition)99, ""));

            Assert.Equal("Title must be between 3 and 100 characters.", exception.Message);
        }

        // ----- seller-only changes -----

        [Fact]
        public void EnsureSeller_AnotherUser_ThrowsForbiddenWithTheRuleMessage()
        {
            var listing = new Listing { SellerId = Guid.NewGuid() };

            var exception = Assert.Throws<ForbiddenException>(() => ListingRules.EnsureSeller(listing, Guid.NewGuid()));

            Assert.Equal("Only the seller can change this listing.", exception.Message);
        }

        [Fact]
        public void EnsureSeller_ListingWithNoSellerAndNoCaller_StillThrows()
        {
            Assert.Throws<ForbiddenException>(() => ListingRules.EnsureSeller(new Listing { SellerId = Guid.Empty }, Guid.Empty));
        }

        [Fact]
        public void EnsureEditable_ReservedButNotSold_ReservedByAnotherUserStillEditable()
        {
            ListingRules.EnsureEditable(new ItemAvailability { Status = AvailabilityStatus.Reserved, ReservedByUserId = Guid.NewGuid(), ReservedUntil = DateTime.UtcNow.AddHours(5) });
        }
    }
}
