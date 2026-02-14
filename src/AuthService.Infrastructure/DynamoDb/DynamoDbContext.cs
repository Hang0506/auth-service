using Amazon.DynamoDBv2;
using Amazon.DynamoDBv2.Model;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;

namespace AuthService.Infrastructure.DynamoDb;

public class DynamoDbContext
{
    private readonly IAmazonDynamoDB _dynamoDbClient;
    private readonly IConfiguration _configuration;
    private readonly ILogger<DynamoDbContext> _logger;

    public DynamoDbContext(
        IAmazonDynamoDB dynamoDbClient,
        IConfiguration configuration,
        ILogger<DynamoDbContext> logger)
    {
        _dynamoDbClient = dynamoDbClient;
        _configuration = configuration;
        _logger = logger;
    }

    public string UsersTableName => _configuration["DynamoDB:UsersTableName"] ?? "users";
    public string SessionsTableName => _configuration["DynamoDB:SessionsTableName"] ?? "sessions";
    public string AuthAttemptsTableName => _configuration["DynamoDB:AuthAttemptsTableName"] ?? "auth-attempts";

    public async Task<bool> TableExistsAsync(string tableName)
    {
        try
        {
            await _dynamoDbClient.DescribeTableAsync(tableName);
            return true;
        }
        catch (ResourceNotFoundException)
        {
            return false;
        }
    }
}
