namespace CampusMarketplace.Domain.Entities
{
    public class TokenValidationResult
    {
        public bool IsValid { get; set; }

        public Guid? UserId { get; set; }

        public string? Email { get; set; }

        public DateTime? ExpiresAt { get; set; }
    }
}
