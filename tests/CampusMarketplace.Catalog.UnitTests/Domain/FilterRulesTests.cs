using CampusMarketplace.Catalog.Domain.Services;

namespace CampusMarketplace.Catalog.UnitTests.Domain
{
    public class FilterRulesTests
    {
        private static readonly string[] Conditions = ["New", "LikeNew", "Good", "Fair", "Poor"];

        [Theory]
        [InlineData(null, null)]
        [InlineData(0, 0)]
        [InlineData(25, 25)]
        [InlineData(10, 100)]
        [InlineData(null, 50)]
        [InlineData(50, null)]
        public void ValidatePrices_ValidRange_NoErrorsAndKeepsValues(int? min, int? max)
        {
            var errors = new List<string>();

            var (minPrice, maxPrice) = FilterRules.ValidatePrices((decimal?)min, (decimal?)max, errors);

            Assert.Empty(errors);
            Assert.Equal((decimal?)min, minPrice);
            Assert.Equal((decimal?)max, maxPrice);
        }

        [Fact]
        public void ValidatePrices_NegativeMin_ReportsAndDropsMin()
        {
            var errors = new List<string>();

            var (minPrice, maxPrice) = FilterRules.ValidatePrices(-1m, 10m, errors);

            Assert.Equal(["MinPrice cannot be negative."], errors);
            Assert.Null(minPrice);
            Assert.Equal(10m, maxPrice);
        }

        [Fact]
        public void ValidatePrices_BothNegative_ReportsBoth()
        {
            var errors = new List<string>();

            FilterRules.ValidatePrices(-5m, -1m, errors);

            Assert.Equal(["MinPrice cannot be negative.", "MaxPrice cannot be negative."], errors);
        }

        [Fact]
        public void ValidatePrices_MinGreaterThanMax_Reports()
        {
            var errors = new List<string>();

            FilterRules.ValidatePrices(100m, 10m, errors);

            Assert.Equal(["MinPrice cannot be greater than MaxPrice."], errors);
        }

        [Theory]
        [InlineData("good", "Good")]
        [InlineData("  LIKENEW ", "LikeNew")]
        [InlineData("Poor", "Poor")]
        public void Normalize_KnownValueAnyCasing_ReturnsCanonical(string input, string expected)
        {
            Assert.Equal(expected, FilterRules.Normalize(Conditions, input));
        }

        [Fact]
        public void Normalize_CampusUppercase_ReturnsCanonical()
        {
            Assert.Equal("North", FilterRules.Normalize(["Downtown", "North", "South"], "NORTH"));
        }

        [Fact]
        public void Normalize_UnknownValue_ReturnsNull()
        {
            Assert.Null(FilterRules.Normalize(Conditions, "mint"));
        }

        [Theory]
        [InlineData(null, false)]
        [InlineData("", false)]
        [InlineData("   ", false)]
        [InlineData("Good", true)]
        public void IsSet_TreatsWhitespaceAsNotSet(string? value, bool expected)
        {
            Assert.Equal(expected, FilterRules.IsSet(value));
        }
    }
}
