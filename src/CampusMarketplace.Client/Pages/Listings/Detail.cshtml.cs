using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace CampusMarketplace.Client.Pages.Listings
{
    public class DetailModel : PageModel
    {
        [BindProperty(SupportsGet = true)]
        public Guid Id { get; set; }
    }
}
