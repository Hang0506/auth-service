namespace AuthService.Core.Models;

public class AuthenticationAttempt
{
    public string AttemptId { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public string? UserId { get; set; }
    public DateTime Timestamp { get; set; }
    public bool Success { get; set; }
    public string IpAddress { get; set; } = string.Empty;
    public string UserAgent { get; set; } = string.Empty;
    public string? FailureReason { get; set; }
    public string? Role { get; set; }
}
