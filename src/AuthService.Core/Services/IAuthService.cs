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
}
