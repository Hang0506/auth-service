# Cấu hình ECR + OIDC cho GitHub Actions

Bạn đã có Identity Provider: `arn:aws:iam::555602967137:oidc-provider/token.actions.githubusercontent.com`

## 1. Tạo ECR repository

```bash
aws ecr create-repository --repository-name auth-service --region ap-southeast-1
```

## 2. Tạo IAM role cho GitHub Actions (OIDC)

### Trust policy (thay `YOUR_ORG/YOUR_REPO` bằng repo thật, ví dụ `myorg/auth-services`)

```json
{
  "Version": "2012-10-17",
  "Statement": [
    {
      "Effect": "Allow",
      "Principal": {
        "Federated": "arn:aws:iam::555602967137:oidc-provider/token.actions.githubusercontent.com"
      },
      "Action": "sts:AssumeRoleWithWebIdentity",
      "Condition": {
        "StringEquals": {
          "token.actions.githubusercontent.com:aud": "sts.amazonaws.com"
        },
        "StringLike": {
          "token.actions.githubusercontent.com:sub": "repo:YOUR_ORG/YOUR_REPO:*"
        }
      }
    }
  ]
}
```

### Permission policy (gắn vào role)

```json
{
  "Version": "2012-10-17",
  "Statement": [
    {
      "Effect": "Allow",
      "Action": [
        "ecr:GetAuthorizationToken"
      ],
      "Resource": "*"
    },
    {
      "Effect": "Allow",
      "Action": [
        "ecr:BatchCheckLayerAvailability",
        "ecr:GetDownloadUrlForLayer",
        "ecr:BatchGetImage",
        "ecr:PutImage",
        "ecr:InitiateLayerUpload",
        "ecr:UploadLayerPart",
        "ecr:CompleteLayerUpload"
      ],
      "Resource": "arn:aws:ecr:ap-southeast-1:555602967137:repository/auth-service"
    }
  ]
}
```

Sau khi tạo role, lấy **Role ARN** (dạng `arn:aws:iam::555602967137:role/github-actions-ecr`).

## 3. GitHub repo: Secrets / Variables

| Loại   | Tên            | Ví dụ / Ghi chú |
|--------|----------------|------------------|
| Secret | `AWS_ROLE_ARN` | `arn:aws:iam::555602967137:role/github-actions-ecr` (ARN của role vừa tạo) |
| Variable | `ECR_REPOSITORY` | `auth-service` (tên repo ECR, mặc định đã dùng nếu không set) |
| Variable | `AWS_REGION` | `ap-southeast-1` (mặc định đã dùng nếu không set) |

**Settings → Secrets and variables → Actions** → thêm Secret `AWS_ROLE_ARN` (bắt buộc).

Sau khi cấu hình, mỗi lần push lên `main`, workflow sẽ build Docker và push image lên ECR với tag `latest` và tag theo com mit (7 ký tự).
