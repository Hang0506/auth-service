using AuthService.Core.Exceptions;
using AuthService.Core.Models;
using AuthService.Core.Repositories;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;

namespace AuthService.Core.Services;

public class AuthService : IAuthService
{
    private readonly IUserRepository _userRepository;
    private readonly ISessionRepository _sessionRepository;
    private readonly IAuthAttemptRepository _authAttemptRepository;
    private readonly IPasswordHasher _passwordHasher;
    private readonly ITokenService _tokenService;
    private readonly IConfiguration _configuration;
    private readonly ILogger<AuthService> _logger;

    public AuthService(
        IUserRepository userRepository,
        ISessionRepository sessionRepository,
        IAuthAttemptRepository authAttemptRepository,
        IPasswordHasher passwordHasher,
        ITokenService tokenService,
        IConfiguration configuration,
        ILogger<AuthService> logger)
    {
        _userRepository = userRepository;
        _sessionRepository = sessionRepository;
        _authAttemptRepository = authAttemptRepository;
        _passwordHasher = passwordHasher;
        _tokenService = tokenService;
        _configuration = configuration;
        _logger = logger;
    }

    public async Task<LoginResponse> LoginAsync(LoginRequest request, string ipAddress, string userAgent, CancellationToken cancellationToken = default)
    {
        // Normalize email
        var email = request.Email.Trim().ToLowerInvariant();

        // Find user by email
        var user = await _userRepository.GetByEmailAsync(email, cancellationToken);
        if (user == null)
        {
            _logger.LogWarning("Login attempt with non-existent email: {Email} from {IpAddress}", email, ipAddress);
            
            // Log failed attempt
            await LogAuthAttemptAsync(email, null, false, ipAddress, userAgent, "AccountNotFound", cancellationToken);
            
            throw new AccountNotFoundException(email);
        }

        // Check account status
        if (user.AccountStatus == "Suspended")
        {
            _logger.LogWarning("Login attempt for suspended account: {Email}", email);
            await LogAuthAttemptAsync(email, user.UserId, false, ipAddress, userAgent, "AccountSuspended", cancellationToken);
            throw new AccountSuspendedException();
        }

        if (user.AccountStatus == "Deactivated")
        {
            _logger.LogWarning("Login attempt for deactivated account: {Email}", email);
            await LogAuthAttemptAsync(email, user.UserId, false, ipAddress, userAgent, "AccountDeactivated", cancellationToken);
            throw new AccountSuspendedException("Account is deactivated");
        }

        // Check if account is locked
        if (user.LockedUntil.HasValue && user.LockedUntil.Value > DateTime.UtcNow)
        {
            _logger.LogWarning("Login attempt for locked account: {Email}, locked until {LockedUntil}", email, user.LockedUntil);
            await LogAuthAttemptAsync(email, user.UserId, false, ipAddress, userAgent, "AccountLocked", cancellationToken);
            throw new AccountLockedException(user.LockedUntil.Value);
        }

        // Verify password
        if (!_passwordHasher.VerifyPassword(request.Password, user.PasswordHash))
        {
            _logger.LogWarning("Invalid password for user: {Email} from {IpAddress}", email, ipAddress);
            
            // Increment failed attempts
            await _userRepository.IncrementFailedLoginAttemptsAsync(user.UserId, cancellationToken);
            
            // Lock account if too many failed attempts
            var maxAttempts = int.Parse(_configuration["RateLimiting:MaxAttempts"] ?? "5");
            var failureReason = user.FailedLoginAttempts + 1 >= maxAttempts ? "AccountLocked" : "InvalidPassword";
            
            if (user.FailedLoginAttempts + 1 >= maxAttempts)
            {
                var lockDurationMinutes = int.Parse(_configuration["RateLimiting:LockDurationMinutes"] ?? "15");
                var lockedUntil = DateTime.UtcNow.AddMinutes(lockDurationMinutes);
                await _userRepository.LockAccountUntilAsync(user.UserId, lockedUntil, cancellationToken);
                await LogAuthAttemptAsync(email, user.UserId, false, ipAddress, userAgent, failureReason, cancellationToken);
                throw new AccountLockedException(lockedUntil);
            }

            await LogAuthAttemptAsync(email, user.UserId, false, ipAddress, userAgent, failureReason, cancellationToken);
            throw new InvalidCredentialsException();
        }

        // Successful login - reset failed attempts and update last login
        await _userRepository.ResetFailedLoginAttemptsAsync(user.UserId, cancellationToken);
        await _userRepository.UpdateLastLoginAsync(user.UserId, DateTime.UtcNow, cancellationToken);

        _logger.LogInformation("Successful login for user: {Email} ({Role})", email, user.Role);

        // Log successful attempt
        await LogAuthAttemptAsync(email, user.UserId, true, ipAddress, userAgent, null, cancellationToken, user.Role);

        // Generate tokens
        var accessToken = _tokenService.GenerateAccessToken(user);
        var refreshToken = _tokenService.GenerateRefreshToken();
        var expiresIn = int.Parse(_configuration["Jwt:AccessTokenExpirationMinutes"] ?? "15") * 60;

        // Create session with refresh token
        var refreshTokenExpirationDays = int.Parse(_configuration["Jwt:RefreshTokenExpirationDays"] ?? "7");
        var sessionId = Guid.NewGuid().ToString();
        var session = new Session
        {
            SessionId = sessionId,
            UserId = user.UserId,
            RefreshToken = refreshToken, // Store plain refresh token (in production, hash it)
            IpAddress = ipAddress,
            UserAgent = userAgent,
            CreatedAt = DateTime.UtcNow,
            ExpiresAt = DateTime.UtcNow.AddDays(refreshTokenExpirationDays),
            LastActivityAt = DateTime.UtcNow
        };

        await _sessionRepository.CreateSessionAsync(session, cancellationToken);

        return new LoginResponse
        {
            AccessToken = accessToken,
            RefreshToken = refreshToken,
            ExpiresIn = expiresIn,
            User = new UserProfile
            {
                UserId = user.UserId,
                Email = user.Email,
                Role = user.Role,
                AccountStatus = user.AccountStatus,
                CreatedAt = user.CreatedAt,
                LastLoginAt = DateTime.UtcNow
            }
        };
    }

