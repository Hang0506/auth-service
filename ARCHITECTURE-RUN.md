# Kiến trúc & Chạy Services (Architecture & Run Guide)

Tài liệu mô tả kiến trúc hệ thống và cách chạy các services (Auth, Content, DynamoDB, Frontend).

---

## 1. Kiến trúc tổng  quan

```
┌─────────────────────────────────────────────────────────────────────────┐
│                          streamly-network (Docker)                        │
├─────────────────────────────────────────────────────────────────────────┤
│                                                                          │
│   ┌──────────────┐     ┌──────────────┐     ┌──────────────────────┐   │
│   │   Frontend   │     │ Auth Service │     │   Content Service    │   │
│   │ (streamly-   │────▶│   :5000      │     │       :5001           │   │
│   │   home)      │     │   (port 8080)│     │   (port 8080)         │   │
│   │   :5173      │     └──────┬───────┘     └──────────┬───────────┘   │
│   └──────────────┘            │                        │                │
│         │                     │                        │                │
│         │                     ▼                        ▼                │
│         │             ┌───────────────────────────────────────┐        │
│         │             │     DynamoDB Local (:8000) / AWS       │        │
│         └─────────────│     (shared tables: Users, Content)    │        │
│                       └───────────────────────────────────────┘        │
│                                                                          │
└─────────────────────────────────────────────────────────────────────────┘
```

| Service         | Port (host) | Port (container) | Mô tả                          |
|-----------------|-------------|------------------|--------------------------------|
| **auth-service**| 5000        | 8080             | Đăng ký, đăng nhập, JWT        |
| **content-service** | 5001   | 8080             | Nội dung, media                |
| **dynamodb-local** | 8000     | 8000             | Database local (optional)      |
| **frontend**    | 5173        | 5173             | streamly-home (Vite)            |

---

## 2. Chạy toàn bộ kiến trúc (Docker Compose)

Từ **root repo** `Demo-AWS`:

```bash
# Chạy tất cả services
docker-compose up -d

# Xem logs
docker-compose logs -f

# Dừng
docker-compose down
```

**Yêu cầu:** Docker, Docker Compose.

**URLs sau khi chạy:**
- Auth API: http://localhost:5000  
- Content API: http://localhost:5001  
- Frontend: http://localhost:5173  
- DynamoDB Local: http://localhost:8000  

---

## 3. Chạy chỉ Auth Service

### 3.1 Chạy bằng .NET (local, không Docker)

**Yêu cầu:** .NET 8 SDK.

```bash
cd services/auth-service
dotnet run --project src/AuthService.Api/AuthService.Api.csproj
```

- API: http://localhost:5000 hoặc https://localhost:5001 (tùy `launchSettings.json`).
- Cần **DynamoDB**: dùng DynamoDB Local hoặc AWS (cấu hình qua env / `appsettings.json`).

**Dùng DynamoDB Local:** chạy DynamoDB Local trước (port 8000), sau đó:

```powershell
$env:DYNAMODB_SERVICE_URL="http://localhost:8000"
dotnet run --project src/AuthService.Api/AuthService.Api.csproj
```

### 3.2 Chạy Auth Service bằng Docker

Từ **root repo**:

```bash
docker-compose up -d auth-service
```

Hoặc build và chạy chỉ auth-service:

```bash
cd services/auth-service
docker build -t auth-service .
docker run -p 5000:8080 -e DYNAMODB_SERVICE_URL=http://host.docker.internal:8000 auth-service
```

*(Nếu dùng DynamoDB Local trên host, dùng `host.docker.internal:8000`.)*

---

## 4. Biến môi trường quan trọng (Auth Service)

| Biến | Mô tả | Mặc định (ví dụ) |
|------|--------|-------------------|
| `DYNAMODB_SERVICE_URL` | URL DynamoDB Local; để trống = dùng AWS | (trống) |
| `DYNAMODB_REGION` | Region DynamoDB | `us-east-1` |
| `AWS_ACCESS_KEY_ID` | AWS key (khi dùng AWS DynamoDB) | - |
| `AWS_SECRET_ACCESS_KEY` | AWS secret | - |
| `JWT_SECRET_KEY` | Secret ký JWT (≥ 32 ký tự) | `your-secret-key-...` |
| `JWT_ISSUER` | Issuer JWT | `streamly-auth-service` |
| `JWT_AUDIENCE` | Audience JWT | `streamly-platform` |
| `ACCESS_TOKEN_EXPIRATION_MINUTES` | Thời hạn access token | `15` |
| `REFRESH_TOKEN_EXPIRATION_DAYS` | Thời hạn refresh token | `7` |

---

## 5. Health check

- **Auth:** `GET http://localhost:5000/health`  
- **Content:** `GET http://localhost:5001/health`  

Docker Compose dùng các endpoint này cho healthcheck (interval 30s).

---

## 6. Swagger / API docs

- Auth: http://localhost:5000/swagger  
- Content: http://localhost:5001/swagger  

---

## 7. Thứ tự chạy gợi ý (development)

1. **DynamoDB Local** (nếu dùng local DB):  
   `docker-compose up -d dynamodb-local`
2. **Auth Service:**  
   `docker-compose up -d auth-service` hoặc `dotnet run` trong `auth-service`.
3. **Content Service:**  
   `docker-compose up -d content-service`
4. **Frontend:**  
   `docker-compose up -d frontend` hoặc chạy Vite trong `streamly-home`.

Hoặc một lệnh: `docker-compose up -d` từ root repo.
