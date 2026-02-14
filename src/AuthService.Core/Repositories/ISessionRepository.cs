using AuthService.Core.Models;

namespace AuthService.Core.Repositories;

public interface ISessionRepository
{
    /// <summary>
    /// Creates a new session with refresh token
    /// </summary>
    Task<Session> CreateSessionAsync(Session session, CancellationToken cancellationToken = default);

    /// <summary>
    /// Gets a session by session ID
    /// </summary>
    Task<Session?> GetSessionAsync(string sessionId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Gets a session by refresh token
    /// </summary>
    Task<Session?> GetSessionByRefreshTokenAsync(string refreshToken, CancellationToken cancellationToken = default);

    /// <summary>
    /// Gets all active sessions for a user
    /// </summary>
    Task<List<Session>> GetUserSessionsAsync(string userId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Deletes a session (logout)
    /// </summary>
    Task DeleteSessionAsync(string sessionId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Updates session's last activity timestamp
    /// </summary>
    Task UpdateLastActivityAsync(string sessionId, DateTime lastActivity, CancellationToken cancellationToken = default);
}
