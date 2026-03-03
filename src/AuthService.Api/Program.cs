using Amazon;
using Amazon.DynamoDBv2;
using Amazon.DynamoDBv2.Model;
using Amazon.Runtime;
using AuthService.Api.Middleware;
using AuthService.Infrastructure.DynamoDb;
using AuthService.Infrastructure.Migrations;
using AuthService.Infrastructure.Seed;
using Serilog;

var builder = WebApplication.CreateBuilder(args);

// Map environment variables to configuration
// JWT_SECRET_KEY -> Jwt:SecretKey
var jwtSecretKey = Environment.GetEnvironmentVariable("JWT_SECRET_KEY");
if (!string.IsNullOrEmpty(jwtSecretKey))
{
    builder.Configuration["Jwt:SecretKey"] = jwtSecretKey;
}

var jwtIssuer = Environment.GetEnvironmentVariable("JWT_ISSUER");
if (!string.IsNullOrEmpty(jwtIssuer))
{
    builder.Configuration["Jwt:Issuer"] = jwtIssuer;
}

var jwtAudience = Environment.GetEnvironmentVariable("JWT_AUDIENCE");
if (!string.IsNullOrEmpty(jwtAudience))
{
    builder.Configuration["Jwt:Audience"] = jwtAudience;
}

// Configure Serilog
Log.Logger = new LoggerConfiguration()
    .ReadFrom.Configuration(builder.Configuration)
    .Enrich.FromLogContext()
    .WriteTo.Console()
    .WriteTo.File("logs/auth-service-.txt", rollingInterval: RollingInterval.Day)
    .CreateLogger();

builder.Host.UseSerilog();

// Configure DynamoDB
// Check if running in local development (has DYNAMODB_SERVICE_URL) or production (AWS DynamoDB)
var serviceUrl = Environment.GetEnvironmentVariable("DYNAMODB_SERVICE_URL");
var isLocalDevelopment = !string.IsNullOrEmpty(serviceUrl);
var dynamoDbConfig = builder.Configuration.GetSection("DynamoDB");

builder.Services.AddSingleton<IAmazonDynamoDB>(sp =>
{
    if (isLocalDevelopment)
    {
        // Local development with DynamoDB Local
        // Use environment variables for credentials (set in docker-compose.yml)
        // Or fallback to dummy credentials if not set
        var accessKey = Environment.GetEnvironmentVariable("AWS_ACCESS_KEY_ID") ?? "localkey123";
        var secretKey = Environment.GetEnvironmentVariable("AWS_SECRET_ACCESS_KEY") ?? "localsecret123";
        var credentials = new BasicAWSCredentials(accessKey, secretKey);
        var region = Environment.GetEnvironmentVariable("DYNAMODB_REGION") 
            ?? dynamoDbConfig["Region"] 
            ?? "us-east-1";
        var config = new AmazonDynamoDBConfig
        {
            ServiceURL = serviceUrl,
            RegionEndpoint = RegionEndpoint.GetBySystemName(region),
            // Disable retry for local development
            MaxErrorRetry = 0,
            // Force HTTP (not HTTPS) for local development
            UseHttp = serviceUrl.StartsWith("http://", StringComparison.OrdinalIgnoreCase)
        };
        Log.Information("DynamoDB configured for LOCAL development: {ServiceURL}, AccessKey={AccessKey}, UseHttp={UseHttp}", 
            serviceUrl, accessKey, config.UseHttp);
        return new AmazonDynamoDBClient(credentials, config);
    }
    else
    {
        // Production - use AWS DynamoDB with provided credentials
        // Credentials are read from environment variables (AWS_ACCESS_KEY_ID, AWS_SECRET_ACCESS_KEY)
        var accessKey = Environment.GetEnvironmentVariable("AWS_ACCESS_KEY_ID");
        var secretKey = Environment.GetEnvironmentVariable("AWS_SECRET_ACCESS_KEY");
        var region = Environment.GetEnvironmentVariable("AWS_REGION")
            ?? Environment.GetEnvironmentVariable("DYNAMODB_REGION")
            ?? dynamoDbConfig["Region"]
            ?? "us-east-1";
        
        IAmazonDynamoDB client;
        
        if (!string.IsNullOrEmpty(accessKey) && !string.IsNullOrEmpty(secretKey))
        {
            // Use explicit credentials from environment variables
            var credentials = new BasicAWSCredentials(accessKey, secretKey);
            var config = new AmazonDynamoDBConfig
            {
                RegionEndpoint = RegionEndpoint.GetBySystemName(region)
            };
            Log.Information("DynamoDB configured for PRODUCTION (AWS) with explicit credentials: Region={Region}, AccessKey={AccessKey}", 
                region, accessKey);
            client = new AmazonDynamoDBClient(credentials, config);
        }
        else
        {
            // Fallback to default credential chain (IAM role, credentials file, etc.)
            var config = new AmazonDynamoDBConfig
            {
                RegionEndpoint = RegionEndpoint.GetBySystemName(region)
            };
            Log.Information("DynamoDB configured for PRODUCTION (AWS) with default credential chain: Region={Region}", region);
            client = new AmazonDynamoDBClient(config);
        }
        
        return client;
    }
});

