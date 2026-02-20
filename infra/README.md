# Infrastructure – Auth Service (CloudFormation)

Hạ tầng deploy auth-service: VPC (mạng) và ECS (Fargate + ALB), định nghĩa bằng **CloudFormation** trong thư mục `cloudformation/`.

## Cấu trúc

- **cloudformation/vpc.yaml** – Stack VPC: VPC, 2 public + 2 private subnets, IGW, NAT, VPC endpoints (S3, DynamoDB, ECR, Logs, STS).
- **cloudformation/ecs.yaml** – Stack ECS: ECS cluster, Fargate task, ALB, IAM roles, log group (import VPC từ stack VPC).

Chi tiết parameters, outputs và lệnh deploy: xem **cloudformation/README.md**.

## Yêu cầu

- ECR repository `auth-service` đã tồn tại và có ít nhất một image (chạy CI build & push trước).
- CD workflow (`.github/workflows/cd.yml`) deploy lần lượt stack VPC rồi stack ECS.

## Lưu ý

- Task definition dùng image `{ECR}:latest`. Sau mỗi lần CI push image mới, CD sẽ force ECS deployment để Fargate kéo image mới.
- Health check ALB trỏ tới `/health` (app cần có endpoint này).
