using CampusMarketplace.Listings.Domain.Services;

namespace CampusMarketplace.Listings.UnitTests.Domain
{
    public class SearchRulesTests
    {
        [Theory]
        [InlineData(null, "newest")]
        [InlineData("", "newest")]
        [InlineData("   ", "newest")]
        [InlineData("newest", "newest")]
        [InlineData("PRICE_ASC", "price_asc")]
        [InlineData("  Price_Desc ", "price_desc")]
        public void NormalizeSort_ValidOrEmpty_ReturnsCanonical(string? sort, string expected)
        {
            Assert.Equal(expected, SearchRules.NormalizeSort(sort));
        }

        [Fact]
        public void NormalizeSort_Unknown_ThrowsListingAllowedValues()
        {
            var exception = Assert.Throws<InvalidOperationException>(() => SearchRules.NormalizeSort(" cheapest "));

            Assert.Equal("Sort 'cheapest' is not valid. Allowed: newest, price_asc, price_desc.", exception.Message);
        }

        [Theory]
        [InlineData(1, 1)]
        [InlineData(1, 20)]
        [InlineData(7, 50)]
        public void Validate_PageAndSizeInRange_DoesNotThrow(int page, int pageSize)
        {
            SearchRules.Validate(page, pageSize);
        }

        [Theory]
        [InlineData(0)]
        [InlineData(-3)]
        public void Validate_PageBelowOne_Throws(int page)
        {
            var exception = Assert.Throws<InvalidOperationException>(() => SearchRules.Validate(page, 20));

            Assert.Equal("Page must be 1 or greater.", exception.Message);
        }

        [Theory]
        [InlineData(0)]
        [InlineData(-1)]
        [InlineData(51)]
        public void Validate_PageSizeOutOfRange_Throws(int pageSize)
        {
            var exception = Assert.Throws<InvalidOperationException>(() => SearchRules.Validate(1, pageSize));

            Assert.Equal("PageSize must be between 1 and 50.", exception.Message);
        }

        [Theory]
        [InlineData(null)]
        [InlineData("")]
        [InlineData("   \t ")]
        public void SplitTerms_NothingToSearch_ReturnsEmpty(string? query)
        {
            Assert.Empty(SearchRules.SplitTerms(query));
        }

        [Fact]
        public void SplitTerms_ExtraWhitespace_ReturnsTermsOnly()
        {
            Assert.Equal(["calculus", "textbook", "9th"], SearchRules.SplitTerms("  calculus \t textbook\n 9th  "));
        }

        [Fact]
        public void SplitTerms_AtTheLimit_ReturnsAllTerms()
        {
            var query = string.Join(' ', Enumerable.Range(1, SearchRules.MaxTerms).Select(i => $"t{i}"));

            Assert.Equal(SearchRules.MaxTerms, SearchRules.SplitTerms(query).Count);
        }

        [Theory]
        [InlineData(11)]
        [InlineData(600)]
        public void SplitTerms_OverTheLimit_Throws(int count)
        {
            var query = string.Join(' ', Enumerable.Range(1, count).Select(i => $"t{i}"));

            var exception = Assert.Throws<InvalidOperationException>(() => SearchRules.SplitTerms(query));

            Assert.Equal("A search can have at most 10 keywords.", exception.Message);
        }

        [Theory]
        [InlineData(1, 20, 0L)]
        [InlineData(2, 20, 20L)]
        [InlineData(3, 50, 100L)]
        [InlineData(int.MaxValue, 50, 107374182300L)]
        public void Offset_UsesLongArithmetic(int page, int pageSize, long expected)
        {
            Assert.Equal(expected, SearchRules.Offset(page, pageSize));
        }

        [Theory]
        [InlineData(0, 20, 0)]
        [InlineData(1, 20, 1)]
        [InlineData(20, 20, 1)]
        [InlineData(21, 20, 2)]
        [InlineData(100, 50, 2)]
        [InlineData(101, 50, 3)]
        public void TotalPages_RoundsUp_AndIsZeroWhenEmpty(int totalCount, int pageSize, int expected)
        {
            Assert.Equal(expected, SearchRules.TotalPages(totalCount, pageSize));
        }

        [Fact]
        public void TotalPages_PageSizeZero_Throws()
        {
            Assert.Throws<InvalidOperationException>(() => SearchRules.TotalPages(10, 0));
        }

        [Theory]
        [InlineData(0, 0)]
        [InlineData(149, 149)]
        [InlineData(150, 150)]
        [InlineData(151, 150)]
        [InlineData(400, 150)]
        public void Snippet_CutsAtTheLimit(int length, int expectedLength)
        {
            var snippet = SearchRules.Snippet(new string('x', length));

            Assert.Equal(expectedLength, snippet.Length);
        }
    }
}
