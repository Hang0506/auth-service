using Amazon.DynamoDBv2;
using Amazon.DynamoDBv2.Model;
using AuthService.Core.Models;
using AuthService.Core.Repositories;
using AuthService.Infrastructure.DynamoDb;
using Microsoft.Extensions.Logging;

namespace AuthService.Infrastructure.DynamoDb;

public class DynamoDbSessionRepository : ISessionRepository
{
    private readonly IAmazonDynamoDB _dynamoDbClient;
    private readonly DynamoDbContext _context;
    private readonly ILogger<DynamoDbSessionRepository> _logger;

    public DynamoDbSessionRepository(
        IAmazonDynamoDB dynamoDbClient,
        DynamoDbContext context,
        ILogger<DynamoDbSessionRepository> logger)
    {
        _dynamoDbClient = dynamoDbClient;
        _context = context;
        _logger = logger;
    }

    public async Task<Session> CreateSessionAsync(Session session, CancellationToken cancellationToken = default)
    {
        try
        {
            var item = new Dictionary<string, AttributeValue>
            {
                ["PK"] = new AttributeValue { S = session.SessionId },
                ["SK"] = new AttributeValue { S = "METADATA" },
                ["sessionId"] = new AttributeValue { S = session.SessionId },
                ["userId"] = new AttributeValue { S = session.UserId },
                ["refreshToken"] = new AttributeValue { S = session.RefreshToken },
                ["ipAddress"] = new AttributeValue { S = session.IpAddress },
                ["userAgent"] = new AttributeValue { S = session.UserAgent },
                ["createdAt"] = new AttributeValue { S = session.CreatedAt.ToString("O") },
                ["expiresAt"] = new AttributeValue { S = session.ExpiresAt.ToString("O") },
                ["lastActivityAt"] = new AttributeValue { S = session.LastActivityAt.ToString("O") }
            };

            var request = new PutItemRequest
            {
                TableName = _context.SessionsTableName,
                Item = item
            };

            await _dynamoDbClient.PutItemAsync(request, cancellationToken);
            return session;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error creating session: {SessionId}", session.SessionId);
            throw;
        }
    }

    public async Task<Session?> GetSessionAsync(string sessionId, CancellationToken cancellationToken = default)
    {
        try
        {
            var request = new GetItemRequest
            {
                TableName = _context.SessionsTableName,
                Key = new Dictionary<string, AttributeValue>
                {
                    ["PK"] = new AttributeValue { S = sessionId },
                    ["SK"] = new AttributeValue { S = "METADATA" }
                }
            };

            var response = await _dynamoDbClient.GetItemAsync(request, cancellationToken);

            if (!response.Item.Any())
                return null;

            return MapToSession(response.Item);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting session: {SessionId}", sessionId);
            throw;
        }
    }

    public async Task<Session?> GetSessionByRefreshTokenAsync(string refreshToken, CancellationToken cancellationToken = default)
    {
        // Note: This uses Scan which is not efficient for large datasets
        // TODO: Add GSI on refreshToken for better performance in production
        try
        {
            var request = new ScanRequest
            {
                TableName = _context.SessionsTableName,
                FilterExpression = "refreshToken = :refreshToken",
                ExpressionAttributeValues = new Dictionary<string, AttributeValue>
                {
                    [":refreshToken"] = new AttributeValue { S = refreshToken }
                }
            };

            var response = await _dynamoDbClient.ScanAsync(request, cancellationToken);

            if (!response.Items.Any())
                return null;

            return MapToSession(response.Items.First());
        }
        catch (ResourceNotFoundException ex)
        {
            _logger.LogWarning(ex, "Sessions table not found. Run with DynamoDB:CreateTablesOnStartup=true or create tables manually.");
            return null;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting session by refresh token");
            throw;
        }
    }

    public async Task<List<Session>> GetUserSessionsAsync(string userId, CancellationToken cancellationToken = default)
    {
        // Note: This requires a GSI on userId if needed for production
        // For now, we'll use scan (not efficient for large datasets)
        // TODO: Add GSI for userId if needed
        try
        {
            var request = new ScanRequest
            {
                TableName = _context.SessionsTableName,
                FilterExpression = "userId = :userId",
                ExpressionAttributeValues = new Dictionary<string, AttributeValue>
                {
                    [":userId"] = new AttributeValue { S = userId }
                }
            };

            var response = await _dynamoDbClient.ScanAsync(request, cancellationToken);

            return response.Items.Select(MapToSession).ToList();
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting user sessions: {UserId}", userId);
            throw;
        }
    }

    public async Task DeleteSessionAsync(string sessionId, CancellationToken cancellationToken = default)
    {
        try
        {
            var request = new DeleteItemRequest
            {
                TableName = _context.SessionsTableName,
                Key = new Dictionary<string, AttributeValue>
                {
                    ["PK"] = new AttributeValue { S = sessionId },
                    ["SK"] = new AttributeValue { S = "METADATA" }
                }
            };

            await _dynamoDbClient.DeleteItemAsync(request, cancellationToken);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error deleting session: {SessionId}", sessionId);
            throw;
        }
    }

    public async Task UpdateLastActivityAsync(string sessionId, DateTime lastActivity, CancellationToken cancellationToken = default)
    {
        try
        {
            var request = new UpdateItemRequest
            {
                TableName = _context.SessionsTableName,
                Key = new Dictionary<string, AttributeValue>
                {
                    ["PK"] = new AttributeValue { S = sessionId },
                    ["SK"] = new AttributeValue { S = "METADATA" }
                },
                UpdateExpression = "SET lastActivityAt = :lastActivity",
                ExpressionAttributeValues = new Dictionary<string, AttributeValue>
                {
                    [":lastActivity"] = new AttributeValue { S = lastActivity.ToString("O") }
                }
            };

            await _dynamoDbClient.UpdateItemAsync(request, cancellationToken);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error updating last activity for session: {SessionId}", sessionId);
            throw;
        }
    }

    private Session MapToSession(Dictionary<string, AttributeValue> item)
    {
        return new Session
        {
            SessionId = item.GetValueOrDefault("sessionId")?.S ?? string.Empty,
            UserId = item.GetValueOrDefault("userId")?.S ?? string.Empty,
            RefreshToken = item.GetValueOrDefault("refreshToken")?.S ?? string.Empty,
            IpAddress = item.GetValueOrDefault("ipAddress")?.S ?? string.Empty,
            UserAgent = item.GetValueOrDefault("userAgent")?.S ?? string.Empty,
            CreatedAt = DateTime.Parse(item.GetValueOrDefault("createdAt")?.S ?? DateTime.UtcNow.ToString("O")),
            ExpiresAt = DateTime.Parse(item.GetValueOrDefault("expiresAt")?.S ?? DateTime.UtcNow.ToString("O")),
            LastActivityAt = DateTime.Parse(item.GetValueOrDefault("lastActivityAt")?.S ?? DateTime.UtcNow.ToString("O"))
        };
    }
}
