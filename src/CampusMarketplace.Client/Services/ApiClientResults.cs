using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

namespace CampusMarketplace.Client.Services
{
    public sealed partial class ApiClient
    {
        public const string UnavailableMessage = "The service is unavailable right now. Please try again in a moment.";

        public Task<ApiResult<T>> GetResult<T>(string path, CancellationToken cancellationToken = default)
        {
            return Send<T>(() => http.GetAsync(path, cancellationToken), cancellationToken);
        }

        public Task<ApiResult<TResponse>> PostResult<TRequest, TResponse>(string path, TRequest body, CancellationToken cancellationToken = default)
        {
            return Send<TResponse>(() => http.PostAsJsonAsync(path, body, cancellationToken), cancellationToken);
        }

        public Task<ApiResult<TResponse>> PutResult<TRequest, TResponse>(string path, TRequest body, CancellationToken cancellationToken = default)
        {
            return Send<TResponse>(() => http.PutAsJsonAsync(path, body, cancellationToken), cancellationToken);
        }

        public Task<ApiResult<object>> DeleteResult(string path, CancellationToken cancellationToken = default)
        {
            return Send<object>(() => http.DeleteAsync(path, cancellationToken), cancellationToken);
        }

        // An unreachable API is reported as a 503 result instead of an exception, so a page can still render
        // (public pages must not crash just because the API is down).
        private static async Task<ApiResult<T>> Send<T>(Func<Task<HttpResponseMessage>> send, CancellationToken cancellationToken)
        {
            try
            {
                using var response = await send();
                return await ToResult<T>(response, cancellationToken);
            }
            catch (HttpRequestException)
            {
                return new ApiResult<T>(HttpStatusCode.ServiceUnavailable, default, UnavailableMessage);
            }
        }

        private static async Task<ApiResult<T>> ToResult<T>(HttpResponseMessage response, CancellationToken cancellationToken)
        {
            if (!response.IsSuccessStatusCode)
            {
                return new ApiResult<T>(response.StatusCode, default, await ReadError(response, cancellationToken));
            }

            if (response.StatusCode == HttpStatusCode.NoContent || response.Content.Headers.ContentLength == 0)
            {
                return new ApiResult<T>(response.StatusCode, default, null);
            }

            return new ApiResult<T>(response.StatusCode, await response.Content.ReadFromJsonAsync<T>(cancellationToken), null);
        }

        private static async Task<string?> ReadError(HttpResponseMessage response, CancellationToken cancellationToken)
        {
            try
            {
                var body = await response.Content.ReadFromJsonAsync<JsonElement>(cancellationToken);
                return body.ValueKind == JsonValueKind.Object && body.TryGetProperty("error", out var error) ? error.GetString() : null;
            }
            catch (JsonException)
            {
                return null;
            }
        }
    }
}
