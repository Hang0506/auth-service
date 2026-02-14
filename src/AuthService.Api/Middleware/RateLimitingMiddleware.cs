using AuthService.Core.Repositories;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using System.Net;

namespace AuthService.Api.Middleware;

/// <summary>
/// Rate limiting middleware that limits login attempts per IP address
/// </summary>
public class RateLimitingMiddleware
{
    private readonly RequestDelegate _next;
    private readonly IConfiguration _configuration;
    private readonly ILogger<RateLimitingMiddleware> _logger;

    public RateLimitingMiddleware(
        RequestDelegate next,
        IConfiguration configuration,
        ILogger<RateLimitingMiddleware> logger)
    {
        _next = next;
        _configuration = configuration;
        _logger = logger;
    }

    public async Task InvokeAsync(HttpContext context)
    {
        // Only apply rate limiting to login endpoint
        if (!context.Request.Path.StartsWithSegments("/api/v1/auth/login", StringComparison.OrdinalIgnoreCase) ||
            context.Request.Method != "POST")
        {
            await _next(context);
            return;
        }

        var ipAddress = GetClientIpAddress(context);
        var maxAttempts = int.Parse(_configuration["RateLimiting:MaxAttempts"] ?? "5");
        var windowMinutes = int.Parse(_configuration["RateLimiting:WindowMinutes"] ?? "15");
        var since = DateTime.UtcNow.AddMinutes(-windowMinutes);

        try
        {
            // Get scoped service from request services
            var authAttemptRepository = context.RequestServices.GetRequiredService<IAuthAttemptRepository>();
            var failedAttempts = await authAttemptRepository.GetFailedAttemptsCountAsync(ipAddress, since);

            if (failedAttempts >= maxAttempts)
            {
                _logger.LogWarning("Rate limit exceeded for IP: {IpAddress}, attempts: {Attempts}", ipAddress, failedAttempts);
                context.Response.StatusCode = (int)HttpStatusCode.TooManyRequests;
                context.Response.ContentType = "application/json";
                await context.Response.WriteAsJsonAsync(new
                {
                    error = "TooManyRequests",
                    message = $"Too many login attempts. Please try again after {windowMinutes} minutes.",
                    retryAfter = windowMinutes * 60 // seconds
                });
                return;
            }
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Error checking rate limit for IP: {IpAddress}. Allowing request to proceed (fail open).", ipAddress);
            // On error, allow the request to proceed (fail open)
            // This ensures service continues to work even if DynamoDB Local has issues
        }

        await _next(context);
    }

    private string GetClientIpAddress(HttpContext context)
    {
        // Check for forwarded IP (from proxy/load balancer)
        var forwardedFor = context.Request.Headers["X-Forwarded-For"].FirstOrDefault();
        if (!string.IsNullOrEmpty(forwardedFor))
        {
            var ips = forwardedFor.Split(',');
            if (ips.Length > 0)
            {
                return ips[0].Trim();
            }
        }

        var realIp = context.Request.Headers["X-Real-IP"].FirstOrDefault();
        if (!string.IsNullOrEmpty(realIp))
        {
            return realIp;
        }

        return context.Connection.RemoteIpAddress?.ToString() ?? "unknown";
    }
}
