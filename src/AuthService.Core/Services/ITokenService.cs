using AuthService.Core.Models;

namespace AuthService.Core.Services;

public interface ITokenService
{
    /// <summary>
    /// Generates JWT access token for a user
    /// </summary>
    string GenerateAccessToken(User user);

    /// <summary>
    /// Generates JWT refresh token
    /// </summary>
    string GenerateRefreshToken();

    /// <summary>
    /// Validates and extracts user information from access token
    /// </summary>
    TokenValidationResult? ValidateAccessToken(string token);
}

public class TokenValidationResult
{
    public string UserId { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public string Role { get; set; } = string.Empty;
    public DateTime ExpiresAt { get; set; }
}
