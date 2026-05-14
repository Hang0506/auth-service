# Auth Service 

Authentication and authorization microservice for the Streamly platform.

## Overview

This service handles user authentication , session management, and role-based access control (RBAC) for both Viewer and Admin users.

## Features

- **User Authentication**: Email/password login with JWT tokens
- **Session Management**: Refresh token rotation and session persistence
- **Role-Based Access Control**: Viewer and Admin roles with endpoint protection
- **Security**: Rate limiting, account lockout, authentication attempt logging
- **Token Management**: Access tokens (15 min) and refresh tokens (7 days)

## Tech Stack

- **.NET 8** (ASP.NET Core Web API)
- **Amazon DynamoDB** (single-table design with GSIs)
- **JWT** (System.IdentityModel.Tokens.Jwt)
- **BCrypt** (password hashing)
- **Serilog** (structured logging)

## Prerequisites

- .NET 8 SDK
- Docker & Docker Compose (for local DynamoDB)
- AWS CLI (optional, for production)

## Local Development Setup

### 1. Environment Variables

Copy `.env.example` to `.env` and configure:

```bash
JWT_SECRET_KEY=your-secret-key-min-32-characters-long
JWT_ISSUER=streamly-auth-service
JWT_AUDIENCE=streamly-platform
DYNAMODB_SERVICE_URL=http://localhost:8000
DYNAMODB_REGION=us-east-1
```

### 2. Start DynamoDB Local

```bash
docker-compose up -d dynamodb-local
```

Or use the root-level docker-compose:

```bash
cd ../..
docker-compose up -d dynamodb-local
```

### 3. Run the Service

```bash
dotnet run --project src/AuthService.Api/AuthService.Api.csproj
```

The service will:
- Automatically create DynamoDB tables (in Development mode)
- Seed test users (admin@streamly.com / Viewer123!, viewer@streamly.com / Viewer123!)
- Start on `http://localhost:5000`

### 4. API Documentation

Swagger UI is available at: `http://localhost:5000/swagger`

## API Endpoints

### Authentication

- `POST /api/v1/auth/login` - Login with email/password
- `POST /api/v1/auth/refresh` - Refresh access token
- `POST /api/v1/auth/logout` - Logout and invalidate session
- `GET /api/v1/auth/profile` - Get current user profile (requires authentication)
- `GET /api/v1/auth/validate` - Validate JWT token (requires authentication)

### Health Check

- `GET /health` - Service health check

## Test Users

| Email | Password | Role |
|-------|----------|------|
| admin@streamly.com | Admin123! | Admin |
| viewer@streamly.com | Viewer123! | Viewer |

## Project Structure

```
AuthService/
├── src/
│   ├── AuthService.Api/          # Web API layer (controllers, middleware)
│   ├── AuthService.Core/         # Domain models, services, repositories (interfaces)
│   └── AuthService.Infrastructure/# Infrastructure (DynamoDB repositories, migrations)
├── tests/                         # Unit, integration, E2E tests
├── Dockerfile                     # Container image
├── docker-compose.yml            # Local development setup
└── README.md                     # This file
```

## Configuration

### JWT Settings

- `AccessTokenExpirationMinutes`: 15 (default)
- `RefreshTokenExpirationDays`: 7 (default)

### Rate Limiting

- `MaxAttempts`: 5 failed attempts per window
- `WindowMinutes`: 15 minutes
- `LockDurationMinutes`: 15 minutes

### DynamoDB Tables

- `users` - User accounts
- `sessions` - Active sessions with refresh tokens
- `auth-attempts` - Authentication attempt logs

## Testing

```bash
# Run all tests
dotnet test

# Run specific test project
dotnet test tests/AuthService.Core.Tests

# Run with coverage
dotnet test /p:CollectCoverage=true /p:CoverletOutputFormat=opencover
```

## Docker

### Build Image

```bash
docker build -t auth-service:latest .
```

### Run Container

```bash
docker run -p 5000:8080 \
  -e JWT_SECRET_KEY=your-secret-key \
  -e DYNAMODB_SERVICE_URL=http://host.docker.internal:8000 \
  auth-service:latest
```

## Production Deployment

1. Set environment variables via AWS Secrets Manager or Parameter Store
2. Configure DynamoDB tables in AWS
3. Deploy to ECS Fargate (see infrastructure documentation)
4. Configure API Gateway for public access

## Security Notes

- **JWT Secret Key**: Must be at least 32 characters, stored in Secrets Manager
- **Refresh Tokens**: Should be hashed before storing (TODO for production)
- **Rate Limiting**: IP-based rate limiting on login endpoint
- **Account Lockout**: Automatic lockout after 5 failed attempts

## Troubleshooting

### DynamoDB Connection Issues

- Ensure DynamoDB Local is running: `docker ps | grep dynamodb`
- Check `DYNAMODB_SERVICE_URL` environment variable
- Verify network connectivity

### JWT Token Issues

- Ensure `JWT_SECRET_KEY` is set and at least 32 characters
- Check token expiration times
- Verify issuer and audience match configuration

## License

Proprietary - Streamly Platform
