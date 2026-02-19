using Amazon.DynamoDBv2;
using Amazon.DynamoDBv2.Model;
using AuthService.Core.Models;
using AuthService.Core.Repositories;
using AuthService.Infrastructure.DynamoDb;
using Microsoft.Extensions.Logging;
using System.Text;
using System.Text.Json;

namespace AuthService.Infrastructure.DynamoDb;

public class DynamoDbUserRepository : IUserRepository
{
    private readonly IAmazonDynamoDB _dynamoDbClient;
    private readonly DynamoDbContext _context;
    private readonly ILogger<DynamoDbUserRepository> _logger;

    public DynamoDbUserRepository(
        IAmazonDynamoDB dynamoDbClient,
        DynamoDbContext context,
        ILogger<DynamoDbUserRepository> logger)
    {
        _dynamoDbClient = dynamoDbClient;
        _context = context;
        _logger = logger;
    }

    public async Task<User?> GetByEmailAsync(string email, CancellationToken cancellationToken = default)
    {
        try
        {
            var request = new QueryRequest
            {
                TableName = _context.UsersTableName,
                IndexName = "email-index",
                KeyConditionExpression = "email = :email",
                ExpressionAttributeValues = new Dictionary<string, AttributeValue>
                {
                    [":email"] = new AttributeValue { S = email.ToLowerInvariant() }
                },
                Limit = 1
            };

            var response = await _dynamoDbClient.QueryAsync(request, cancellationToken);

            if (response.Items.Count == 0)
                return null;

            return MapToUser(response.Items[0]);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting user by email: {Email}", email);
            throw;
        }
    }

    public async Task<User?> GetByIdAsync(string userId, CancellationToken cancellationToken = default)
    {
        try
        {
            var request = new GetItemRequest
            {
                TableName = _context.UsersTableName,
                Key = new Dictionary<string, AttributeValue>
                {
                    ["PK"] = new AttributeValue { S = userId },
                    ["SK"] = new AttributeValue { S = "METADATA" }
                }
            };

            var response = await _dynamoDbClient.GetItemAsync(request, cancellationToken);

            if (!response.Item.Any())
                return null;

            return MapToUser(response.Item);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting user by ID: {UserId}", userId);
            throw;
        }
    }

    public async Task UpdateLastLoginAsync(string userId, DateTime loginTime, CancellationToken cancellationToken = default)
    {
        try
        {
            var request = new UpdateItemRequest
            {
                TableName = _context.UsersTableName,
                Key = new Dictionary<string, AttributeValue>
                {
                    ["PK"] = new AttributeValue { S = userId },
                    ["SK"] = new AttributeValue { S = "METADATA" }
                },
                UpdateExpression = "SET lastLoginAt = :loginTime, updatedAt = :updatedAt",
                ExpressionAttributeValues = new Dictionary<string, AttributeValue>
                {
                    [":loginTime"] = new AttributeValue { S = loginTime.ToString("O") },
                    [":updatedAt"] = new AttributeValue { S = DateTime.UtcNow.ToString("O") }
                }
            };

            await _dynamoDbClient.UpdateItemAsync(request, cancellationToken);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error updating last login for user: {UserId}", userId);
            throw;
        }
    }

    public async Task IncrementFailedLoginAttemptsAsync(string userId, CancellationToken cancellationToken = default)
    {
        try
        {
            var request = new UpdateItemRequest
            {
                TableName = _context.UsersTableName,
                Key = new Dictionary<string, AttributeValue>
                {
                    ["PK"] = new AttributeValue { S = userId },
                    ["SK"] = new AttributeValue { S = "METADATA" }
                },
                UpdateExpression = "ADD failedLoginAttempts :inc SET updatedAt = :updatedAt",
                ExpressionAttributeValues = new Dictionary<string, AttributeValue>
                {
                    [":inc"] = new AttributeValue { N = "1" },
                    [":updatedAt"] = new AttributeValue { S = DateTime.UtcNow.ToString("O") }
                }
            };

            await _dynamoDbClient.UpdateItemAsync(request, cancellationToken);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error incrementing failed login attempts for user: {UserId}", userId);
            throw;
        }
    }

    public async Task ResetFailedLoginAttemptsAsync(string userId, CancellationToken cancellationToken = default)
    {
        try
        {
            var request = new UpdateItemRequest
            {
                TableName = _context.UsersTableName,
                Key = new Dictionary<string, AttributeValue>
                {
                    ["PK"] = new AttributeValue { S = userId },
                    ["SK"] = new AttributeValue { S = "METADATA" }
                },
                UpdateExpression = "SET failedLoginAttempts = :zero, lockedUntil = :null, updatedAt = :updatedAt",
                ExpressionAttributeValues = new Dictionary<string, AttributeValue>
                {
                    [":zero"] = new AttributeValue { N = "0" },
                    [":null"] = new AttributeValue { NULL = true },
                    [":updatedAt"] = new AttributeValue { S = DateTime.UtcNow.ToString("O") }
                }
            };

            await _dynamoDbClient.UpdateItemAsync(request, cancellationToken);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error resetting failed login attempts for user: {UserId}", userId);
            throw;
        }
    }