    public async Task<TokenResponse> RefreshTokenAsync(RefreshTokenRequest request, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrEmpty(request.RefreshToken))
        {
            throw new InvalidCredentialsException("Refresh token is required");
        }

        // Find session by refresh token
        var session = await _sessionRepository.GetSessionByRefreshTokenAsync(request.RefreshToken, cancellationToken);

        if (session == null)
        {
            _logger.LogWarning("Refresh token not found: {RefreshToken}", request.RefreshToken);
            throw new InvalidCredentialsException("Invalid refresh token");
        }

        // Check if session is expired
        if (session.ExpiresAt < DateTime.UtcNow)
        {
            _logger.LogWarning("Refresh token expired: {SessionId}", session.SessionId);
            await _sessionRepository.DeleteSessionAsync(session.SessionId, cancellationToken);
            throw new InvalidCredentialsException("Refresh token has expired");
        }

        // Get user to generate new access token
        var user = await _userRepository.GetByIdAsync(session.UserId, cancellationToken);
        if (user == null)
        {
            _logger.LogWarning("User not found for session: {SessionId}, UserId: {UserId}", session.SessionId, session.UserId);
            await _sessionRepository.DeleteSessionAsync(session.SessionId, cancellationToken);
            throw new AccountNotFoundException(session.UserId);
        }

        // Check account status
        if (user.AccountStatus == "Suspended" || user.AccountStatus == "Deactivated")
        {
            _logger.LogWarning("Refresh token attempt for suspended/deactivated account: {UserId}", user.UserId);
            await _sessionRepository.DeleteSessionAsync(session.SessionId, cancellationToken);
            throw new AccountSuspendedException();
        }

        // Generate new access token and refresh token (rotation)
        var newAccessToken = _tokenService.GenerateAccessToken(user);
        var newRefreshToken = _tokenService.GenerateRefreshToken();
        var expiresIn = int.Parse(_configuration["Jwt:AccessTokenExpirationMinutes"] ?? "15") * 60;

        // Update session with new refresh token
        var refreshTokenExpirationDays = int.Parse(_configuration["Jwt:RefreshTokenExpirationDays"] ?? "7");
        session.RefreshToken = newRefreshToken;
        session.ExpiresAt = DateTime.UtcNow.AddDays(refreshTokenExpirationDays);
        session.LastActivityAt = DateTime.UtcNow;

        // Delete old session and create new one (or update existing)
        await _sessionRepository.DeleteSessionAsync(session.SessionId, cancellationToken);
        await _sessionRepository.CreateSessionAsync(session, cancellationToken);

        _logger.LogInformation("Token refreshed successfully for user: {UserId}", user.UserId);

