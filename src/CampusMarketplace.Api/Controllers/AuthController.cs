using CampusMarketplace.Api.Contracts;
using CampusMarketplace.Api.Services;
using CampusMarketplace.Domain.Entities;
using CampusMarketplace.Domain.Exceptions;
using Microsoft.AspNetCore.Mvc;

namespace CampusMarketplace.Api.Controllers
{
    [ApiController]
    [Route("api/[controller]")]
    public class AuthController(IAuthService service) : ControllerBase
    {
        private const string PasswordResetMessage = "If an account exists for that email, password reset instructions have been sent.";

        [HttpPost("register")]
        public async Task<ActionResult<RegisterResultDto>> Register(RegisterRequest request)
        {
            try
            {
                var credential = await service.Register(request);
                return StatusCode(StatusCodes.Status201Created, credential.ToDto());
            }
            catch (InvalidOperationException exception)
            {
                return BadRequest(new { error = exception.Message });
            }
            catch (ConflictException exception)
            {
                return Conflict(new { error = exception.Message });
            }
            catch (UnauthorizedAccessException exception)
            {
                return Unauthorized(new { error = exception.Message });
            }
        }

        [HttpPost("login")]
        public async Task<ActionResult<TokenDto>> Login(LoginRequest request)
        {
            try
            {
                var tokens = await service.Login(request);
                return Ok(tokens.ToDto());
            }
            catch (UnauthorizedAccessException exception)
            {
                return Unauthorized(new { error = exception.Message });
            }
            catch (LockedException exception)
            {
                return StatusCode(StatusCodes.Status423Locked, new { error = exception.Message });
            }
        }

        [HttpPost("refresh")]
        public async Task<ActionResult<TokenDto>> Refresh(RefreshRequest request)
        {
            try
            {
                var tokens = await service.Refresh(request);
                return Ok(tokens.ToDto());
            }
            catch (UnauthorizedAccessException exception)
            {
                return Unauthorized(new { error = exception.Message });
            }
        }

        [HttpPost("logout")]
        public async Task<IActionResult> Logout(LogoutRequest request)
        {
            await service.Logout(request);
            return NoContent();
        }

        [HttpPost("password-reset/request")]
        public async Task<ActionResult<PasswordResetRequestedDto>> RequestPasswordReset(PasswordResetRequest request)
        {
            var devResetToken = await service.RequestPasswordReset(request);
            return Accepted(new PasswordResetRequestedDto(PasswordResetMessage, devResetToken));
        }

        [HttpPost("password-reset/confirm")]
        public async Task<IActionResult> ConfirmPasswordReset(PasswordResetConfirmRequest request)
        {
            try
            {
                await service.ConfirmPasswordReset(request);
                return NoContent();
            }
            catch (InvalidOperationException exception)
            {
                return BadRequest(new { error = exception.Message });
            }
        }

        [HttpPost("validate")]
        public async Task<ActionResult<ValidateTokenResultDto>> Validate(ValidateTokenRequest request)
        {
            var result = await service.ValidateToken(request);
            return Ok(result.ToDto());
        }
    }
}
