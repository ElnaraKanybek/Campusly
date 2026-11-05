using CampusMarketplace.Client.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace CampusMarketplace.Client.Pages
{
    public class SearchModel(FiltersApi filters, SearchApi search) : PageModel
    {
        [BindProperty(SupportsGet = true)] public string? Q { get; set; }
        [BindProperty(SupportsGet = true)] public decimal? MinPrice { get; set; }
        [BindProperty(SupportsGet = true)] public decimal? MaxPrice { get; set; }
        [BindProperty(SupportsGet = true)] public string? Condition { get; set; }
        [BindProperty(SupportsGet = true)] public int? CategoryId { get; set; }
        [BindProperty(SupportsGet = true)] public string? Campus { get; set; }
        [BindProperty(SupportsGet = true)] public string? Preset { get; set; }
        [BindProperty(SupportsGet = true)] public string Sort { get; set; } = SearchQuery.DefaultSort;
        [BindProperty(Name = "page", SupportsGet = true)] public int PageNumber { get; set; } = 1;

        public FilterPanelModel Panel { get; private set; } = null!;
        public SearchQuery Query { get; private set; } = null!;
        public PagedResult<SearchResultItem>? Results { get; private set; }
        public IReadOnlyList<string> SearchErrors { get; private set; } = [];
        public bool SearchUnavailable { get; private set; }

        public ResultCardModel Card(SearchResultItem item)
        {
            var options = Panel.Options;
            var condition = options?.Conditions.FirstOrDefault(c => c.Value == item.Condition)?.DisplayName ?? item.Condition;
            var category = options?.Categories.FirstOrDefault(c => c.Id == item.CategoryId)?.Name;
            return new ResultCardModel(item, condition, category);
        }

        public async Task OnGetAsync(CancellationToken cancellationToken)
        {
            var selection = new FilterSelection(MinPrice, MaxPrice, Condition, CategoryId, Campus, Preset);
            Query = new SearchQuery(Q, selection, string.IsNullOrWhiteSpace(Sort) ? SearchQuery.DefaultSort : Sort, PageNumber);
            var retryUrl = Request.Path + Request.QueryString;

            var options = await filters.Options(cancellationToken);
            if (!options.IsSuccess)
            {
                Panel = new FilterPanelModel(null, selection, [], retryUrl);
                return;
            }

            // The API is the single source of truth for what valid filters are; its normalised criteria feed the search.
            var criteria = selection.ToCriteria();
            var filterErrors = new List<string>();
            var validation = await filters.Validate(criteria, cancellationToken);
            if (validation.IsSuccess)
            {
                var validationResult = validation.Value!;
                filterErrors.AddRange(validationResult.Errors);
                if (validationResult.IsValid)
                {
                    criteria = validationResult.Normalized;
                }
            }
            else
            {
                SearchUnavailable = true;
            }

            Panel = new FilterPanelModel(options.Value, selection, filterErrors, retryUrl);
            if (SearchUnavailable || filterErrors.Count > 0)
            {
                return;
            }

            var result = await search.Search(Query, criteria, cancellationToken);
            if (result.IsSuccess)
            {
                Results = result.Value;
            }
            else if (result.Status == 400 && result.Messages.Count > 0)
            {
                SearchErrors = result.Messages;
            }
            else
            {
                SearchUnavailable = true;
            }
        }
    }
}
