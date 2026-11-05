using CampusMarketplace.Client.Api;
using CampusMarketplace.Client.Models;
using Microsoft.AspNetCore.Mvc;

namespace CampusMarketplace.Client.Components
{
    public sealed record CategoryPickerModel(IReadOnlyList<CategoryItem> Categories, int? SelectedId, string Name, bool AllowAny, bool Failed);

    // Reusable <select> for listing and browse screens. It always loads the categories from the API
    // (active ones only), so nothing about the catalogue is hard-coded in the client.
    public sealed class CategoryPickerViewComponent(ICategoriesApi categories) : ViewComponent
    {
        public async Task<IViewComponentResult> InvokeAsync(int? selectedId = null, string name = "categoryId", bool allowAny = true)
        {
            var result = await categories.GetActive();
            var active = (result.Value ?? []).Where(c => c.IsActive).OrderBy(c => c.Name).ToList();

            return View(new CategoryPickerModel(active, selectedId, name, allowAny, !result.IsSuccess));
        }
    }
}
