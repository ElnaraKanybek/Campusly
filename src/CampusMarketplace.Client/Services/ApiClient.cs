using CampusMarketplace.Client.Models;
using System.Net.Http.Json;
using System.Text.Json;

namespace CampusMarketplace.Client.Services
{
    // The one place pages call the API. The base address and the bearer token are applied by the
    // HttpClient registration, so callers only pass paths such as "api/conversations".
    public sealed partial class ApiClient(HttpClient http)
    {
        public const string UnavailableMessage = "The service is unavailable right now. Please try again in a moment.";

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

        // For pages that must tell a rejection (with the API's messages) from an unreachable API.
        public Task<ApiResult<T>> GetResult<T>(string path, CancellationToken cancellationToken = default)
        {
            return Send<T>(() => http.GetAsync(path, cancellationToken), cancellationToken);
        }

        public Task<ApiResult<TResponse>> PostResult<TRequest, TResponse>(string path, TRequest body, CancellationToken cancellationToken = default)
        {
            return Send<TResponse>(() => http.PostAsJsonAsync(path, body, cancellationToken), cancellationToken);
        }

        // For endpoints that take no body, such as marking a conversation read.
        public Task<ApiResult<T>> PostResult<T>(string path, CancellationToken cancellationToken = default)
        {
            return Send<T>(() => http.PostAsync(path, null, cancellationToken), cancellationToken);
        }

        public Task<ApiResult<TResponse>> PutResult<TRequest, TResponse>(string path, TRequest body, CancellationToken cancellationToken = default)
        {
            return Send<TResponse>(() => http.PutAsJsonAsync(path, body, cancellationToken), cancellationToken);
        }

        public Task<ApiResult<object>> DeleteResult(string path, CancellationToken cancellationToken = default)
        {
            return Send<object>(() => http.DeleteAsync(path, cancellationToken), cancellationToken);
        }

        // One multipart "file" part and nothing else: the uploader is the token's subject, never a form field.
        public Task<ApiResult<TResponse>> PostFileResult<TResponse>(string path, string fileName, string contentType, Stream content, CancellationToken cancellationToken = default)
        {
            return SendFile<TResponse>(HttpMethod.Post, path, fileName, contentType, content, cancellationToken);
        }

        // Same single "file" part, replacing a resource that already exists (the profile picture).
        public Task<ApiResult<TResponse>> PutFileResult<TResponse>(string path, string fileName, string contentType, Stream content, CancellationToken cancellationToken = default)
        {
            return SendFile<TResponse>(HttpMethod.Put, path, fileName, contentType, content, cancellationToken);
        }

        // The picture is private, so the browser cannot call the API itself: the page streams these bytes with the caller's token.
        public async Task<ApiResult<PictureContent>> GetPictureResult(string path, CancellationToken cancellationToken = default)
        {
            try
            {
                using var response = await http.GetAsync(path, cancellationToken);
                var status = (int)response.StatusCode;
                if (!response.IsSuccessStatusCode)
                {
                    return ApiResult<PictureContent>.Rejected(status, ApiErrorBody.Messages(await response.Content.ReadAsStringAsync(cancellationToken)));
                }

                var bytes = await response.Content.ReadAsByteArrayAsync(cancellationToken);
                var contentType = response.Content.Headers.ContentType?.MediaType ?? "application/octet-stream";
                return ApiResult<PictureContent>.Success(new PictureContent(bytes, contentType), status);
            }
            catch (HttpRequestException)
            {
                return ApiResult<PictureContent>.Unreachable();
            }
            catch (TaskCanceledException) when (!cancellationToken.IsCancellationRequested)
            {
                return ApiResult<PictureContent>.Unreachable();
            }
        }

        private Task<ApiResult<TResponse>> SendFile<TResponse>(HttpMethod method, string path, string fileName, string contentType, Stream content, CancellationToken cancellationToken)
        {
            return Send<TResponse>(async () =>
            {
                // Disposing the form also disposes the stream part (the caller's stream); disposing it twice is harmless.
                using var form = new MultipartFormDataContent();
                var part = new StreamContent(content);
                part.Headers.ContentType = System.Net.Http.Headers.MediaTypeHeaderValue.TryParse(contentType, out var parsed) ? parsed : null;
                form.Add(part, "file", fileName);
                using var request = new HttpRequestMessage(method, path) { Content = form };
                return await http.SendAsync(request, cancellationToken);
            }, cancellationToken);
        }

        private static async Task<ApiResult<T>> Send<T>(Func<Task<HttpResponseMessage>> request, CancellationToken cancellationToken)
        {
            try
            {
                using var response = await request();
                var status = (int)response.StatusCode;
                if (!response.IsSuccessStatusCode)
                {
                    return ApiResult<T>.Rejected(status, ApiErrorBody.Messages(await response.Content.ReadAsStringAsync(cancellationToken)));
                }

                var body = await response.Content.ReadAsByteArrayAsync(cancellationToken);
                if (body.Length == 0)
                {
                    return ApiResult<T>.Success(default, status);
                }

                var value = JsonSerializer.Deserialize<T>(body, JsonSerializerOptions.Web);
                return ApiResult<T>.Success(value, status);
            }
            catch (HttpRequestException)
            {
                return ApiResult<T>.Unreachable();
            }
            catch (TaskCanceledException) when (!cancellationToken.IsCancellationRequested)
            {
                return ApiResult<T>.Unreachable();
            }
            catch (JsonException)
            {
                // A 2xx body that does not match the contract is treated like no answer, never shown to the user.
                return ApiResult<T>.Unreachable();
            }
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
