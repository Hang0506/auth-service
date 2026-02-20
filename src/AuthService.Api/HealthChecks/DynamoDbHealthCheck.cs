using Amazon.DynamoDBv2;
using AuthService.Infrastructure.DynamoDb;
using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace AuthService.Api.HealthChecks;

public class DynamoDbHealthCheck : IHealthCheck
{
    private readonly IAmazonDynamoDB _dynamoDb;
    private readonly DynamoDbContext _context;

    public DynamoDbHealthCheck(IAmazonDynamoDB dynamoDb, DynamoDbContext context)
    {
        _dynamoDb = dynamoDb;
        _context = context;
    }

    public async Task<HealthCheckResult> CheckHealthAsync(HealthCheckContext context, CancellationToken cancellationToken = default)
    {
        try
        {
            var tableName = _context.UsersTableName;
            await _dynamoDb.DescribeTableAsync(tableName, cancellationToken);
            return HealthCheckResult.Healthy("DynamoDB connection OK");
        }
        catch (Exception ex)
        {
            return HealthCheckResult.Unhealthy("DynamoDB check failed", ex);
        }
    }
}
