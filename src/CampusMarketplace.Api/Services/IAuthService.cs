using CampusMarketplace.Api.Contracts;
using CampusMarketplace.Domain.Entities;

namespace CampusMarketplace.Api.Services
{
    public interface IAuthService
    {
        Task<UserCredential> Register(RegisterRequest request);
        Task<AuthTokens> Login(LoginRequest request);
        Task<AuthTokens> Refresh(RefreshRequest request);
        Task Logout(LogoutRequest request);
        Task<string?> RequestPasswordReset(PasswordResetRequest request);
        Task ConfirmPasswordReset(PasswordResetConfirmRequest request);
        Task<TokenValidationResult> ValidateToken(ValidateTokenRequest request);
    }
}
