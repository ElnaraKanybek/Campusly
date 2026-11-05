using System.Net;

namespace CampusMarketplace.Client.Services
{
    // For the few calls where a page must tell "not found" from "the API is down", which a plain null cannot.
    public sealed record ApiResponse<T>(HttpStatusCode Status, T? Value)
    {
        public bool IsSuccess => (int)Status is >= 200 and < 300;
    }
}
