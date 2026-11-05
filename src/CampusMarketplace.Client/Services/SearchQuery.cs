using System.Globalization;

namespace CampusMarketplace.Client.Services
{
    // One search request as the visitor made it. The same values feed the page URL (for paging links) and the API call.
    public sealed record SearchQuery(string? Q, FilterSelection Filters, string Sort, int Page)
    {
        public const string DefaultSort = "newest";
        public const int PageSize = 12;

        public static readonly IReadOnlyList<KeyValuePair<string, string>> SortChoices =
        [
            new("newest", "Newest first"),
            new("price_asc", "Price: low to high"),
            new("price_desc", "Price: high to low")
        ];

        // Route values for a link to the given page of this same search. Blank values are left out.
        public Dictionary<string, string?> ToRouteData(int page)
        {
            var data = new Dictionary<string, string?>();
            Add(data, "q", Q);
            Add(data, "minPrice", Format(Filters.MinPrice));
            Add(data, "maxPrice", Format(Filters.MaxPrice));
            Add(data, "condition", Filters.Condition);
            Add(data, "categoryId", Filters.CategoryId?.ToString(CultureInfo.InvariantCulture));
            Add(data, "campus", Filters.Campus);
            Add(data, "preset", Filters.Preset);
            if (!string.IsNullOrWhiteSpace(Sort) && Sort != DefaultSort)
            {
                data["sort"] = Sort;
            }

            if (page > 1)
            {
                data["page"] = page.ToString(CultureInfo.InvariantCulture);
            }

            return data;
        }

        // The API call: the keyword plus the criteria the API itself normalised (casing, preset prices).
        public string ToApiPath(FilterCriteria criteria)
        {
            var parts = new List<string>();
            Append(parts, "q", string.IsNullOrWhiteSpace(Q) ? null : Q.Trim());
            Append(parts, "minPrice", Format(criteria.MinPrice));
            Append(parts, "maxPrice", Format(criteria.MaxPrice));
            Append(parts, "condition", criteria.Condition);
            Append(parts, "categoryId", criteria.CategoryId?.ToString(CultureInfo.InvariantCulture));
            Append(parts, "campus", criteria.Campus);
            Append(parts, "sort", string.IsNullOrWhiteSpace(Sort) ? DefaultSort : Sort);
            Append(parts, "page", Page.ToString(CultureInfo.InvariantCulture));
            Append(parts, "pageSize", PageSize.ToString(CultureInfo.InvariantCulture));
            return "api/search?" + string.Join('&', parts);
        }

        private static void Add(Dictionary<string, string?> data, string key, string? value)
        {
            if (!string.IsNullOrWhiteSpace(value))
            {
                data[key] = value;
            }
        }

        private static void Append(List<string> parts, string key, string? value)
        {
            if (value is not null)
            {
                parts.Add($"{key}={Uri.EscapeDataString(value)}");
            }
        }

        private static string? Format(decimal? value) => value?.ToString(CultureInfo.InvariantCulture);
    }
}