builder.Services.AddSingleton<DynamoDbContext>();
builder.Services.AddSingleton<CreateTables>();
builder.Services.AddSingleton<SeedData>();

// Register Core services
builder.Services.AddScoped<AuthService.Core.Services.IPasswordHasher, AuthService.Core.Services.PasswordHasher>();
builder.Services.AddScoped<AuthService.Core.Services.ITokenService, AuthService.Core.Services.TokenService>();
builder.Services.AddScoped<AuthService.Core.Services.IAuthService, AuthService.Core.Services.AuthService>();

// Register Infrastructure repositories
builder.Services.AddScoped<AuthService.Core.Repositories.IUserRepository, AuthService.Infrastructure.DynamoDb.DynamoDbUserRepository>();
builder.Services.AddScoped<AuthService.Core.Repositories.ISessionRepository, AuthService.Infrastructure.DynamoDb.DynamoDbSessionRepository>();
builder.Services.AddScoped<AuthService.Core.Repositories.IAuthAttemptRepository, AuthService.Infrastructure.DynamoDb.DynamoDbAuthAttemptRepository>();

// Add services to the container
builder.Services.AddControllers();
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(c =>
{
    c.SwaggerDoc("v1", new Microsoft.OpenApi.Models.OpenApiInfo
    {
        Title = "Streamly Auth Service API",
        Version = "v1",
        Description = "Authentication and authorization service for Streamly platform",
        Contact = new Microsoft.OpenApi.Models.OpenApiContact
        {
            Name = "Streamly Team"
        }
    });

    // Add JWT Bearer authentication to Swagger
    c.AddSecurityDefinition("Bearer", new Microsoft.OpenApi.Models.OpenApiSecurityScheme
    {
        Description = "JWT Authorization header using the Bearer scheme. Example: \"Authorization: Bearer {token}\"",
        Name = "Authorization",
        In = Microsoft.OpenApi.Models.ParameterLocation.Header,
        Type = Microsoft.OpenApi.Models.SecuritySchemeType.ApiKey,
        Scheme = "Bearer"
    });

    c.AddSecurityRequirement(new Microsoft.OpenApi.Models.OpenApiSecurityRequirement
    {
        {
            new Microsoft.OpenApi.Models.OpenApiSecurityScheme
            {
                Reference = new Microsoft.OpenApi.Models.OpenApiReference
                {
                    Type = Microsoft.OpenApi.Models.ReferenceType.SecurityScheme,
                    Id = "Bearer"
                }
            },
            Array.Empty<string>()
        }
    });
});

