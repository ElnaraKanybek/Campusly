using CampusMarketplace.Client.Services;

namespace CampusMarketplace.Catalog.UnitTests.Client
{
    public class FilterSelectionTests
    {
        private static FilterSelection Selection(decimal? min = null, decimal? max = null, string? condition = null, string? campus = null, string? preset = null)
        {
            return new FilterSelection(min, max, condition, null, campus, preset);
        }

        [Theory]
        [InlineData(null, 25, "Under $25")]
        [InlineData(25, 50, "$25 to $50")]
        [InlineData(100, null, "$100 and up")]
        public void PresetValue_ThenWithPreset_RoundTripsTheRange(int? min, int? max, string label)
        {
            var range = new PriceRangeItem(label, min, max);

            var resolved = Selection(preset: FilterSelection.PresetValue(range)).WithPreset();

            Assert.Equal(min, resolved.MinPrice);
            Assert.Equal(max, resolved.MaxPrice);
        }

        [Fact]
        public void WithPreset_CustomPriceTyped_CustomPriceWins()
        {
            var resolved = Selection(min: 5, preset: "25:50").WithPreset();

            Assert.Equal(5, resolved.MinPrice);
            Assert.Null(resolved.MaxPrice);
        }

        [Theory]
        [InlineData(null)]
        [InlineData("")]
        [InlineData("   ")]
        [InlineData("garbage")]
        [InlineData("1:2:3")]
        public void WithPreset_NoUsablePreset_ChangesNothing(string? preset)
        {
            var selection = Selection(preset: preset);

            Assert.Equal(selection, selection.WithPreset());
        }

        [Fact]
        public void WithPreset_UnparsablePrices_LeavesThemEmpty()
        {
            var resolved = Selection(preset: "abc:xyz").WithPreset();

            Assert.False(resolved.HasPrice);
        }

        [Fact]
        public void ToCriteria_BlankTextBecomesNull()
        {
            var criteria = Selection(condition: " ", campus: "").ToCriteria();

            Assert.Null(criteria.Condition);
            Assert.Null(criteria.Campus);
        }

        [Fact]
        public void ToCriteria_AppliesThePreset()
        {
            var criteria = Selection(condition: "Good", preset: "25:50").ToCriteria();

            Assert.Equal(25m, criteria.MinPrice);
            Assert.Equal(50m, criteria.MaxPrice);
            Assert.Equal("Good", criteria.Condition);
        }
    }
}
