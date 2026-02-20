# CloudFormation – Auth Service

Infra được chia thành **2 stack**: VPC (mạng) và ECS (ứng dụng).

## Cấu trúc

| File | Stack | Mô tả |
|------|--------|--------|
| **vpc.yaml** | `auth-service-vpc` | VPC, 2 public + 2 private subnets, IGW, NAT, route tables, VPC endpoints (S3, DynamoDB, ECR API/DKR, Logs, STS). Export: VpcId, PublicSubnetIds, PrivateSubnetIds. |
| **ecs.yaml** | `auth-service-ecs` | ECS cluster, Fargate task, ALB, target group, listener, IAM roles, log group. Import từ VPC stack qua parameter `VPCStackName`. |

## Thứ tự deploy

1. **VPC trước:** `aws cloudformation deploy --template-file vpc.yaml --stack-name auth-service-vpc ...`
2. **ECS sau:** `aws cloudformation deploy --template-file ecs.yaml --stack-name auth-service-ecs --parameter-overrides VPCStackName=auth-service-vpc ...`

CD workflow (`.github/workflows/cd.yml`) tự deploy đúng thứ tự trên.

## Deploy bằng CLI

```bash
# 1. VPC
aws cloudformation deploy \
  --template-file infra/cloudformation/vpc.yaml \
  --stack-name auth-service-vpc \
  --parameter-overrides AppName=auth-service

# 2. ECS (sau khi đã có ECR image)
aws cloudformation deploy \
  --template-file infra/cloudformation/ecs.yaml \
  --stack-name auth-service-ecs \
  --parameter-overrides \
    VPCStackName=auth-service-vpc \
    Environment=dev \
    ECRRepositoryName=auth-service \
    ContainerPort=8080 \
  --capabilities CAPABILITY_NAMED_IAM
```

## Parameters

**vpc.yaml:** `AppName`, `VpcCidr`

**ecs.yaml:** `VPCStackName`, `Environment`, `AppName`, `ECRRepositoryName`, `ContainerPort`, `DesiredCount`, `JwtSecretKey`, `JwtIssuer`, `JwtAudience`, `DynamoDBUsersTableName`, `DynamoDBSessionsTableName`, `DynamoDBAuthAttemptsTableName`, `CorsAllowedOrigins`

## Outputs

- **VPC stack:** VpcId, PublicSubnetIds, PrivateSubnetIds (Export để ECS stack import).
- **ECS stack:** AppUrl, ALBDnsName, ECSClusterName, ECSServiceName.
