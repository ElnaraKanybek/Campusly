using System.Net.Http.Json;

namespace CampusMarketplace.Client.Services
{
    // The one place pages call the API. The base address and the bearer token are applied by the
    // HttpClient registration, so callers only pass paths such as "api/conversations".
    public sealed partial class ApiClient(HttpClient http)
    {
        public async Task<T?> Get<T>(string path, CancellationToken cancellationToken = default)
        {
            using var response = await http.GetAsync(path, cancellationToken);
            return await Read<T>(response, cancellationToken);
        }

        public async Task<ApiResponse<T>> GetWithStatus<T>(string path, CancellationToken cancellationToken = default)
        {
            using var response = await http.GetAsync(path, cancellationToken);
            var value = response.IsSuccessStatusCode ? await response.Content.ReadFromJsonAsync<T>(cancellationToken) : default;
            return new ApiResponse<T>(response.StatusCode, value);
        }

        public async Task<ApiResponse<TResponse>> PostWithStatus<TRequest, TResponse>(string path, TRequest body, CancellationToken cancellationToken = default)
        {
            using var response = await http.PostAsJsonAsync(path, body, cancellationToken);
            var value = response.IsSuccessStatusCode ? await response.Content.ReadFromJsonAsync<TResponse>(cancellationToken) : default;
            return new ApiResponse<TResponse>(response.StatusCode, value);
        }

        public async Task<ApiResponse<TResponse>> PostWithStatus<TResponse>(string path, CancellationToken cancellationToken = default)
        {
            using var response = await http.PostAsync(path, null, cancellationToken);
            var value = response.IsSuccessStatusCode ? await response.Content.ReadFromJsonAsync<TResponse>(cancellationToken) : default;
            return new ApiResponse<TResponse>(response.StatusCode, value);
        }

        public async Task<TResponse?> Post<TRequest, TResponse>(string path, TRequest body, CancellationToken cancellationToken = default)
        {
            using var response = await http.PostAsJsonAsync(path, body, cancellationToken);
            return await Read<TResponse>(response, cancellationToken);
        }

        public async Task<TResponse?> Put<TRequest, TResponse>(string path, TRequest body, CancellationToken cancellationToken = default)
        {
            using var response = await http.PutAsJsonAsync(path, body, cancellationToken);
            return await Read<TResponse>(response, cancellationToken);
        }

        public async Task<bool> Delete(string path, CancellationToken cancellationToken = default)
        {
            using var response = await http.DeleteAsync(path, cancellationToken);
            return response.IsSuccessStatusCode;
        }

        // Not-found and validation failures are normal outcomes for a page, so they come back as null
        // instead of exceptions; only an unauthorized answer is exceptional (handled by the handler).
        private static async Task<T?> Read<T>(HttpResponseMessage response, CancellationToken cancellationToken)
        {
            if (!response.IsSuccessStatusCode)
            {
                return default;
            }

            return await response.Content.ReadFromJsonAsync<T>(cancellationToken);
        }
    }
}
