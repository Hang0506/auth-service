using AuthService.Api.Filters;
using AuthService.Core.Models;
using AuthService.Core.Services;
using Microsoft.AspNetCore.Mvc;
using System.Security.Claims;

namespace AuthService.Api.Controllers;

[ApiController]
[Route("api/v1/auth")]
public class AuthController : ControllerBase
{
    private readonly IAuthService _authService;
    private readonly ILogger<AuthController> _logger;

    public AuthController(IAuthService authService, ILogger<AuthController> logger)
    {
        _authService = authService;
        _logger = logger;
    }

    [HttpPost("login")]
    public async Task<ActionResult<LoginResponse>> Login([FromBody] LoginRequest request)
    {
        if (!ModelState.IsValid)
        {
            return BadRequest(ModelState);
        }

        var ipAddress = HttpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown";
        var userAgent = Request.Headers["User-Agent"].ToString();

        try
        {
            var response = await _authService.LoginAsync(request, ipAddress, userAgent);
            return Ok(response);
        }
        catch (Core.Exceptions.AccountNotFoundException)
        {
            return Unauthorized(new { error = "AccountNotFound", message = "Account not found" });
        }
        catch (Core.Exceptions.InvalidCredentialsException)
        {
            return Unauthorized(new { error = "InvalidCredentials", message = "Invalid email or password" });
        }
        catch (Core.Exceptions.AccountLockedException ex)
        {
            return StatusCode(403, new { error = "AccountLocked", message = ex.Message, details = new { lockedUntil = ex.LockedUntil } });
        }
        catch (Core.Exceptions.AccountSuspendedException ex)
        {
            return StatusCode(403, new { error = "AccountSuspended", message = ex.Message });
        }
    }

    [HttpPost("refresh")]
    public async Task<ActionResult<TokenResponse>> Refresh([FromBody] RefreshTokenRequest request)
    {
        if (!ModelState.IsValid)
        {
            return BadRequest(ModelState);
        }

        try
        {
            var response = await _authService.RefreshTokenAsync(request);
            return Ok(response);
        }
        catch (Core.Exceptions.InvalidCredentialsException ex)
        {
            return Unauthorized(new { error = "InvalidCredentials", message = ex.Message });
        }
        catch (Core.Exceptions.AccountNotFoundException)
        {
            return Unauthorized(new { error = "AccountNotFound", message = "Account not found" });
        }
        catch (Core.Exceptions.AccountSuspendedException ex)
        {
            return StatusCode(403, new { error = "AccountSuspended", message = ex.Message });
        }
    }

    [HttpPost("logout")]
    public async Task<ActionResult> Logout([FromBody] RefreshTokenRequest? request)
    {
        var refreshToken = request?.RefreshToken ?? Request.Cookies["refreshToken"];

        if (string.IsNullOrEmpty(refreshToken))
        {
            return BadRequest(new { error = "InvalidRequest", message = "Refresh token is required" });
        }

        try
        {
            await _authService.LogoutAsync(refreshToken);
            return Ok(new { success = true, message = "Logged out successfully" });
        }
        catch (Core.Exceptions.InvalidCredentialsException)
        {
            // Even if token is invalid, return success to prevent token enumeration
            return Ok(new { success = true, message = "Logged out successfully" });
        }
    }

    [HttpGet("profile")]
    [AuthorizeRole("Viewer", "Admin")]
    public async Task<ActionResult<UserProfile>> GetProfile()
    {
        var userId = User.FindFirst(ClaimTypes.NameIdentifier)?.Value ?? User.FindFirst("sub")?.Value;
        if (string.IsNullOrEmpty(userId))
        {
            return Unauthorized(new { error = "Unauthorized", message = "Invalid token" });
        }

        try
        {
            var profile = await _authService.GetProfileAsync(userId);
            return Ok(profile);
        }
        catch (Core.Exceptions.AccountNotFoundException)
        {
            return NotFound(new { error = "AccountNotFound", message = "User not found" });
        }
    }

    [HttpGet("validate")]
    [AuthorizeRole("Viewer", "Admin")]
    public ActionResult Validate()
    {
        var userId = User.FindFirst(ClaimTypes.NameIdentifier)?.Value ?? User.FindFirst("sub")?.Value ?? string.Empty;
        var email = User.FindFirst(ClaimTypes.Email)?.Value ?? User.FindFirst("email")?.Value ?? string.Empty;
        var role = User.FindFirst(ClaimTypes.Role)?.Value ?? User.FindFirst("role")?.Value ?? string.Empty;

        return Ok(new
        {
            userId,
            email,
            role,
            isValid = true
        });
    }
}
