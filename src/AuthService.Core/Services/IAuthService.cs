using AuthService.Core.Models;

namespace AuthService.Core.Services;

public interface IAuthService
{
    /// <summary>
    /// Authenticates a user with email and password
    /// </summary>
    Task<LoginResponse> LoginAsync(LoginRequest request, string ipAddress, string userAgent, CancellationToken cancellationToken = default);

    /// <summary>
    /// Refreshes an access token using a refresh token
    /// </summary>
    Task<TokenResponse> RefreshTokenAsync(RefreshTokenRequest request, CancellationToken cancellationToken = default);

    /// <summary>
    /// Logs out a user by invalidating their refresh token
    /// </summary>
    Task LogoutAsync(string refreshToken, CancellationToken cancellationToken = default);

    /// <summary>
    /// Gets the current user profile from an access token
    /// </summary>
    Task<UserProfile> GetProfileAsync(string userId, CancellationToken cancellationToken = default);

    // Admin-only
    Task<PagedAdminUsersResult> ListUsersAsync(int pageSize, string? pageToken, CancellationToken cancellationToken = default);
    Task<AdminUserDto?> GetUserForAdminAsync(string userId, CancellationToken cancellationToken = default);
    Task LockUserAsync(string userId, DateTime lockedUntil, CancellationToken cancellationToken = default);
    Task UnlockUserAsync(string userId, CancellationToken cancellationToken = default);
    Task UpdateUserRoleAsync(string userId, string role, CancellationToken cancellationToken = default);

    Task<AdminStatsResult> GetAdminStatsAsync(CancellationToken cancellationToken = default);
}

public class AdminStatsResult
{
    public int TotalUsers { get; set; }
}
