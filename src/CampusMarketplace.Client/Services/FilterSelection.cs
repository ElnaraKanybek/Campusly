using System.Globalization;

namespace CampusMarketplace.Client.Services
{
    // What the visitor picked in the filter panel. A price range preset only fills in the prices when
    // the visitor typed none, so custom values always win.
    public sealed record FilterSelection(decimal? MinPrice, decimal? MaxPrice, string? Condition, int? CategoryId, string? Campus, string? Preset)
    {
        public const string PresetSeparator = ":";

        public bool HasPrice => MinPrice is not null || MaxPrice is not null;

        public static string PresetValue(PriceRangeItem range)
        {
            return string.Join(PresetSeparator, range.MinPrice?.ToString(CultureInfo.InvariantCulture), range.MaxPrice?.ToString(CultureInfo.InvariantCulture));
        }

        public FilterSelection WithPreset()
        {
            if (HasPrice || string.IsNullOrWhiteSpace(Preset))
            {
                return this;
            }

            var parts = Preset.Split(PresetSeparator);
            if (parts.Length != 2)
            {
                return this;
            }

            return this with { MinPrice = ParsePrice(parts[0]), MaxPrice = ParsePrice(parts[1]) };
        }

        public FilterCriteria ToCriteria()
        {
            var resolved = WithPreset();
            return new FilterCriteria(resolved.MinPrice, resolved.MaxPrice, NullIfBlank(Condition), CategoryId, NullIfBlank(Campus));
        }

        private static decimal? ParsePrice(string text)
        {
            return decimal.TryParse(text, NumberStyles.Number, CultureInfo.InvariantCulture, out var value) ? value : null;
        }

        private static string? NullIfBlank(string? value)
        {
            return string.IsNullOrWhiteSpace(value) ? null : value;
        }
    }
}
