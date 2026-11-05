using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

namespace CampusMarketplace.Client.Services
{
    public sealed partial class ApiClient
    {
        public async Task<ApiResult<T>> GetResult<T>(string path, CancellationToken cancellationToken = default)
        {
            using var response = await http.GetAsync(path, cancellationToken);
            return await ToResult<T>(response, cancellationToken);
        }

        public async Task<ApiResult<TResponse>> PostResult<TRequest, TResponse>(string path, TRequest body, CancellationToken cancellationToken = default)
        {
            using var response = await http.PostAsJsonAsync(path, body, cancellationToken);
            return await ToResult<TResponse>(response, cancellationToken);
        }

        public async Task<ApiResult<TResponse>> PutResult<TRequest, TResponse>(string path, TRequest body, CancellationToken cancellationToken = default)
        {
            using var response = await http.PutAsJsonAsync(path, body, cancellationToken);
            return await ToResult<TResponse>(response, cancellationToken);
        }

        public async Task<ApiResult<object>> DeleteResult(string path, CancellationToken cancellationToken = default)
        {
            using var response = await http.DeleteAsync(path, cancellationToken);
            return await ToResult<object>(response, cancellationToken);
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
