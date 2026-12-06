using CampusMarketplace.Contracts.Catalog;
using CampusMarketplace.Listings.Domain.Exceptions;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

namespace CampusMarketplace.Listings.Api.Clients
{
    public sealed class CatalogHttpClient(HttpClient http) : ICatalogClient
    {
        private const string UnavailableMessage = "The catalog service is temporarily unavailable. Please try again.";

        public async Task<CategoryContractDto?> GetCategory(int categoryId, CancellationToken cancellationToken = default)
        {
            using var response = await SendAsync(() => http.GetAsync($"api/categories/{categoryId}", cancellationToken), cancellationToken);
            if (response.StatusCode == HttpStatusCode.NotFound)
            {
                return null;
            }

            EnsureAvailable(response);
            return await ReadRequiredJson<CategoryContractDto>(response, cancellationToken);
        }

        public async Task<UserContractDto> RequireCurrentUser(CancellationToken cancellationToken = default)
        {
            using var response = await SendAsync(() => http.GetAsync("api/users/me", cancellationToken), cancellationToken);
            if (response.StatusCode == HttpStatusCode.NotFound)
            {
                throw new NotFoundException("Create a profile before creating a listing.");
            }

            if (response.StatusCode == HttpStatusCode.Unauthorized)
            {
                throw new UnauthorizedAccessException("A signed-in user is required.");
            }

            if (response.StatusCode == HttpStatusCode.Forbidden)
            {
                throw new ForbiddenException("You do not have permission to read your user profile.");
            }

            EnsureAvailable(response);
            return await ReadRequiredJson<UserContractDto>(response, cancellationToken);
        }

        public async Task<FilterValidationResultDto> ValidateFilters(FilterValidationRequestDto request, CancellationToken cancellationToken = default)
        {
            using var response = await SendAsync(() => http.PostAsJsonAsync("api/filters/validate", request, cancellationToken), cancellationToken);
            EnsureAvailable(response);
            return await ReadRequiredJson<FilterValidationResultDto>(response, cancellationToken);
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

        private static void EnsureAvailable(HttpResponseMessage response)
        {
            if (!response.IsSuccessStatusCode)
            {
                throw new DependencyUnavailableException(UnavailableMessage);
            }
        }

        private static async Task<T> ReadRequiredJson<T>(HttpResponseMessage response, CancellationToken cancellationToken)
        {
            try
            {
                var value = await response.Content.ReadFromJsonAsync<T>(JsonSerializerOptions.Web, cancellationToken);
                return value ?? throw new DependencyUnavailableException(UnavailableMessage);
            }
            catch (JsonException)
            {
                throw new DependencyUnavailableException(UnavailableMessage);
            }
        }
    }
}
