using System.Net;
using CampusMarketplace.Client.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace CampusMarketplace.Client.Pages
{
    // Every sign-in lands here first. A student who has signed in but has no profile yet cannot post, reserve or
    // message, so they are sent to Create Profile; everyone else continues to where they were going.
    [Authorize]
    public class SignedInModel(ApiClient api) : PageModel
    {
        public const string CreateProfilePath = "/profile/create";

        public string? Problem { get; private set; }

        public async Task<IActionResult> OnGetAsync(string? returnUrl, CancellationToken cancellationToken)
        {
            var target = LocalUrl.Local(returnUrl);

            try
            {
                var me = await api.GetWithStatus<SignedInProfile>("api/users/me", cancellationToken);
                switch (me.Status)
                {
                    case HttpStatusCode.OK:
                        return LocalRedirect(target);
                    case HttpStatusCode.NotFound:
                        return LocalRedirect($"{CreateProfilePath}?returnUrl={Uri.EscapeDataString(target)}");
                    default:
                        Problem = "We could not check your profile right now. Please try again.";
                        break;
                }
            }
            catch (ApiUnauthorizedException)
            {
                // Not turned into another sign-in: if the API keeps rejecting the token, that would loop forever.
                Problem = "The API did not accept your sign-in. Sign out and try again.";
            }
            catch (HttpRequestException)
            {
                Problem = "The service could not be reached. Please try again in a moment.";
            }

            return Page();
        }
    }

    public sealed record SignedInProfile(Guid Id);
}