    public async Task LockAccountUntilAsync(string userId, DateTime lockedUntil, CancellationToken cancellationToken = default)
    {
        try
        {
            var request = new UpdateItemRequest
            {
                TableName = _context.UsersTableName,
                Key = new Dictionary<string, AttributeValue>
                {
                    ["PK"] = new AttributeValue { S = userId },
                    ["SK"] = new AttributeValue { S = "METADATA" }
                },
                UpdateExpression = "SET lockedUntil = :lockedUntil, updatedAt = :updatedAt",
                ExpressionAttributeValues = new Dictionary<string, AttributeValue>
                {
                    [":lockedUntil"] = new AttributeValue { S = lockedUntil.ToString("O") },
                    [":updatedAt"] = new AttributeValue { S = DateTime.UtcNow.ToString("O") }
                }
            };

            await _dynamoDbClient.UpdateItemAsync(request, cancellationToken);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error locking account for user: {UserId}", userId);
            throw;
        }
    }

    public async Task UnlockAccountAsync(string userId, CancellationToken cancellationToken = default)
    {
        await ResetFailedLoginAttemptsAsync(userId, cancellationToken);
    }

    public async Task UpdateRoleAsync(string userId, string role, CancellationToken cancellationToken = default)
    {
        try
        {
            var request = new UpdateItemRequest
            {
                TableName = _context.UsersTableName,
                Key = new Dictionary<string, AttributeValue>
                {
                    ["PK"] = new AttributeValue { S = userId },
                    ["SK"] = new AttributeValue { S = "METADATA" }
                },
                UpdateExpression = "SET #role = :role, updatedAt = :updatedAt",
                ExpressionAttributeNames = new Dictionary<string, string> { ["#role"] = "role" },
                ExpressionAttributeValues = new Dictionary<string, AttributeValue>
                {
                    [":role"] = new AttributeValue { S = role },
                    [":updatedAt"] = new AttributeValue { S = DateTime.UtcNow.ToString("O") }
                }
            };

            await _dynamoDbClient.UpdateItemAsync(request, cancellationToken);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error updating role for user: {UserId}", userId);
            throw;
        }
    }

    public async Task<(List<User> Items, string? NextPageToken)> ListAsync(int pageSize, string? pageToken, CancellationToken cancellationToken = default)
    {
        try
        {
            var request = new ScanRequest
            {
                TableName = _context.UsersTableName,
                FilterExpression = "SK = :sk",
                ExpressionAttributeValues = new Dictionary<string, AttributeValue>
                {
                    [":sk"] = new AttributeValue { S = "METADATA" }
                },
                Limit = Math.Min(Math.Max(pageSize, 1), 50)
            };

            if (!string.IsNullOrEmpty(pageToken))
            {
                try
                {
                    request.ExclusiveStartKey = DeserializePageToken(pageToken);
                }
                catch
                {
                    _logger.LogWarning("Invalid page token for ListUsers");
                }
            }

            var response = await _dynamoDbClient.ScanAsync(request, cancellationToken);
            var items = response.Items.Select(MapToUser).ToList();
            string? nextToken = null;
            if (response.LastEvaluatedKey != null && response.LastEvaluatedKey.Count > 0)
                nextToken = SerializePageToken(response.LastEvaluatedKey);
            return (items, nextToken);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error listing users");
            throw;
        }
    }

    private static string SerializePageToken(Dictionary<string, AttributeValue> key)
    {
        var dict = key.ToDictionary(kv => kv.Key, kv => kv.Value.S ?? kv.Value.N ?? "");
        return Convert.ToBase64String(Encoding.UTF8.GetBytes(JsonSerializer.Serialize(dict)));
    }

    private static Dictionary<string, AttributeValue> DeserializePageToken(string token)
    {
        var json = Encoding.UTF8.GetString(Convert.FromBase64String(token));
        var dict = JsonSerializer.Deserialize<Dictionary<string, string>>(json);
        if (dict == null) return new Dictionary<string, AttributeValue>();
        return dict.ToDictionary(kv => kv.Key, kv => new AttributeValue { S = kv.Value });
    }

    public async Task<int> CountAsync(CancellationToken cancellationToken = default)
    {
        try
        {
            var request = new ScanRequest
            {
                TableName = _context.UsersTableName,
                FilterExpression = "SK = :sk",
                ExpressionAttributeValues = new Dictionary<string, AttributeValue>
                {
                    [":sk"] = new AttributeValue { S = "METADATA" }
                },
                Select = Select.COUNT
            };
            var response = await _dynamoDbClient.ScanAsync(request, cancellationToken);
            return response.Count;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error counting users");
            throw;
        }
    }

    private User MapToUser(Dictionary<string, AttributeValue> item)
    {
        return new User
        {
            UserId = item.GetValueOrDefault("userId")?.S ?? string.Empty,
            Email = item.GetValueOrDefault("email")?.S ?? string.Empty,
            PasswordHash = item.GetValueOrDefault("passwordHash")?.S ?? string.Empty,
            Role = item.GetValueOrDefault("role")?.S ?? "Viewer",
            AccountStatus = item.GetValueOrDefault("accountStatus")?.S ?? "Active",
            CreatedAt = DateTime.Parse(item.GetValueOrDefault("createdAt")?.S ?? DateTime.UtcNow.ToString("O")),
            UpdatedAt = DateTime.Parse(item.GetValueOrDefault("updatedAt")?.S ?? DateTime.UtcNow.ToString("O")),
            LastLoginAt = item.ContainsKey("lastLoginAt") && item["lastLoginAt"].S != null
                ? DateTime.Parse(item["lastLoginAt"].S)
                : null,
            FailedLoginAttempts = int.TryParse(item.GetValueOrDefault("failedLoginAttempts")?.N, out var attempts)
                ? attempts
                : 0,
            LockedUntil = item.ContainsKey("lockedUntil") && item["lockedUntil"].S != null
                ? DateTime.Parse(item["lockedUntil"].S)
                : null
        };
    }
}
