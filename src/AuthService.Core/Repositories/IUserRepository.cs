using AuthService.Core.Models;

namespace AuthService.Core.Repositories;

public interface IUserRepository
{
    /// <summary>
    /// Gets a user by email address
    /// </summary>
    Task<User?> GetByEmailAsync(string email, CancellationToken cancellationToken = default);

    /// <summary>
    /// Gets a user by user ID
    /// </summary>
    Task<User?> GetByIdAsync(string userId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Updates user's last login timestamp
    /// </summary>
    Task UpdateLastLoginAsync(string userId, DateTime loginTime, CancellationToken cancellationToken = default);

    /// <summary>
    /// Increments failed login attempts counter
    /// </summary>
    Task IncrementFailedLoginAttemptsAsync(string userId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Resets failed login attempts counter
    /// </summary>
    Task ResetFailedLoginAttemptsAsync(string userId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Locks user account until specified time
    /// </summary>
    Task LockAccountUntilAsync(string userId, DateTime lockedUntil, CancellationToken cancellationToken = default);

    /// <summary>
    /// Unlocks user account (clears lockedUntil and resets failed attempts).
    /// </summary>
    Task UnlockAccountAsync(string userId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Updates user role (Admin or Viewer).
    /// </summary>
    Task UpdateRoleAsync(string userId, string role, CancellationToken cancellationToken = default);

    /// <summary>
    /// Lists users with pagination (Scan with SK = METADATA).
    /// </summary>
    Task<(List<User> Items, string? NextPageToken)> ListAsync(int pageSize, string? pageToken, CancellationToken cancellationToken = default);

    /// <summary>
    /// Returns total number of users (Scan with Select COUNT).
    /// </summary>
    Task<int> CountAsync(CancellationToken cancellationToken = default);
}
