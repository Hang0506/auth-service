namespace AuthService.Core.Models;

public class PagedAdminUsersResult
{
    public List<AdminUserDto> Items { get; set; } = new();
    public string? NextPageToken { get; set; }
}
