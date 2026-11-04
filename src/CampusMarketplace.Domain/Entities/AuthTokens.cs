namespace CampusMarketplace.Domain.Entities
{
    public class AuthTokens
    {
        public string AccessToken { get; set; } = string.Empty;

        public DateTime AccessTokenExpiresAt { get; set; }

        public string RefreshToken { get; set; } = string.Empty;

        public DateTime RefreshTokenExpiresAt { get; set; }

        public Guid UserId { get; set; }
    }
}