// Health checks (DynamoDB + default)
builder.Services.AddHealthChecks()
    .AddCheck<AuthService.Api.HealthChecks.DynamoDbHealthCheck>("dynamodb");

// CORS: không được dùng origin "*" khi bật credentials (chuẩn CORS)
var allowedOrigins = builder.Configuration["Cors:AllowedOrigins"]?.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries) ?? new[] { "http://localhost:5173" };
var hasWildcard = allowedOrigins.Any(o => string.Equals(o, "*", StringComparison.Ordinal));
builder.Services.AddCors(options =>
{
    options.AddDefaultPolicy(policy =>
    {
        policy.AllowAnyHeader().AllowAnyMethod();
        if (hasWildcard)
        {
            policy.AllowAnyOrigin();
        }
        else
        {
            policy.WithOrigins(allowedOrigins).AllowCredentials();
        }
    });
});

var app = builder.Build();

// Configure the HTTP request pipeline — Swagger bật khi deploy (tắt bằng Swagger:Enabled = false nếu cần)
var swaggerEnabled = builder.Configuration.GetValue<bool>("Swagger:Enabled", true);
if (swaggerEnabled)
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

app.UseSerilogRequestLogging();
app.UseMiddleware<ErrorHandlingMiddleware>();
app.UseHttpsRedirection();
app.UseCors();
// Temporarily disable rate limiting until DynamoDB Local connection is fixed
// app.UseMiddleware<RateLimitingMiddleware>();
app.UseMiddleware<JwtAuthenticationMiddleware>();
app.UseAuthorization();
app.MapControllers();
app.MapHealthChecks("/health", new Microsoft.AspNetCore.Diagnostics.HealthChecks.HealthCheckOptions
{
    ResponseWriter = async (context, report) =>
    {
        // Luôn trả 200 để ALB/ECS coi target là healthy; chi tiết status nằm trong body (monitoring vẫn đọc được)
        context.Response.StatusCode = 200;
        context.Response.ContentType = "application/json";
        var status = report.Status == Microsoft.Extensions.Diagnostics.HealthChecks.HealthStatus.Healthy ? "healthy" : "unhealthy";
        var checks = report.Entries.ToDictionary(e => e.Key, e => new { status = e.Value.Status.ToString(), description = e.Value.Description });
        await context.Response.WriteAsJsonAsync(new { status, timestamp = DateTime.UtcNow, checks }, cancellationToken: context.RequestAborted);
    }
});

