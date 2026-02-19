using AuthService.Api.Filters;
using AuthService.Core.Exceptions;
using AuthService.Core.Models;
using AuthService.Core.Services;
using Microsoft.AspNetCore.Mvc;

namespace AuthService.Api.Controllers;

[ApiController]
[Route("api/v1/auth/admin")]
[AuthorizeRole("Admin")]
public class AuthAdminController : ControllerBase
{
    private readonly IAuthService _authService;
    private readonly ILogger<AuthAdminController> _logger;

    public AuthAdminController(IAuthService authService, ILogger<AuthAdminController> logger)
    {
        _authService = authService;
        _logger = logger;
    }

    /// <summary>Get admin dashboard stats (e.g. total users).</summary>
    [HttpGet("stats")]
    public async Task<ActionResult<AdminStatsResult>> GetStats(CancellationToken cancellationToken = default)
    {
        try
        {
            var result = await _authService.GetAdminStatsAsync(cancellationToken);
            return Ok(result);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting admin stats");
            return StatusCode(500, new { error = "InternalServerError", message = "An error occurred." });
        }
    }

    /// <summary>List users with pagination.</summary>
    [HttpGet("users")]
    public async Task<ActionResult<PagedAdminUsersResult>> ListUsers(
        [FromQuery] int pageSize = 20,
        [FromQuery] string? pageToken = null,
        CancellationToken cancellationToken = default)
    {
        try
        {
            var result = await _authService.ListUsersAsync(Math.Min(Math.Max(pageSize, 1), 50), pageToken, cancellationToken);
            return Ok(result);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error listing users");
            return StatusCode(500, new { error = "InternalServerError", message = "An error occurred while listing users." });
        }
    }

    /// <summary>Get user by ID (no password).</summary>
    [HttpGet("users/{id}")]
    public async Task<ActionResult<AdminUserDto>> GetUser(string id, CancellationToken cancellationToken = default)
    {
        try
        {
            var user = await _authService.GetUserForAdminAsync(id, cancellationToken);
            if (user == null)
                return NotFound(new { error = "NotFound", message = "User not found." });
            return Ok(user);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting user: {UserId}", id);
            return StatusCode(500, new { error = "InternalServerError", message = "An error occurred." });
        }
    }

    /// <summary>Lock user account until a given time (e.g. 24h from now).</summary>
    [HttpPost("users/{id}/lock")]
    public async Task<IActionResult> LockUser(
        string id,
        [FromBody] LockUserRequest? request,
        CancellationToken cancellationToken = default)
    {
        try
        {
            var lockedUntil = request?.LockedUntil ?? DateTime.UtcNow.AddHours(24);
            await _authService.LockUserAsync(id, lockedUntil, cancellationToken);
            return Ok(new { success = true, message = "User locked.", lockedUntil });
        }
        catch (AccountNotFoundException)
        {
            return NotFound(new { error = "NotFound", message = "User not found." });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error locking user: {UserId}", id);
            return StatusCode(500, new { error = "InternalServerError", message = "An error occurred." });
        }
    }

    /// <summary>Unlock user account.</summary>
    [HttpPost("users/{id}/unlock")]
    public async Task<IActionResult> UnlockUser(string id, CancellationToken cancellationToken = default)
    {
        try
        {
            await _authService.UnlockUserAsync(id, cancellationToken);
            return Ok(new { success = true, message = "User unlocked." });
        }
        catch (AccountNotFoundException)
        {
            return NotFound(new { error = "NotFound", message = "User not found." });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error unlocking user: {UserId}", id);
            return StatusCode(500, new { error = "InternalServerError", message = "An error occurred." });
        }
    }

    /// <summary>Update user role (Admin or Viewer).</summary>
    [HttpPatch("users/{id}/role")]
    public async Task<IActionResult> UpdateRole(
        string id,
        [FromBody] UpdateRoleRequest request,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrEmpty(request?.Role))
            return BadRequest(new { error = "BadRequest", message = "Role is required." });
        if (request.Role != "Admin" && request.Role != "Viewer")
            return BadRequest(new { error = "BadRequest", message = "Role must be Admin or Viewer." });

        try
        {
            await _authService.UpdateUserRoleAsync(id, request.Role, cancellationToken);
            return Ok(new { success = true, message = "Role updated.", role = request.Role });
        }
        catch (AccountNotFoundException)
        {
            return NotFound(new { error = "NotFound", message = "User not found." });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error updating role for user: {UserId}", id);
            return StatusCode(500, new { error = "InternalServerError", message = "An error occurred." });
        }
    }
}

public class LockUserRequest
{
    public DateTime? LockedUntil { get; set; }
}

public class UpdateRoleRequest
{
    public string Role { get; set; } = string.Empty;
}
