using CampusMarketplace.Contracts.Catalog;
using CampusMarketplace.Messaging.Domain.Exceptions;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

namespace CampusMarketplace.Messaging.Api.Clients
{
    public sealed class CatalogHttpClient(HttpClient http) : ICatalogClient
    {
        private const string UnavailableMessage = "The catalog service is temporarily unavailable. Please try again.";

        public async Task<UserSummaryContractDto?> GetUser(Guid userId, CancellationToken cancellationToken = default)
        {
            using var response = await SendAsync(() => http.GetAsync($"api/users/{userId}", cancellationToken), cancellationToken);
            if (response.StatusCode == HttpStatusCode.NotFound)
            {
                return null;
            }

            if (response.StatusCode == HttpStatusCode.Unauthorized)
            {
                throw new UnauthorizedAccessException("A signed-in user is required.");
            }

            if (response.StatusCode == HttpStatusCode.Forbidden)
            {
                throw new ForbiddenException("You do not have permission to access user profiles.");
            }

            if (!response.IsSuccessStatusCode)
            {
                throw new DependencyUnavailableException(UnavailableMessage);
            }

            try
            {
                return await response.Content.ReadFromJsonAsync<UserSummaryContractDto>(JsonSerializerOptions.Web, cancellationToken)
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