// Initialize DynamoDB tables and optional seed (init accounts)
var createTablesOnStartup = builder.Configuration.GetValue<bool>("DynamoDB:CreateTablesOnStartup", true);
var seedDataOnStartup = builder.Configuration.GetValue<bool>("DynamoDB:SeedDataOnStartup", true);
var shouldCreateTables = app.Environment.IsDevelopment() || createTablesOnStartup;
if (shouldCreateTables)
{
    using var scope = app.Services.CreateScope();
    var createTables = scope.ServiceProvider.GetRequiredService<CreateTables>();

    try
    {
        await createTables.CreateAllTablesAsync();
        Log.Information("DynamoDB tables created/verified");

        // Wait for tables and GSIs to be active (especially important for AWS DynamoDB)
        var dynamoDbContext = scope.ServiceProvider.GetRequiredService<DynamoDbContext>();
        var usersTableName = dynamoDbContext.UsersTableName;
        var maxWaitTime = TimeSpan.FromMinutes(2);
        var checkInterval = TimeSpan.FromSeconds(5);
        var startTime = DateTime.UtcNow;
        var tableReady = false;

        while (!tableReady && DateTime.UtcNow - startTime < maxWaitTime)
        {
            try
            {
                var dynamoDbClient = scope.ServiceProvider.GetRequiredService<IAmazonDynamoDB>();
                var describeRequest = new DescribeTableRequest
                {
                    TableName = usersTableName
                };
                var describeResponse = await dynamoDbClient.DescribeTableAsync(describeRequest);
                
                var tableStatus = describeResponse.Table.TableStatus;
                var gsiStatuses = describeResponse.Table.GlobalSecondaryIndexes?
                    .Select(gsi => gsi.IndexStatus)
                    .ToList() ?? new List<IndexStatus>();
 
                if (tableStatus == TableStatus.ACTIVE && 
                    (gsiStatuses.Count == 0 || gsiStatuses.All(s => s == IndexStatus.ACTIVE)))
                {
                    tableReady = true;
                    Log.Information("Table {TableName} and GSIs are ACTIVE", usersTableName);
                    break;
                }

                Log.Information("Waiting for table {TableName} to be ready. Status: {Status}, GSI Statuses: {GSIStatuses}", 
                    usersTableName, tableStatus, string.Join(", ", gsiStatuses.Select(s => s.ToString())));
                await Task.Delay(checkInterval);
            }
            catch (ResourceNotFoundException)
            {
                Log.Warning("Table {TableName} not found yet, will retry", usersTableName);
                await Task.Delay(checkInterval);
            }
            catch (Exception ex)
            {
                Log.Warning(ex, "Error checking table status, will retry");
                await Task.Delay(checkInterval);
            }
        }

        if (!tableReady)
        {
            Log.Warning("Table {TableName} did not become ready within timeout, proceeding anyway", usersTableName);
        }

        // Seed init accounts (admin/viewer) when table is ready - Development or SeedDataOnStartup=true
        var seedData = scope.ServiceProvider.GetRequiredService<SeedData>();
        var shouldSeed = (app.Environment.IsDevelopment() || seedDataOnStartup) && tableReady;
        if (shouldSeed)
        {
            // Retry seed data with exponential backoff
            var maxRetries = 5;
            var seedSuccess = false;
            
            for (int attempt = 1; attempt <= maxRetries; attempt++)
            {
                try
                {
                    await seedData.SeedTestUsersAsync();
                    Log.Information("Test users seeded successfully");
                    seedSuccess = true;
                    break;
                }
                catch (ResourceNotFoundException ex)
                {
                    if (attempt < maxRetries)
                    {
                        var waitTime = TimeSpan.FromSeconds(Math.Pow(2, attempt));
                        Log.Warning(ex, "Table not ready yet for seeding, retrying in {WaitTime} seconds (attempt {Attempt}/{MaxRetries})", 
                            waitTime.TotalSeconds, attempt, maxRetries);
                        await Task.Delay(waitTime);
                    }
                    else
                    {
                        Log.Warning(ex, "Failed to seed test users after {MaxRetries} attempts. Table may need more time to become fully active.", maxRetries);
                    }
                }
                catch (Exception ex)
                {
                    Log.Warning(ex, "Error seeding test users (attempt {Attempt}/{MaxRetries}): {Message}", attempt, maxRetries, ex.Message);
                    if (attempt == maxRetries)
                    {
                        Log.Warning("Giving up seeding after {MaxRetries} attempts", maxRetries);
                    }
                    else
                    {
                        await Task.Delay(TimeSpan.FromSeconds(Math.Pow(2, attempt)));
                    }
                }
            }
            
            if (!seedSuccess)
            {
                Log.Warning("Seed data was not successful. You may need to manually seed test users or wait for tables to be fully active.");
            }
        }
        else if (!tableReady)
        {
            Log.Warning("Skipping seed data because table {TableName} did not become ready within timeout", usersTableName);
        }
        else if (!seedDataOnStartup && !app.Environment.IsDevelopment())
        {
            Log.Information("Seed data skipped (DynamoDB:SeedDataOnStartup=false and not Development)");
        }
    }
    catch (Exception ex)
    {
        Log.Warning(ex, "Failed to initialize DynamoDB tables or seed data. This is OK if tables already exist.");
    }
}

app.Run();
