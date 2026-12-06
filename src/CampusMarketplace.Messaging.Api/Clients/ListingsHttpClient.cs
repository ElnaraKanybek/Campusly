using CampusMarketplace.Contracts.Listings;
using CampusMarketplace.Messaging.Domain.Exceptions;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

namespace CampusMarketplace.Messaging.Api.Clients
{
    public sealed class ListingsHttpClient(HttpClient http) : IListingsClient
    {
        private const string UnavailableMessage = "The listings service is temporarily unavailable. Please try again.";

        public async Task<ListingContractDto?> GetListing(Guid listingId, CancellationToken cancellationToken = default)
        {
            using var response = await SendAsync(() => http.GetAsync($"api/listings/{listingId}", cancellationToken), cancellationToken);
            if (response.StatusCode == HttpStatusCode.NotFound)
            {
                return null;
            }

            if (!response.IsSuccessStatusCode)
            {
                throw new DependencyUnavailableException(UnavailableMessage);
            }

            try
            {
                return await response.Content.ReadFromJsonAsync<ListingContractDto>(JsonSerializerOptions.Web, cancellationToken)
                    ?? throw new DependencyUnavailableException(UnavailableMessage);
            }
            catch (JsonException)
            {
                throw new DependencyUnavailableException(UnavailableMessage);
            }
        }

        private static async Task<HttpResponseMessage> SendAsync(Func<Task<HttpResponseMessage>> call, CancellationToken cancellationToken)
        {
            try
            {
                return await call();
            }
            catch (HttpRequestException)
            {
                throw new DependencyUnavailableException(UnavailableMessage);
            }
            catch (TaskCanceledException) when (!cancellationToken.IsCancellationRequested)
            {
                throw new DependencyUnavailableException(UnavailableMessage);
            }
        }
    }
}
