using CampusMarketplace.Client.Services;

namespace CampusMarketplace.Catalog.UnitTests.Client
{
    public class SearchQueryTests
    {
        private static readonly FilterSelection NoFilters = new(null, null, null, null, null, null);

        private static SearchQuery Query(string? q = null, FilterSelection? filters = null, string sort = "newest", int page = 1)
        {
            return new SearchQuery(q, filters ?? NoFilters, sort, page);
        }

        [Fact]
        public void ToApiPath_Defaults_SendsOnlySortPageAndPageSize()
        {
            Assert.Equal("api/search?sort=newest&page=1&pageSize=12", Query().ToApiPath(NoFilters.ToCriteria()));
        }

        [Fact]
        public void ToApiPath_EscapesTheKeywordAndTrimsIt()
        {
            var path = Query("  c# & .net 100%  ").ToApiPath(NoFilters.ToCriteria());

            Assert.Contains("q=c%23%20%26%20.net%20100%25", path);
        }

        [Fact]
        public void ToApiPath_UsesTheNormalisedCriteria_WithInvariantNumbers()
        {
            var criteria = new FilterCriteria(25.5m, 100m, "Good", 3, "Downtown");

            var path = Query("book", sort: "price_asc", page: 2).ToApiPath(criteria);

            Assert.Equal("api/search?q=book&minPrice=25.5&maxPrice=100&condition=Good&categoryId=3&campus=Downtown&sort=price_asc&page=2&pageSize=12", path);
        }

        [Fact]
        public void ToApiPath_BlankSort_FallsBackToNewest()
        {
            Assert.Contains("sort=newest", Query(sort: " ").ToApiPath(NoFilters.ToCriteria()));
        }

        [Fact]
        public void ToRouteData_LeavesOutDefaultsAndBlanks()
        {
            Assert.Empty(Query(q: " ").ToRouteData(1));
        }

        [Fact]
        public void ToRouteData_KeepsTheSearchAndSetsThePage()
        {
            var filters = new FilterSelection(1.5m, null, "Good", 2, "North", "25:50");

            var data = Query("lamp", filters, "price_desc").ToRouteData(3);

            Assert.Equal("lamp", data["q"]);
            Assert.Equal("1.5", data["minPrice"]);
            Assert.Equal("Good", data["condition"]);
            Assert.Equal("2", data["categoryId"]);
            Assert.Equal("North", data["campus"]);
            Assert.Equal("25:50", data["preset"]);
            Assert.Equal("price_desc", data["sort"]);
            Assert.Equal("3", data["page"]);
            Assert.DoesNotContain("maxPrice", data.Keys);
        }

        [Fact]
        public void SortChoices_AreExactlyTheThreeTheApiAccepts()
        {
            Assert.Equal(["newest", "price_asc", "price_desc"], SearchQuery.SortChoices.Select(c => c.Key));
        }
    }
}
