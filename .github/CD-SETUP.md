# Cấu hình CD (Deploy bằng CloudFormation + ECS)

Workflow **CD** (`cd.yml`) dùng **CloudFormation** để tạo VPC, subnets, VPC endpoints, ECS Fargate và ALB, sau đó force deploy ECS service để kéo image mới từ ECR.

## Thứ tự chạy

1. **CI** (push `main`): build, test, build Docker, push image lên ECR.
2. **CD** (push `main`): CloudFormation deploy (tạo/update stack) → force ECS deployment (kéo image mới).

Lần đầu: cần có **ECR repository** và ít nhất một image (chạy CI trước hoặc tạo repo ECR + push image thủ công).

## IAM role cho CD (OIDC)

Vì deploy bằng **CloudFormation**, có hai cách:

### Cách 1: Role chỉ cần CloudFormation + PassRole (khuyến nghị)

- Tạo **một Service Role** (ví dụ `CloudFormation-Deploy-Role`) có quyền tạo resource (VPC, ECS, IAM, ELB, CloudWatch, …), ví dụ gắn `AdministratorAccess` hoặc policy custom.
- Role **GitHub Actions** (CD) chỉ cần:
  - **CloudFormation**: `CreateStack`, `UpdateStack`, `DeleteStack`, `DescribeStacks`, `DescribeStackEvents`, `GetTemplate`, …
  - **IAM**: `PassRole` (cho phép CF dùng service role trên).
- Trong repo thêm **Secret** `AWS_CF_SERVICE_ROLE_ARN` = ARN của service role đó.
- Workflow CD sẽ gọi `aws cloudformation deploy ... --role-arn $AWS_CF_SERVICE_ROLE_ARN` → CloudFormation dùng service role để tạo VPC/ECS/… → **bạn không cần gắn quyền VPC/ECS trực tiếp cho role GitHub**.

### Cách 2: Role GitHub có đủ quyền

- Không dùng service role: role GitHub có luôn quyền CloudFormation **và** VPC, ECS, IAM, ELB, CloudWatch, ECR, …
- Không cần Secret `AWS_CF_SERVICE_ROLE_ARN`.

### Trust policy cho role GitHub (giống CI, thay `YOUR_ORG/YOUR_REPO`)

```json
{
  "Version": "2012-10-17",
  "Statement": [{
    "Effect": "Allow",
    "Principal": {
      "Federated": "arn:aws:iam::555602967137:oidc-provider/token.actions.githubusercontent.com"
    },
    "Action": "sts:AssumeRoleWithWebIdentity",
    "Condition": {
      "StringEquals": { "token.actions.githubusercontent.com:aud": "sts.amazonaws.com" },
      "StringLike": { "token.actions.githubusercontent.com:sub": "repo:YOUR_ORG/YOUR_REPO:*" }
    }
  }]
}
```

## GitHub Secrets / Variables

| Loại    | Tên                    | Ghi chú |
|---------|------------------------|--------|
| Secret  | `AWS_ROLE_ARN`         | Role cho CI (ECR push). |
| Secret  | `AWS_CD_ROLE_ARN`      | Role cho CD (CloudFormation + PassRole hoặc full). Nếu không set, CD dùng `AWS_ROLE_ARN`. |
| Secret  | `AWS_CF_SERVICE_ROLE_ARN` | (Tuỳ chọn) Service role để CloudFormation assume khi tạo resource. Nếu set, CD dùng `--role-arn` khi deploy. |
| Variable| `AWS_REGION`           | Ví dụ `ap-southeast-1`. |
| Variable| `ECR_REPOSITORY`       | `auth-service`. |
| Variable| `ENVIRONMENT`          | `dev` / `staging` / `prod`. |

## Template CloudFormation

- **2 stack:** `infra/cloudformation/vpc.yaml` (stack `auth-service-vpc`) → `infra/cloudformation/ecs.yaml` (stack `auth-service-ecs`).
- ECS stack parameters: `VPCStackName`, `Environment`, `AppName`, `ECRRepositoryName`, `ContainerPort`, `DesiredCount`, `JwtSecretKey`, `JwtIssuer`, `JwtAudience`, DynamoDB table names, `CorsAllowedOrigins`.

## Chạy CD thủ công

**Actions** → **CD** → **Run workflow** → chọn branch `main` → **Run workflow**.

Sau khi chạy xong, URL app hiển thị ở bước **App URL** trong job **Deploy ECS**, hoặc lấy từ output stack:

```bash
aws cloudformation describe-stacks --stack-name auth-service-ecs --query "Stacks[0].Outputs[?OutputKey=='AppUrl'].OutputValue" --output text
```
