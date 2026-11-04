namespace CampusMarketplace.Api.Authorization
{
    // Reads the caller from the validated token. Claim names are the raw JWT ones (`sub`, `email`)
    // because the bearer handler is configured with MapInboundClaims = false (#6).
    public sealed class CurrentUser(IHttpContextAccessor httpContextAccessor) : ICurrentUser
    {
        public Guid UserId
        {
            get
            {
                var subject = httpContextAccessor.HttpContext?.User.FindFirst("sub")?.Value;
                if (!Guid.TryParse(subject, out var userId) || userId == Guid.Empty)
                {
                    throw new UnauthorizedAccessException("A signed-in user is required.");
                }

                return userId;
            }
        }

        public string? Email => httpContextAccessor.HttpContext?.User.FindFirst("email")?.Value;
    }
}
