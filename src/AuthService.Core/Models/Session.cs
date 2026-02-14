namespace AuthService.Core.Models;

public class Session
{
    public string SessionId { get; set; } = string.Empty;
    public string UserId { get; set; } = string.Empty;
    public string RefreshToken { get; set; } = string.Empty; // Hashed refresh token
    public string IpAddress { get; set; } = string.Empty;
    public string UserAgent { get; set; } = string.Empty;
    public DateTime CreatedAt { get; set; }
    public DateTime ExpiresAt { get; set; } // TTL attribute
    public DateTime LastActivityAt { get; set; }
}
