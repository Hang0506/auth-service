# Cấu hình OIDC – GitHub Actions với AWS IAM

Hướng dẫn cấu hình **OpenID Connect (OIDC)** để GitHub Actions xác thực với AWS mà không cần lưu Access Key / Secret Key.

---

## 1. Tạo OIDC Provider (IAM)

Thao tác trên **IAM Console**.

### Bước 1: Mở Identity providers

- Vào **IAM Console** → **Identity providers** → **Add provider**

### Bước 2: Cấu hình provider

| Trường | Giá trị |
|--------|--------|
| **Provider type** | OpenID Connect |
| **Provider URL** | `https://token.actions.githubusercontent.com` |
| **Audience** | `sts.amazonaws.com` |

Sau đó chọn **Add provider**.

---

## 2. Tạo IAM Role dùng cho GitHub Actions (OIDC)

### 2.1 Tạo Role

- **IAM Console** → **Roles** → **Create role**
- **Trusted entity type:** Custom trust policy (sẽ chỉnh Trust policy ở bước sau)

### 2.2 Thông tin Role (ví dụ)

| Trường | Giá trị |
|--------|--------|
| **Role name** | `DEMOGitHubActionsRole` (hoặc tên bạn chọn) |

### 2.3 Gắn Permissions policies (ví dụ cho demo)

- `AmazonS3FullAccess`
- `AWSCloudFormationFullAccess`
- `AWSLambda_FullAccess`
- `CloudWatchLogsFullAccess`

*(Có thể thay bằng policy tối thiểu theo nhu cầu.)*

### 2.4 Trust relationship – Chỉ trust repo của bạn

Vào Role → **Trust relationships** → **Edit trust policy**, dán policy dưới đây.

**Chỉ cho phép các repo trong org/account `cloudmentor-pro`:**

```json
{
    "Version": "2008-10-17",
    "Statement": [
        {
            "Effect": "Allow",
            "Principal": {
                "Federated": "arn:aws:iam::067057696393:oidc-provider/token.actions.githubusercontent.com"
            },
            "Action": "sts:AssumeRoleWithWebIdentity",
            "Condition": {
                "StringLike": {
                    "token.actions.githubusercontent.com:sub": [
                        "repo:cloudmentor-pro/*"
                    ]
                }
            }
        }
    ]
}
```

**Lưu ý:** Thay `067057696393` bằng **AWS Account ID** của bạn nếu khác.

---

## 3. Các kiểu Trust (repo / branch)

Bạn có thể giới hạn theo **một repo**, **nhiều branch**, hoặc **pull_request**.

### Case 1: Toàn bộ branch của một repo

Cho phép mọi branch trong repo cụ thể:

```yaml
Condition:
  StringLike:
    token.actions.githubusercontent.com:sub:
      - 'repo:<GitHub username>/<GitHub repo name>:ref:refs/heads/*'
```

**Ví dụ:** Chỉ repo `cloudmentor-pro/my-app`, mọi branch:

```yaml
- 'repo:cloudmentor-pro/my-app:ref:refs/heads/*'
```

---

### Case 2: Chỉ các branch có tiền tố (prefix)

Ví dụ: chỉ các branch `release/*`, `feature/*`:

```yaml
Condition:
  StringLike:
    token.actions.githubusercontent.com:sub:
      - 'repo:<GitHub username>/<GitHub repo name>:ref:refs/heads/prefix-*'
```

**Ví dụ:** Chỉ branch bắt đầu bằng `release-`:

```yaml
- 'repo:cloudmentor-pro/my-app:ref:refs/heads/release-*'
```

---

### Case 3: Nhiều branch cụ thể trong một repo

Chỉ `develop` và `feature`:

```yaml
Condition:
  ForAnyValue:StringLike:
    token.actions.githubusercontent.com:sub:
      - 'repo:<GitHub username>/<GitHub repo name>:ref:refs/heads/develop'
      - 'repo:<GitHub username>/<GitHub repo name>:ref:refs/heads/feature'
```

**Ví dụ:**

```yaml
- 'repo:cloudmentor-pro/my-app:ref:refs/heads/develop'
- 'repo:cloudmentor-pro/my-app:ref:refs/heads/main'
```

---

### Case 4: Nhiều branch + cho phép workflow chạy từ Pull Request

Vừa cho branch `develop`/`feature`, vừa cho workflow được kích hoạt bởi `pull_request`:

```yaml
Condition:
  ForAnyValue:StringLike:
    token.actions.githubusercontent.com:sub:
      - 'repo:<GitHub username>/<GitHub repo name>:ref:refs/heads/develop'
      - 'repo:<GitHub username>/<GitHub repo name>:ref:refs/heads/feature'
      - 'repo:<GitHub username>/<GitHub repo name>:pull_request'
```

**Ví dụ:**

```yaml
- 'repo:cloudmentor-pro/my-app:ref:refs/heads/develop'
- 'repo:cloudmentor-pro/my-app:ref:refs/heads/main'
- 'repo:cloudmentor-pro/my-app:pull_request'
```

---

## 4. Dùng Role trong GitHub Actions workflow

Trong workflow, khai báo OIDC và assume role:

```yaml
name: Deploy to AWS

on:
  push:
    branches: [main]

permissions:
  id-token: write
  contents: read

jobs:
  deploy:
    runs-on: ubuntu-latest
    steps:
      - name: Configure AWS credentials
        uses: aws-actions/configure-aws-credentials@v4
        with:
          role-to-assume: arn:aws:iam::067057696393:role/DEMOGitHubActionsRole
          aws-region: us-east-1
      # ... các bước deploy (S3, Lambda, CloudFormation, v.v.)
```

**Lưu ý:**

- `permissions.id-token: write` là bắt buộc để lấy OIDC token.
- `role-to-assume` phải trùng với ARN của IAM Role vừa tạo (đổi account ID nếu cần).

---

## 5. Tóm tắt

| Bước | Nội dung |
|------|----------|
| 1 | Tạo OIDC Provider: URL `https://token.actions.githubusercontent.com`, Audience `sts.amazonaws.com` |
| 2 | Tạo IAM Role (ví dụ `DEMOGitHubActionsRole`), gắn policy (S3, CloudFormation, Lambda, CloudWatch…) |
| 3 | Chỉnh Trust policy: Principal = OIDC provider, Condition = `token.actions.githubusercontent.com:sub` theo repo/branch (chọn 1 trong 4 case trên) |
| 4 | Trong workflow: `permissions.id-token: write` và `aws-actions/configure-aws-credentials@v4` với `role-to-assume` |

Sau khi cấu hình xong, GitHub Actions có thể gọi AWS mà không cần lưu AWS credentials trong repo.
