using AuthService.Core.Models;

namespace AuthService.Core.Repositories;

public interface IAuthAttemptRepository
{
    /// <summary>
    /// Logs an authentication attempt
    /// </summary>
    Task LogAttemptAsync(AuthenticationAttempt attempt, CancellationToken cancellationToken = default);

    /// <summary>
    /// Gets recent failed attempts for an IP address within a time window
    /// </summary>
    Task<int> GetFailedAttemptsCountAsync(string ipAddress, DateTime since, CancellationToken cancellationToken = default);

    /// <summary>
    /// Gets recent failed attempts for an email within a time window
    /// </summary>
    Task<int> GetFailedAttemptsCountByEmailAsync(string email, DateTime since, CancellationToken cancellationToken = default);
}
