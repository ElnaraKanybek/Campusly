using CampusMarketplace.Api.Services;

namespace CampusMarketplace.Api.Authorization
{
    public sealed class HttpContextCurrentUser(IHttpContextAccessor accessor) : ICurrentUser
    {
        public string Subject
        {
            get
            {
                var user = accessor.HttpContext?.User;
                var subject = user?.Identity?.IsAuthenticated == true ? user.FindFirst("sub")?.Value : null;
                if (string.IsNullOrWhiteSpace(subject))
                {
                    throw new UnauthorizedAccessException("A valid access token with a subject is required.");
                }

                return subject;
            }
        }

        public string? Email => accessor.HttpContext?.User.FindFirst("email")?.Value;
    }
}
