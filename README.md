# GAM106 — Đề thi thử 2: Hệ thống quản lý Bang hội (Guild Management Web API)

Web API quản lý bang hội của game online, xây dựng bằng **ASP.NET Core (C#) + Entity Framework Core + MySQL**.
Cơ sở dữ liệu được tạo **hoàn toàn bằng Migration** (không dùng `EnsureCreated`, không dùng InMemory/SQLite).

---

## 1. Công nghệ

| Thành phần | Phiên bản |
|---|---|
| .NET | `net10.0` |
| ASP.NET Core Web API | 10.0 |
| Entity Framework Core | 10.0.12 |
| Provider MySQL | `MySql.EntityFrameworkCore` 10.0.12 |
| Xác thực | JWT (HMAC-SHA256) trong cookie `HttpOnly` + bảng `Session` để thu hồi tức thì |
| Tài liệu API | Swagger UI (Swashbuckle.AspNetCore) |

---

## 2. Yêu cầu môi trường

- .NET SDK 10.0 trở lên
- MySQL 8.0 trở lên (đã test trên MySQL 26.10)
- `dotnet-ef` (cài bằng `dotnet tool install --global dotnet-ef`)

---

## 3. Cấu hình

`Gam106.Api/appsettings.json` **không chứa secret nào** — hai giá trị nhạy cảm để trống có chủ đích:

```json
{
  "ConnectionStrings": { "Default": "" },
  "Jwt": { "Key": "" }
}
```

Khi chạy, ứng dụng đọc thêm (theo thứ tự ưu tiên tăng dần):

1. `appsettings.json`
2. `appsettings.Local.json` — **đã bị `.gitignore` bỏ qua**, dùng cho máy dev
3. **Biến môi trường** (`ConnectionStrings__Default`, `Jwt__Key`)
4. **Tham số dòng lệnh** (`--ConnectionStrings:Default=...`)

> 📝 Sửa `appsettings.Local.json` khi app đang chạy sẽ **có hiệu lực ngay** (hot reload),
> không cần khởi động lại.

Chọn **một** trong hai cách sau để cấu hình máy dev:

**Cách A — biến môi trường (khuyến nghị):**

```powershell
$env:ConnectionStrings__Default = "Server=127.0.0.1;Port=3306;Database=Gam106Guild;User=<user>;Password=<password>;"
$env:Jwt__Key = "<chuỗi ngẫu nhiên >= 32 ký tự>"
```

**Cách B — file local (không bao giờ commit):**

Tạo `Gam106.Api/appsettings.Local.json`:

```json
{
  "ConnectionStrings": {
    "Default": "Server=127.0.0.1;Port=3306;Database=Gam106Guild;User=<user>;Password=<password>;"
  },
  "Jwt": { "Key": "<chuỗi ngẫu nhiên >= 32 ký tự>" }
}
```

> 🔒 Nếu để trống cả hai, ứng dụng **dừng ngay khi khởi động** kèm thông báo tiếng Việt
> chỉ rõ cần đặt `ConnectionStrings__Default` và `Jwt__Key` — không chạy với cấu hình rỗng.
>
> 📌 **Cổng MySQL:** đổi `Port=` cho khớp MySQL trên máy bạn (mặc định 3306).

Trước khi chạy lần đầu, tạo database rỗng (schema do migration sinh ra, **không tạo bảng tay**):

```sql
CREATE DATABASE Gam106Guild CHARACTER SET utf8mb4 COLLATE utf8mb4_unicode_ci;
```

---

## 4. Chạy ứng dụng

```powershell
cd Gam106.Api

# 1) Tạo database schema bằng migration
dotnet ef database update

# 2) Chạy API
dotnet run --urls http://localhost:5080
```

Ứng dụng tự chạy `MigrateAsync()` + seeder idempotent khi khởi động, nên chỉ cần chạy `dotnet run` là đủ.

- **Swagger UI:** <http://localhost:5080/swagger>
- **Swagger JSON:** <http://localhost:5080/swagger/v1/swagger.json>

---

## 5. Tài khoản seed

Mật khẩu của **tất cả** tài khoản seed: `Abc@123`

| Username | Vai trò | Bang hội | Ghi chú |
|---|---|---|---|
| `admin` | Admin | — | Quản trị hệ thống, không thuộc bang nào |
| `player01` | Player | Rồng Lửa | **Leader** |
| `player02` | Player | Rồng Lửa | Officer |
| `player03` | Player | Rồng Lửa | Member |
| `player04` | Player | Rồng Lửa | Member |
| `player05` | Player | Bão Tố | **Leader** |
| `player06` | Player | Bão Tố | Officer |
| `player07` | Player | Bão Tố | Member |
| `player08` | Player | — | Không bang, có 1 đơn **Pending** vào Rồng Lửa |
| `player09` | Player | Bão Tố | Member (đơn cũ đã **Accepted**) |
| `player10` | Player | — | Không bang, có 1 đơn **Rejected** |
| `player11` | Player | — | Không bang |

Mọi tài khoản khởi tạo với `Gold = 1000`.

---

## 6. Quy ước lỗi

Mọi lỗi trả về `application/json` dạng:

```json
{ "message": "Nội dung lỗi bằng tiếng Việt có dấu." }
```

| Mã | Ý nghĩa |
|---|---|
| 400 | Dữ liệu không hợp lệ (validation) |
| 401 | Chưa đăng nhập / phiên hết hạn / đã thu hồi |
| 403 | Không đủ quyền, sai rank, tài khoản bị khóa |
| 404 | Không tìm thấy tài nguyên |
| 409 | Xung đột nghiệp vụ (trùng tên, thiếu Gold, bang đầy, ...) |

---

## 7. Danh sách API

### Xác thực / Tài khoản
| Method | Route | Quyền |
|---|---|---|
| POST | `/api/auth/register` | Guest |
| POST | `/api/auth/login` | Guest |
| POST | `/api/auth/logout` | Đã đăng nhập |
| GET | `/api/account/profile` | Đã đăng nhập |
| POST | `/api/account/change-password` | Đã đăng nhập |

### Bang hội
| Method | Route | Quyền |
|---|---|---|
| GET | `/api/guilds` | Đã đăng nhập |
| POST | `/api/guilds` | Đã đăng nhập (không phải Admin) |
| POST | `/api/guilds/{guildId}/join-requests` | Đã đăng nhập (không phải Admin) |
| GET | `/api/join-requests/mine` | Đã đăng nhập |
| DELETE | `/api/join-requests/{requestId}` | Đã đăng nhập |
| GET | `/api/guilds/my/members` | Member |
| POST | `/api/guilds/my/contribute` | Member |
| POST | `/api/guilds/my/leave` | Member |
| GET | `/api/guilds/my/join-requests` | Officer / Leader |
| POST | `/api/guilds/my/join-requests/{requestId}/approve` | Officer / Leader |
| POST | `/api/guilds/my/join-requests/{requestId}/reject` | Officer / Leader |
| DELETE | `/api/guilds/my/members/{playerId}` | Officer / Leader |
| PUT | `/api/guilds/my` | Leader |
| POST | `/api/guilds/my/members/{playerId}/promote` | Leader |
| POST | `/api/guilds/my/members/{playerId}/demote` | Leader |
| POST | `/api/guilds/my/transfer-leader` | Leader |
| DELETE | `/api/guilds/my` | Leader |

### Quản trị
| Method | Route | Quyền |
|---|---|---|
| GET | `/api/admin/players` | Admin |
| POST | `/api/admin/players/{playerId}/lock` | Admin |
| POST | `/api/admin/players/{playerId}/unlock` | Admin |

---

## 8. Kiểm thử nhanh trên Swagger

Cookie đăng nhập được trình duyệt gửi tự động sau khi gọi `/api/auth/login`, nên chỉ cần login một lần rồi gọi các API còn lại.

1. **Đăng nhập:** `POST /api/auth/login` → `{ "username": "player01", "password": "Abc@123" }`
2. **Xem hồ sơ:** `GET /api/account/profile`
3. **Danh sách bang hội:** `GET /api/guilds?page=1&pageSize=10&search=rồng`

### Kịch bản kiểm tra nghiệp vụ

| # | Kịch bản | Cách làm | Kết quả mong đợi |
|---|---|---|---|
| 1 | Tạo bang khi thiếu Gold | Login `player11` (1000 Gold) → tạo 1 bang (mất 500) → tạo bang thứ 2 | `409` "không đủ Gold"; Gold không đổi, không có bang mới |
| 2 | Duyệt khi bang đầy | Bang có `MaxMembers = 10` và đã đủ 10 người → `approve` | `409`; đơn vẫn `Pending`, không thêm thành viên |
| 3 | Demote có hiệu lực ngay | Officer đang đăng nhập bị Leader `demote` → dùng lại phiên cũ gọi `approve` | `403` ngay lập tức (rank đọc từ DB mỗi request) |
| 4 | Khóa tài khoản có hiệu lực ngay | Admin `lock` một player đang đăng nhập → player gọi API bất kỳ | `401`/`403` ngay lập tức |
| 5 | Giải tán hoàn Treasury | Leader là thành viên duy nhất, `Treasury = 1200` → `DELETE /api/guilds/my` | `204`; Gold của Leader `+1200`; bang bị xóa; đơn `Pending` → `Rejected` |

---

## 9. Cấu trúc thư mục

```
Gam106.Api/
├── Auth/            # Middleware xác thực, phân quyền, xử lý lỗi
├── Common/          # ApiException, phân trang
├── Contracts/       # DTO request/response (không lộ entity)
├── Controllers/     # Endpoint
├── Data/            # DbContext, entity, seeder
├── Migrations/      # Migration sinh schema
├── Services/        # Nghiệp vụ (Auth, Guild, Admin, Token, Password)
└── Program.cs       # Cấu hình DI, JWT, Swagger, pipeline
```

---

## 10. Ghi chú thiết kế

- **Không trả entity ra ngoài:** mọi response đều là DTO, không có `PasswordHash`.
- **JWT chỉ nằm trong cookie `HttpOnly`**, không trả token trong body → chống đọc token bằng JavaScript.
- **Bảng `Session`** cho phép thu hồi phiên tức thì khi logout / đổi mật khẩu / khóa tài khoản.
- **Role và Rank luôn đọc lại từ DB** ở mỗi request, không tin claim trong token → demote/kick/transfer/khóa có hiệu lực ngay.
- **Transaction** cho các nghiệp vụ nhiều bước: tạo bang, góp vàng, giải tán bang.
- **Ràng buộc dữ liệu** ở tầng DB: `UNIQUE` (Username, GuildName, PlayerId trong GuildMember), `CHECK` (Gold/Treasury/ContributedGold >= 0), khóa ngoại, collation `utf8mb4_unicode_ci` để so sánh không phân biệt hoa thường.