        return new TokenResponse
        {
            AccessToken = newAccessToken,
            RefreshToken = newRefreshToken,
            ExpiresIn = expiresIn
        };
    }

    public async Task LogoutAsync(string refreshToken, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrEmpty(refreshToken))
        {
            throw new InvalidCredentialsException("Refresh token is required");
        }

        // Find session by refresh token
        var session = await _sessionRepository.GetSessionByRefreshTokenAsync(refreshToken, cancellationToken);

        if (session != null)
        {
            await _sessionRepository.DeleteSessionAsync(session.SessionId, cancellationToken);
            _logger.LogInformation("Session deleted for logout: {SessionId}, UserId: {UserId}", session.SessionId, session.UserId);
        }
        else
        {
            _logger.LogWarning("Logout attempted with invalid refresh token");
        }
    }

    public async Task<UserProfile> GetProfileAsync(string userId, CancellationToken cancellationToken = default)
    {
        var user = await _userRepository.GetByIdAsync(userId, cancellationToken);
        if (user == null)
        {
            throw new AccountNotFoundException(userId);
        }

        return new UserProfile
        {
            UserId = user.UserId,
            Email = user.Email,
            Role = user.Role,
            AccountStatus = user.AccountStatus,
            CreatedAt = user.CreatedAt,
            LastLoginAt = user.LastLoginAt
        };
    }

    private async Task LogAuthAttemptAsync(
        string email,
        string? userId,
        bool success,
        string ipAddress,
        string userAgent,
        string? failureReason,
        CancellationToken cancellationToken,
        string? role = null)
    {
        try
        {
            var attempt = new AuthenticationAttempt
            {
                AttemptId = Guid.NewGuid().ToString(),
                Email = email,
                UserId = userId,
                Timestamp = DateTime.UtcNow,
                Success = success,
                IpAddress = ipAddress,
                UserAgent = userAgent,
                FailureReason = failureReason,
                Role = role
            };

            await _authAttemptRepository.LogAttemptAsync(attempt, cancellationToken);
        }
        catch (Exception ex)
        {
            // Log error but don't fail the request
            _logger.LogError(ex, "Failed to log authentication attempt for {Email}", email);
        }
    }

    public async Task<PagedAdminUsersResult> ListUsersAsync(int pageSize, string? pageToken, CancellationToken cancellationToken = default)
    {
        var (items, nextToken) = await _userRepository.ListAsync(pageSize, pageToken, cancellationToken);
        return new PagedAdminUsersResult
        {
            Items = items.Select(MapToAdminDto).ToList(),
            NextPageToken = nextToken
        };
    }

    public async Task<AdminUserDto?> GetUserForAdminAsync(string userId, CancellationToken cancellationToken = default)
    {
        var user = await _userRepository.GetByIdAsync(userId, cancellationToken);
        return user == null ? null : MapToAdminDto(user);
    }

    public async Task LockUserAsync(string userId, DateTime lockedUntil, CancellationToken cancellationToken = default)
    {
        var user = await _userRepository.GetByIdAsync(userId, cancellationToken);
        if (user == null) throw new AccountNotFoundException(userId);
        await _userRepository.LockAccountUntilAsync(userId, lockedUntil, cancellationToken);
    }

    public async Task UnlockUserAsync(string userId, CancellationToken cancellationToken = default)
    {
        var user = await _userRepository.GetByIdAsync(userId, cancellationToken);
        if (user == null) throw new AccountNotFoundException(userId);
        await _userRepository.UnlockAccountAsync(userId, cancellationToken);
    }

    public async Task UpdateUserRoleAsync(string userId, string role, CancellationToken cancellationToken = default)
    {
        var user = await _userRepository.GetByIdAsync(userId, cancellationToken);
        if (user == null) throw new AccountNotFoundException(userId);
        if (role != "Admin" && role != "Viewer")
            throw new InvalidOperationException("Role must be Admin or Viewer.");
        await _userRepository.UpdateRoleAsync(userId, role, cancellationToken);
    }

    public async Task<AdminStatsResult> GetAdminStatsAsync(CancellationToken cancellationToken = default)
    {
        var totalUsers = await _userRepository.CountAsync(cancellationToken);
        return new AdminStatsResult { TotalUsers = totalUsers };
    }

    private static AdminUserDto MapToAdminDto(User user)
    {
        return new AdminUserDto
        {
            UserId = user.UserId,
            Email = user.Email,
            Role = user.Role,
            AccountStatus = user.AccountStatus,
            CreatedAt = user.CreatedAt,
            UpdatedAt = user.UpdatedAt,
            LastLoginAt = user.LastLoginAt,
            FailedLoginAttempts = user.FailedLoginAttempts,
            LockedUntil = user.LockedUntil
        };
    }
}
