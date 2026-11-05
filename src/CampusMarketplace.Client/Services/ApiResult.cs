using System.Net;

namespace CampusMarketplace.Client.Services
{
    // What a page needs to react to an API call: the status, the value on success, and the message from
    // the API's { error } body on a 400/409/etc. A 401 never gets here; the handler turns it into a sign-in redirect.
    public sealed record ApiResult<T>(HttpStatusCode Status, T? Value, string? Error)
    {
        public bool IsSuccess => (int)Status is >= 200 and < 300;

        public bool IsNotFound => Status == HttpStatusCode.NotFound;

        public bool IsForbidden => Status == HttpStatusCode.Forbidden;

        public bool IsConflict => Status == HttpStatusCode.Conflict;

        public bool IsBadRequest => Status == HttpStatusCode.BadRequest;

        public bool IsUnavailable => Status == HttpStatusCode.ServiceUnavailable;
    }
}
