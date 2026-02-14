using Amazon.DynamoDBv2;
using Amazon.DynamoDBv2.Model;
using AuthService.Core.Models;
using AuthService.Core.Repositories;
using AuthService.Infrastructure.DynamoDb;
using Microsoft.Extensions.Logging;

namespace AuthService.Infrastructure.DynamoDb;

public class DynamoDbAuthAttemptRepository : IAuthAttemptRepository
{
    private readonly IAmazonDynamoDB _dynamoDbClient;
    private readonly DynamoDbContext _context;
    private readonly ILogger<DynamoDbAuthAttemptRepository> _logger;

    public DynamoDbAuthAttemptRepository(
        IAmazonDynamoDB dynamoDbClient,
        DynamoDbContext context,
        ILogger<DynamoDbAuthAttemptRepository> logger)
    {
        _dynamoDbClient = dynamoDbClient;
        _context = context;
        _logger = logger;
    }

    public async Task LogAttemptAsync(AuthenticationAttempt attempt, CancellationToken cancellationToken = default)
    {
        try
        {
            var timestamp = attempt.Timestamp.ToString("O");
            var item = new Dictionary<string, AttributeValue>
            {
                ["PK"] = new AttributeValue { S = attempt.AttemptId },
                ["SK"] = new AttributeValue { S = timestamp },
                ["attemptId"] = new AttributeValue { S = attempt.AttemptId },
                ["email"] = new AttributeValue { S = attempt.Email },
                ["timestamp"] = new AttributeValue { S = timestamp },
                ["success"] = new AttributeValue { BOOL = attempt.Success },
                ["ipAddress"] = new AttributeValue { S = attempt.IpAddress },
                ["userAgent"] = new AttributeValue { S = attempt.UserAgent }
            };

            if (!string.IsNullOrEmpty(attempt.UserId))
            {
                item["userId"] = new AttributeValue { S = attempt.UserId };
            }

            if (!string.IsNullOrEmpty(attempt.FailureReason))
            {
                item["failureReason"] = new AttributeValue { S = attempt.FailureReason };
            }

            if (!string.IsNullOrEmpty(attempt.Role))
            {
                item["role"] = new AttributeValue { S = attempt.Role };
            }

            var request = new PutItemRequest
            {
                TableName = _context.AuthAttemptsTableName,
                Item = item
            };

            await _dynamoDbClient.PutItemAsync(request, cancellationToken);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error logging authentication attempt: {AttemptId}", attempt.AttemptId);
            throw;
        }
    }

    public async Task<int> GetFailedAttemptsCountAsync(string ipAddress, DateTime since, CancellationToken cancellationToken = default)
    {
        try
        {
            var request = new QueryRequest
            {
                TableName = _context.AuthAttemptsTableName,
                IndexName = "ip-timestamp-index",
                KeyConditionExpression = "ipAddress = :ipAddress AND #timestamp >= :since",
                ExpressionAttributeNames = new Dictionary<string, string>
                {
                    ["#timestamp"] = "SK"
                },
                ExpressionAttributeValues = new Dictionary<string, AttributeValue>
                {
                    [":ipAddress"] = new AttributeValue { S = ipAddress },
                    [":since"] = new AttributeValue { S = since.ToString("O") },
                    [":false"] = new AttributeValue { BOOL = false }
                },
                FilterExpression = "success = :false"
            };

            var response = await _dynamoDbClient.QueryAsync(request, cancellationToken);
            return response.Count;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting failed attempts count for IP: {IpAddress}", ipAddress);
            throw;
        }
    }

    public async Task<int> GetFailedAttemptsCountByEmailAsync(string email, DateTime since, CancellationToken cancellationToken = default)
    {
        try
        {
            var request = new QueryRequest
            {
                TableName = _context.AuthAttemptsTableName,
                IndexName = "email-timestamp-index",
                KeyConditionExpression = "email = :email AND #timestamp >= :since",
                ExpressionAttributeNames = new Dictionary<string, string>
                {
                    ["#timestamp"] = "SK"
                },
                ExpressionAttributeValues = new Dictionary<string, AttributeValue>
                {
                    [":email"] = new AttributeValue { S = email },
                    [":since"] = new AttributeValue { S = since.ToString("O") },
                    [":false"] = new AttributeValue { BOOL = false }
                },
                FilterExpression = "success = :false"
            };

            var response = await _dynamoDbClient.QueryAsync(request, cancellationToken);
            return response.Count;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting failed attempts count for email: {Email}", email);
            throw;
        }
    }
}
