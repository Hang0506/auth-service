using Amazon.DynamoDBv2;
using Amazon.DynamoDBv2.Model;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;

namespace AuthService.Infrastructure.Migrations;

public class CreateTables
{
    private readonly IAmazonDynamoDB _dynamoDbClient;
    private readonly IConfiguration _configuration;
    private readonly ILogger<CreateTables> _logger;

    public CreateTables(
        IAmazonDynamoDB dynamoDbClient,
        IConfiguration configuration,
        ILogger<CreateTables> logger)
    {
        _dynamoDbClient = dynamoDbClient;
        _configuration = configuration;
        _logger = logger;
    }

    public async Task CreateUsersTableAsync()
    {
        var tableName = _configuration["DynamoDB:UsersTableName"] ?? "users";

        var request = new CreateTableRequest
        {
            TableName = tableName,
            AttributeDefinitions = new List<AttributeDefinition>
            {
                new("PK", ScalarAttributeType.S),
                new("SK", ScalarAttributeType.S),
                new("email", ScalarAttributeType.S)
            },
            KeySchema = new List<KeySchemaElement>
            {
                new("PK", KeyType.HASH),
                new("SK", KeyType.RANGE)
            },
            GlobalSecondaryIndexes = new List<GlobalSecondaryIndex>
            {
                new()
                {
                    IndexName = "email-index",
                    KeySchema = new List<KeySchemaElement>
                    {
                        new("email", KeyType.HASH),
                        new("PK", KeyType.RANGE)
                    },
                    Projection = new Projection { ProjectionType = ProjectionType.ALL }
                    // Note: ProvisionedThroughput is not allowed when BillingMode is PAY_PER_REQUEST
                }
            },
            BillingMode = BillingMode.PAY_PER_REQUEST
        };

        try
        {
            await _dynamoDbClient.CreateTableAsync(request);
            _logger.LogInformation("Created table: {TableName}", tableName);
        }
        catch (ResourceInUseException)
        {
            _logger.LogInformation("Table {TableName} already exists", tableName);
        }
    }

    public async Task CreateSessionsTableAsync()
    {
        var tableName = _configuration["DynamoDB:SessionsTableName"] ?? "sessions";

        var request = new CreateTableRequest
        {
            TableName = tableName,
            AttributeDefinitions = new List<AttributeDefinition>
            {
                new("PK", ScalarAttributeType.S),
                new("SK", ScalarAttributeType.S)
            },
            KeySchema = new List<KeySchemaElement>
            {
                new("PK", KeyType.HASH),
                new("SK", KeyType.RANGE)
            },
            BillingMode = BillingMode.PAY_PER_REQUEST
        };

        try
        {
            await _dynamoDbClient.CreateTableAsync(request);
            _logger.LogInformation("Created table: {TableName}", tableName);
        }
        catch (ResourceInUseException)
        {
            _logger.LogInformation("Table {TableName} already exists", tableName);
        }
    }

    public async Task CreateAuthAttemptsTableAsync()
    {
        var tableName = _configuration["DynamoDB:AuthAttemptsTableName"] ?? "auth-attempts";

        var request = new CreateTableRequest
        {
            TableName = tableName,
            AttributeDefinitions = new List<AttributeDefinition>
            {
                new("PK", ScalarAttributeType.S),
                new("SK", ScalarAttributeType.S),
                new("email", ScalarAttributeType.S),
                new("ipAddress", ScalarAttributeType.S)
            },
            KeySchema = new List<KeySchemaElement>
            {
                new("PK", KeyType.HASH),
                new("SK", KeyType.RANGE)
            },
            GlobalSecondaryIndexes = new List<GlobalSecondaryIndex>
            {
                new()
                {
                    IndexName = "email-timestamp-index",
                    KeySchema = new List<KeySchemaElement>
                    {
                        new("email", KeyType.HASH),
                        new("SK", KeyType.RANGE)
                    },
                    Projection = new Projection { ProjectionType = ProjectionType.ALL }
                    // Note: ProvisionedThroughput is not allowed when BillingMode is PAY_PER_REQUEST
                },
                new()
                {
                    IndexName = "ip-timestamp-index",
                    KeySchema = new List<KeySchemaElement>
                    {
                        new("ipAddress", KeyType.HASH),
                        new("SK", KeyType.RANGE)
                    },
                    Projection = new Projection { ProjectionType = ProjectionType.ALL }
                    // Note: ProvisionedThroughput is not allowed when BillingMode is PAY_PER_REQUEST
                }
            },
            BillingMode = BillingMode.PAY_PER_REQUEST
        };

        try
        {
            await _dynamoDbClient.CreateTableAsync(request);
            _logger.LogInformation("Created table: {TableName}", tableName);
        }
        catch (ResourceInUseException)
        {
            _logger.LogInformation("Table {TableName} already exists", tableName);
        }
    }

    public async Task CreateAllTablesAsync()
    {
        await CreateUsersTableAsync();
        await CreateSessionsTableAsync();
        await CreateAuthAttemptsTableAsync();
    }
}
