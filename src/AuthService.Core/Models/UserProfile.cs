namespace AuthService.Core.Models;

public class UserProfile
{
    public string UserId { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public string Role { get; set; } = "Viewer";
    public string AccountStatus { get; set; } = "Active";
    public DateTime CreatedAt { get; set; }
    public DateTime? LastLoginAt { get; set; }
}
