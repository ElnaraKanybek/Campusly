using System.Net;
using System.Text.Json;

namespace CampusMarketplace.Client.Services
{
    // What a page needs to tell the outcomes apart: success, an API rejection with its messages, or no answer at all.
    public sealed record ApiResult<T>(T? Value, int Status, IReadOnlyList<string> Messages, bool NetworkFailure)
    {
        public ApiResult(HttpStatusCode status, T? value, string? error = null, bool networkFailure = false)
            : this(value, (int)status, string.IsNullOrWhiteSpace(error) ? [] : [error], networkFailure)
        {
        }

        public bool IsSuccess => Status is >= 200 and < 300;

        public bool IsForbidden => Status == 403;

        public bool IsNotFound => Status == 404;

        public bool IsConflict => Status == 409;

        public bool IsUnauthorized => Status == 401;

        public bool IsBadRequest => Status == 400;

        public bool IsNetworkFailure => NetworkFailure;

        public bool IsUnavailable => Status == 503 || NetworkFailure;

        public string? Error => Messages.FirstOrDefault();

        public static ApiResult<T> Success(T? value, int status) => new(value, status, [], false);

        public static ApiResult<T> Rejected(int status, IReadOnlyList<string> messages) => new(default, status, messages, false);

        public static ApiResult<T> Unreachable() => new(default, 503, [ApiClient.UnavailableMessage], true);
    }

    public static class ApiErrorBody
    {
        // The API answers 400 with { error }, with { errors: [..] } (filter problems) or with ProblemDetails whose
        // errors is a { field: [..] } map. Anything else yields no messages.
        public static IReadOnlyList<string> Messages(string? body)
        {
            if (string.IsNullOrWhiteSpace(body))
            {
                return [];
            }

            try
            {
                using var document = JsonDocument.Parse(body);
                if (document.RootElement.ValueKind != JsonValueKind.Object)
                {
                    return [];
                }

                var messages = new List<string>();
                var root = document.RootElement;
                if (root.TryGetProperty("error", out var error) && error.ValueKind == JsonValueKind.String)
                {
                    messages.Add(error.GetString()!);
                }

                if (root.TryGetProperty("errors", out var errors))
                {
                    if (errors.ValueKind == JsonValueKind.Array)
                    {
                        messages.AddRange(Strings(errors));
                    }
                    else if (errors.ValueKind == JsonValueKind.Object)
                    {
                        foreach (var field in errors.EnumerateObject())
                        {
                            messages.AddRange(Strings(field.Value));
                        }
                    }
                }

                return messages;
            }
            catch (JsonException)
            {
                return [];
            }
        }

        private static IEnumerable<string> Strings(JsonElement array)
        {
            return array.ValueKind == JsonValueKind.Array
                ? array.EnumerateArray().Where(item => item.ValueKind == JsonValueKind.String).Select(item => item.GetString()!)
                : [];
        }
    }
}
