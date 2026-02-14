using Amazon.DynamoDBv2;
using Amazon.DynamoDBv2.Model;
using AuthService.Core.Models;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;

namespace AuthService.Infrastructure.Seed;

public class SeedData
{
    private readonly IAmazonDynamoDB _dynamoDbClient;
    private readonly IConfiguration _configuration;
    private readonly ILogger<SeedData> _logger;

    public SeedData(
        IAmazonDynamoDB dynamoDbClient,
        IConfiguration configuration,
        ILogger<SeedData> logger)
    {
        _dynamoDbClient = dynamoDbClient;
        _configuration = configuration;
        _logger = logger;
    }

    public async Task SeedTestUsersAsync()
    {
        var tableName = _configuration["DynamoDB:UsersTableName"] ?? "users";

        // Admin user
        var adminUserId = Guid.NewGuid().ToString();
        var adminPasswordHash = BCrypt.Net.BCrypt.HashPassword("Admin123!", 12);

        var adminUser = new Dictionary<string, AttributeValue>
        {
            ["PK"] = new AttributeValue { S = adminUserId },
            ["SK"] = new AttributeValue { S = "METADATA" },
            ["userId"] = new AttributeValue { S = adminUserId },
            ["email"] = new AttributeValue { S = "admin@streamly.com" },
            ["passwordHash"] = new AttributeValue { S = adminPasswordHash },
            ["role"] = new AttributeValue { S = "Admin" },
            ["accountStatus"] = new AttributeValue { S = "Active" },
            ["createdAt"] = new AttributeValue { S = DateTime.UtcNow.ToString("O") },
            ["updatedAt"] = new AttributeValue { S = DateTime.UtcNow.ToString("O") },
            ["failedLoginAttempts"] = new AttributeValue { N = "0" }
        };

        var adminRequest = new PutItemRequest
        {
            TableName = tableName,
            Item = adminUser,
            ConditionExpression = "attribute_not_exists(PK)"
        };

        try
        {
            await _dynamoDbClient.PutItemAsync(adminRequest);
            _logger.LogInformation("Seeded admin user: admin@streamly.com / Admin123!");
        }
        catch (ResourceNotFoundException ex)
        {
            _logger.LogError(ex, "Table {TableName} not found. Make sure table is created and active before seeding.", tableName);
            throw; // Re-throw to allow retry logic in Program.cs
        }
        catch (ConditionalCheckFailedException)
        {
            _logger.LogInformation("Admin user already exists");
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error seeding admin user");
            throw; // Re-throw to allow retry logic
        }

        // Viewer user
        var viewerUserId = Guid.NewGuid().ToString();
        var viewerPasswordHash = BCrypt.Net.BCrypt.HashPassword("Viewer123!", 12);

        var viewerUser = new Dictionary<string, AttributeValue>
        {
            ["PK"] = new AttributeValue { S = viewerUserId },
            ["SK"] = new AttributeValue { S = "METADATA" },
            ["userId"] = new AttributeValue { S = viewerUserId },
            ["email"] = new AttributeValue { S = "viewer@streamly.com" },
            ["passwordHash"] = new AttributeValue { S = viewerPasswordHash },
            ["role"] = new AttributeValue { S = "Viewer" },
            ["accountStatus"] = new AttributeValue { S = "Active" },
            ["createdAt"] = new AttributeValue { S = DateTime.UtcNow.ToString("O") },
            ["updatedAt"] = new AttributeValue { S = DateTime.UtcNow.ToString("O") },
            ["failedLoginAttempts"] = new AttributeValue { N = "0" }
        };

        var viewerRequest = new PutItemRequest
        {
            TableName = tableName,
            Item = viewerUser,
            ConditionExpression = "attribute_not_exists(PK)"
        };

        try
        {
            await _dynamoDbClient.PutItemAsync(viewerRequest);
            _logger.LogInformation("Seeded viewer user: viewer@streamly.com / Viewer123!");
        }
        catch (ResourceNotFoundException ex)
        {
            _logger.LogError(ex, "Table {TableName} not found. Make sure table is created and active before seeding.", tableName);
            throw; // Re-throw to allow retry logic in Program.cs
        }
        catch (ConditionalCheckFailedException)
        {
            _logger.LogInformation("Viewer user already exists");
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error seeding viewer user");
            throw; // Re-throw to allow retry logic
        }
    }
}
