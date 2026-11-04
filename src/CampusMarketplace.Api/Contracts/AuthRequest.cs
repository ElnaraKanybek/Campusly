using CampusMarketplace.Domain.Entities;

namespace CampusMarketplace.Api.Contracts
{
    public sealed record RegisterRequest(string Email, string Password, string FirstName, string LastName, string Campus, string? PhoneNumber);

    public sealed record RegisterResultDto(Guid UserId, string Email);

    public sealed record LoginRequest(string Email, string Password);

    public sealed record TokenDto(string AccessToken, DateTime AccessTokenExpiresAt, string RefreshToken, DateTime RefreshTokenExpiresAt, Guid UserId);

    public sealed record RefreshRequest(string RefreshToken);

    public sealed record LogoutRequest(string RefreshToken);

    public sealed record PasswordResetRequest(string Email);

    public sealed record PasswordResetRequestedDto(string Message, string? DevResetToken);

    public sealed record PasswordResetConfirmRequest(string Token, string NewPassword);

    public sealed record ValidateTokenRequest(string AccessToken);

    public sealed record ValidateTokenResultDto(bool IsValid, Guid? UserId, string? Email, DateTime? ExpiresAt);
}
