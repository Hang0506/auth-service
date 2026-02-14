using System.Net;
using System.Text.Json;
using AuthService.Core.Exceptions;

namespace AuthService.Api.Middleware;

public class ErrorHandlingMiddleware
{
    private readonly RequestDelegate _next;
    private readonly ILogger<ErrorHandlingMiddleware> _logger;

    public ErrorHandlingMiddleware(RequestDelegate next, ILogger<ErrorHandlingMiddleware> logger)
    {
        _next = next;
        _logger = logger;
    }

    public async Task InvokeAsync(HttpContext context)
    {
        try
        {
            await _next(context);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "An error occurred: {Message}", ex.Message);
            await HandleExceptionAsync(context, ex);
        }
    }

    private static Task HandleExceptionAsync(HttpContext context, Exception exception)
    {
        var code = exception switch
        {
            InvalidCredentialsException => HttpStatusCode.Unauthorized,
            AccountNotFoundException => HttpStatusCode.NotFound,
            AccountLockedException => HttpStatusCode.Forbidden,
            AccountSuspendedException => HttpStatusCode.Forbidden,
            _ => HttpStatusCode.InternalServerError
        };

        var result = JsonSerializer.Serialize(new
        {
            error = exception.GetType().Name,
            message = exception.Message,
            details = exception is AccountLockedException lockedEx
                ? new { lockedUntil = lockedEx.LockedUntil }
                : null
        });

        context.Response.ContentType = "application/json";
        context.Response.StatusCode = (int)code;
        return context.Response.WriteAsync(result);
    }
}
