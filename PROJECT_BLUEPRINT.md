# PROJECT_BLUEPRINT — Tài liệu Kiến trúc & Tiêu chuẩn Kỹ thuật

> Tài liệu chuẩn mực (Blueprint) dùng để khởi tạo một dự án mới trên cùng nền tảng công nghệ, kiến trúc Clean Architecture 4 tầng, cơ chế bảo mật Cookie + RBAC động, quy ước code và hệ thống giao diện (UI/UX Design System), áp dụng cho một nghiệp vụ mới bất kỳ.

---

## 1. Tech Stack & Cấu hình Môi trường

### 1.1. Nền tảng cốt lõi
| Thành phần | Công nghệ / Phiên bản | Ghi chú kỹ thuật |
| :--- | :--- | :--- |
| Ngôn ngữ & Runtime | **C# / .NET 8.0** (`net8.0`) | Bật `<Nullable>enable</Nullable>` và `<ImplicitUsings>enable</ImplicitUsings>` ở cả 4 project |
| Web Framework | **ASP.NET Core MVC 8.0** | Razor Views, ViewComponents, MVC Controllers kết hợp `[ApiController]` JSON endpoints, Distributed Memory Session |
| Hệ quản trị CSDL | **Microsoft SQL Server** | Kết nối qua EF Core `UseSqlServer`, hỗ trợ `SplitQuery` và `snake_case` |
| Công cụ Build & CLI | **.NET 8 SDK** (`dotnet build`, `dotnet run`, `dotnet ef`) | Hỗ trợ Kestrel local dev và Visual Studio / CLI |
| Cấu hình Run Local | `http://localhost:5263` / `https://localhost:7079` | Cấu hình qua `Properties/launchSettings.json` với `ASPNETCORE_ENVIRONMENT=Development` |

### 1.2. Thư viện & Gói cốt lõi
| Lớp / Vị trí | Gói / Thư viện | Phiên bản | Mục đích sử dụng |
| :--- | :--- | :--- | :--- |
| Application | `FluentValidation.AspNetCore` | `11.3.0` | Kiểm tra hợp lệ dữ liệu DTO có cấu trúc |
| Infrastructure | `Microsoft.EntityFrameworkCore.SqlServer` | `8.0.8` | Provider kết nối và truy vấn SQL Server cho EF Core |
| Infrastructure | `EFCore.NamingConventions` | `8.0.3` | Tự động chuyển tên bảng, cột, khóa sang `snake_case` |
| Infrastructure | `BCrypt.Net-Next` | `4.0.3` | Băm và xác thực mật khẩu thích ứng (`WorkFactor = 12`) |
| Web | `Microsoft.EntityFrameworkCore.Design` | `8.0.8` | Thiết kế và sinh code EF Core Migrations |
| Web | `Microsoft.EntityFrameworkCore.Tools` | `8.0.8` | Công cụ CLI / Package Manager Console cho Migrations |
| Frontend (Local) | `Bootstrap` (`wwwroot/lib/bootstrap`) | `5.1.0` | Hệ thống grid, layout và component UI chuẩn |
| Frontend (Local) | `jQuery` + `jquery-validation` + `unobtrusive` | `3.6.0` | Client-side validation tích hợp với `DataAnnotations` và thao tác DOM |
| Frontend (CDN) | `Bootstrap Icons` | `1.11.3` | Bộ icon vector chuẩn (`cdn.jsdelivr.net/npm/bootstrap-icons@1.11.3/font/bootstrap-icons.min.css`) |
| Frontend (CDN) | `Chart.js` | Latest CDN | Vẽ biểu đồ thống kê trên trang quản trị (`_AdminLayout`) |
| Typography (CDN) | `Google Fonts` | — | `Plus Jakarta Sans` (400–800), `Playfair Display` (500–800 + italic), `Cormorant Garamond` (600–700) |

### 1.3. Cấu trúc File Cấu hình Môi trường (Placeholder)

#### `appsettings.json`
```json
{
  "ConnectionStrings": {
    "DefaultConnection": "Server=<DB_SERVER>;Database=<DB_NAME>;Trusted_Connection=True;TrustServerCertificate=True;MultipleActiveResultSets=true;"
    // Hoặc dùng SQL Authentication:
    // "DefaultConnection": "Server=<DB_SERVER>;Database=<DB_NAME>;User Id=<DB_USER>;Password=<DB_PASSWORD>;TrustServerCertificate=True;MultipleActiveResultSets=true;"
  },
  "Logging": {
    "LogLevel": {
      "Default": "Information",
      "Microsoft.AspNetCore": "Warning"
    }
  },
  "AllowedHosts": "*"
}
```

#### `Properties/launchSettings.json`
```json
{
  "profiles": {
    "http": {
      "commandName": "Project",
      "dotnetRunMessages": true,
      "launchBrowser": true,
      "applicationUrl": "http://localhost:5263",
      "environmentVariables": {
        "ASPNETCORE_ENVIRONMENT": "Development"
      }
    },
    "https": {
      "commandName": "Project",
      "dotnetRunMessages": true,
      "launchBrowser": true,
      "applicationUrl": "https://localhost:7079;http://localhost:5263",
      "environmentVariables": {
        "ASPNETCORE_ENVIRONMENT": "Development"
      }
    }
  }
}
```

---

## 2. Kiến trúc tổng thể & Cấu trúc thư mục

### 2.1. Sơ đồ cây thư mục chuẩn (Clean Architecture 4 tầng)
```text
<ProjectName>.sln
├── <ProjectName>.Domain/                  # Tầng lõi nghiệp vụ (0 phụ thuộc thư viện ngoài)
│   ├── Entities/                          # BaseEntity.cs và các Domain Entity thuần
│   ├── Enums/                             # Các enum trạng thái, phân loại dùng chung
│   ├── Exceptions/                        # Ngoại lệ nghiệp vụ tùy biến (Domain Exceptions)
│   └── Interfaces/                        # IRepository.cs, IUnitOfWork.cs
│
├── <ProjectName>.Application/             # Tầng điều phối nghiệp vụ & hợp đồng dữ liệu
│   ├── DTOs/                              # Request/Response DTO và ListViewModel kèm DataAnnotations
│   ├── Interfaces/                        # I*Service.cs (IPermissionService, IPasswordHasherService, ...)
│   └── Security/                          # PermissionCodes.cs (hằng số và helper kiểm tra mã quyền)
│
├── <ProjectName>.Infrastructure/          # Tầng triển khai dữ liệu, bảo mật & background jobs
│   ├── Data/                              # ApplicationDbContext.cs, DataSeeder.cs
│   ├── Migrations/                        # Lịch sử EF Core Migrations
│   ├── Repositories/                      # Repository<T>.cs, UnitOfWork.cs
│   ├── Services/                          # Triển khai I*Service (PermissionService, PasswordHasherService, ...)
│   └── Workers/                           # Các tác vụ chạy nền kế thừa BackgroundService
│
└── <ProjectName>.Web/                     # Tầng trình bày MVC, API nội bộ & Middleware
    ├── Authorization/                     # HasPermissionAttribute, PermissionPolicyProvider, Handler, CookieSessionValidator
    ├── Controllers/                       # MVC Controllers & [ApiController] endpoints
    ├── ViewComponents/                    # Menu/Sidebar động theo quyền (AdminSidebarViewComponent, ...)
    ├── Models/                            # ErrorViewModel và model phục vụ riêng tầng Web
    ├── Properties/                        # launchSettings.json
    ├── Views/                             # Razor Views phân tách theo Controller + Shared Layouts
    │   ├── Shared/                        # _LayoutClient.cshtml, _AdminLayout.cshtml, _Layout.cshtml, _ValidationScriptsPartial.cshtml
    │   ├── Account/                       # Login.cshtml, Register.cshtml, AccessDenied.cshtml, ...
    │   ├── <Feature>/                     # Index.cshtml, Create.cshtml, Edit.cshtml, Details.cshtml
    │   ├── _ViewImports.cshtml            # Khai báo TagHelper & namespace mặc định
    │   └── _ViewStart.cshtml              # Layout mặc định
    ├── wwwroot/                           # Tài nguyên tĩnh (css/site.css, js/, images/, lib/)
    ├── appsettings.json
    └── Program.cs                         # Entry point: DI container, Middleware pipeline, Seed startup
```

### 2.2. Luồng xử lý Request chuẩn (`Program.cs`)
```text
Client Request
  │
  ▼
[Production] UseExceptionHandler("/Home/Error") -> UseHsts()
  │
  ▼
UseHttpsRedirection() -> UseStaticFiles() -> UseRouting()
  │
  ▼
UseSession()                           (Distributed Memory Cache, IdleTimeout 2h, HttpOnly)
  │
  ▼
UseAuthentication()                    (Cookie Auth 8h Sliding + CookieSessionValidator.ValidateAsync)
  │
  ▼
UseAuthorization()                     (PermissionPolicyProvider -> PermissionAuthorizationHandler -> IPermissionService)
  │
  ▼
MapControllerRoute("{controller=Home}/{action=Index}/{id?}")
  │
  ▼
Controller Action
  ├── Đọc dữ liệu: IUnitOfWork / ApplicationDbContext (.AsNoTracking() + .Select() DTO)
  ├── Ghi dữ liệu: Service / IUnitOfWork.Repository<T>() -> AuditLog -> CommitAsync() / CommitTransactionAsync()
  ▼
SQL Server (EF Core SplitQuery + snake_case)
  │
  ▼
Response: Razor View (DTO/ViewModel + TempData) hoặc JSON ({ success, message, data })
```

### 2.3. Các Design Pattern áp dụng
- **Clean Architecture 4 tầng**: Tách biệt rõ ràng chiều phụ thuộc (`Web -> Infrastructure & Application -> Domain`).
- **MVC + Hybrid JSON/API**: Controller phục vụ Razor View truyền thống cho SSR kết hợp các action trả JSON hoặc `[ApiController]` riêng cho AJAX/tìm kiếm.
- **Generic Repository + Unit of Work**: `IRepository<T>` trừu tượng hóa thao tác CRUD chuẩn; `IUnitOfWork` quản lý cache repository theo kiểu `Type`, `CommitAsync()` và transaction tường minh (`BeginTransactionAsync`, `CommitTransactionAsync`, `RollbackTransactionAsync`).
- **Built-in Dependency Injection**: Đăng ký `Scoped` cho `IUnitOfWork`, `IRepository<>`, Services và `IAuthorizationHandler`; `Singleton` cho `IPasswordHasherService` và `IAuthorizationPolicyProvider`; `AddHostedService` cho `BackgroundService`.
- **Dynamic Policy-based RBAC**: Phân giải policy động theo tiền tố `PERMISSION:` kết hợp bảng phân quyền Role + User Override.
- **ViewComponent**: Dựng sidebar quản trị và thanh điều hướng công khai động theo quyền người dùng.
- **Post-Redirect-Get (PRG)**: Dùng `TempData["SuccessMessage"]` / `TempData["ErrorMessage"]` sau mỗi thao tác POST tạo/sửa thành công để tránh submit trùng khi F5.

---

## 3. Quy ước Code (Coding Conventions)

### 3.1. Quy tắc đặt tên
| Đối tượng | Quy ước | Ví dụ chuẩn |
| :--- | :--- | :--- |
| Project & Thư mục C# | `PascalCase` | `<ProjectName>.Application`, `ViewComponents`, `Authorization` |
| File C# & Class | `PascalCase` (trùng tên class chính) | `SampleEntityController.cs`, `SampleEntityService.cs`, `SampleEntityDto.cs` |
| Interface | Tiền tố `I` + `PascalCase` | `IRepository<T>`, `IUnitOfWork`, `IPermissionService` |
| Method / Async Method | `PascalCase`, hậu tố `Async` cho tác vụ bất đồng bộ | `GetByIdAsync`, `CommitTransactionAsync`, `LogAuditAsync` |
| Biến cục bộ & Tham số | `camelCase` | `searchTerm`, `statusFilter`, `pageSize` |
| Private Readonly Field | Tiền tố `_` + `camelCase` | `_unitOfWork`, `_context`, `_logger` |
| Hằng số & Mã quyền/Vai trò | `PascalCase` cho `const` nội bộ; `UPPER_SNAKE_CASE` hoặc `MODULE:ACTION` cho mã nghiệp vụ/RBAC | `PolicyPrefix`, `SUPER_ADMIN`, `SAMPLE:VIEW` |
| Route / URL | MVC mặc định `PascalCase` (`{controller}/{action}/{id?}`); API `kebab-case` hoặc lowercase | `/SampleEntity/Edit/{id}`, `api/search/suggest` |
| Razor Views & Partials | `PascalCase.cshtml`; Layout & Partial có tiền tố `_` | `_AdminLayout.cshtml`, `_LayoutClient.cshtml`, `_ValidationScriptsPartial.cshtml` |
| CSS Custom Properties & Class | `kebab-case` | `--app-primary`, `.card-stat`, `.reveal-on-scroll` |

### 3.2. Tổ chức code trong Controller & Tách tầng hiển thị
- **Constructor Injection**: Nhận `IUnitOfWork`, các `I*Service` và `ILogger<T>` qua constructor.
- **Phân vùng Action**: Chia các action trong Controller bằng comment phân đoạn có đánh số thứ tự (`// === 1. GET: /SampleEntity/Index ===`).
- **Tách logic khỏi View**:
  - Truy vấn danh sách dùng `.AsNoTracking()` và chiếu trực tiếp (`.Select(...)`) sang DTO / `*ListViewModel` có phân trang (`PageNumber`, `PageSize`, `TotalCount`, `TotalPages`, `HasPreviousPage`, `HasNextPage`, `SearchTerm`, `StatusFilter`).
  - View chỉ nhận `ViewModel` hoặc `DTO` định kiểu mạnh qua `@model`, không truy vấn trực tiếp nghiệp vụ phức tạp trong View.
  - Thao tác ghi thực hiện qua Service hoặc `IUnitOfWork` kèm `AuditLog` trước khi `CommitAsync()`.

### 3.3. Format kết quả trả về & Comment Code
- **MVC View Response**: Trả `View(viewModel)` kèm kiểm tra `ModelState.IsValid`; khi chuyển hướng thành công, gán `TempData["SuccessMessage"]` hoặc `TempData["ErrorMessage"]`.
- **AJAX Action Response**: Trả cấu trúc JSON đồng nhất kèm HTTP status phù hợp (`200`, `400`, `403`, `404`):
  ```csharp
  return Json(new { success = true, message = "Thao tác thành công.", data = result });
  // Hoặc khi lỗi:
  return BadRequest(new { success = false, message = "Dữ liệu không hợp lệ." });
  ```
- **API Controller (`[ApiController]`)**: Trả `Ok(responseDto)` hoặc `BadRequest(...)`.
- **Comment Code**: Dùng XML Doc (`/// <summary>`) cho Interface, Handler bảo mật và các thuật toán cốt lõi; dùng comment dòng ngắn để giải thích lý do (`why`) hoặc xử lý trường hợp biên.

---

## 4. Cơ sở dữ liệu & Tầng truy xuất dữ liệu

### 4.1. Cơ chế kết nối & Cấu hình `ApplicationDbContext`
- Đăng ký trong `Program.cs` bằng `AddDbContext<ApplicationDbContext>`:
  - Sử dụng `UseSqlServer(connectionString, sqlOptions => sqlOptions.UseQuerySplittingBehavior(QuerySplittingBehavior.SplitQuery))` để tránh nhân bản dữ liệu khi `Include` nhiều collection.
  - Gắn `.UseSnakeCaseNamingConvention()` để đồng bộ toàn bộ schema CSDL theo `snake_case`.
- **Tự động cập nhật `UpdatedAt`**: Ghi đè `SaveChanges()` và `SaveChangesAsync()` trong `ApplicationDbContext`, duyệt `ChangeTracker.Entries<BaseEntity>()` có trạng thái `EntityState.Modified` để tự gán `entry.Entity.UpdatedAt = DateTimeOffset.UtcNow`.
- **Repository & UnitOfWork**:
  - `Repository<T>` bọc `DbSet<T>` với các phương thức `GetByIdAsync`, `ListAllAsync`, `FindAsync`, `AsQueryable`, `AddAsync`, `Update`, `Delete`, `ExistsAsync`.
  - `UnitOfWork` quản lý vòng đời `ApplicationDbContext`, cache các instance `Repository<T>` trong `Dictionary<Type, object>`, cung cấp `CommitAsync()` và bộ helper transaction (`BeginTransactionAsync`, `CommitTransactionAsync`, `RollbackTransactionAsync` tự động rollback khi có ngoại lệ).

### 4.2. Quy tắc đặt tên bảng, khóa & Cột mặc định
| Quy tắc | Chuẩn áp dụng | Chi tiết cấu hình EF Core |
| :--- | :--- | :--- |
| Tên bảng | Danh từ số nhiều `snake_case` | Khai báo tường minh `entity.ToTable("sample_entities")` |
| Khóa chính (PK) | `Guid Id` tuần tự | `HasDefaultValueSql("NEWSEQUENTIALID()")` để tránh phân mảnh clustered index |
| Khóa ngoại (FK) | `<entity_cha>_id` (`Guid` / `Guid?`) | `OnDelete(DeleteBehavior.Cascade)` cho bảng chi tiết phụ thuộc; `DeleteBehavior.Restrict` cho quan hệ cha-con tự tham chiếu hoặc danh mục dùng chung |
| Cột mặc định (`BaseEntity`) | `id`, `created_at`, `updated_at` | `created_at` mặc định SQL `SYSDATETIMEOFFSET()`, `updated_at` nullable tự cập nhật khi sửa |
| Cột trạng thái & xóa mềm | `is_active` (`bit`), `status` (`nvarchar`), `sort_order` (`int`) | Ưu tiên soft-delete (`is_active = false`) thay vì xóa cứng các bản ghi có liên kết lịch sử |
| Cột & Bảng kiểm toán | `audit_logs` | Lưu `table_name`, `record_id`, `action`, `changed_by`, `changed_at`, `old_values`, `new_values`, `ip_address` |

### 4.3. Quản lý Schema & Seed dữ liệu lần đầu
- **EF Core Migrations**: Toàn bộ thay đổi schema chính thức được quản lý tại `<ProjectName>.Infrastructure/Migrations/` qua `dotnet ef migrations add` và `dotnet ef database update`.
- **Nâng cấp Schema an toàn khi khởi động (`DataSeeder`)**:
  - Khối startup trong `Program.cs` tạo scope và gọi `await DataSeeder.SeedAsync(context, passwordHasher)` cùng hàm khởi tạo menu mặc định.
  - Đối với các cột bổ sung an toàn (additive columns), dùng kiểm tra idempotent trước khi chạy `ALTER TABLE`:
    ```sql
    IF COL_LENGTH('sample_entities', 'new_column') IS NULL
        ALTER TABLE sample_entities ADD new_column nvarchar(255) NULL;
    ```
  - Seed dữ liệu mẫu (Vai trò mặc định, danh sách Quyền hệ thống, tài khoản Admin khởi tạo, menu điều hướng) luôn kiểm tra điều kiện tồn tại (`!await context.Roles.AnyAsync()`) hoặc đánh dấu mốc phiên bản seed trong `audit_logs` (`Action = "SEED_INIT_V1"`) để đảm bảo chạy lại nhiều lần không trùng lặp.

---

## 5. Hệ thống Giao diện (UI/UX & Design System)

### 5.1. Công nghệ giao diện
- **Core CSS & Components**: Bootstrap `5.1.0` + Bootstrap Icons `1.11.3` + `wwwroot/css/site.css` tùy biến.
- **Tương tác & Biểu đồ**: jQuery `3.6.0` + `jquery-validation-unobtrusive` + Chart.js (dành cho trang thống kê quản trị).
- **Motion Architecture**: Chỉ animate trên GPU (`transform` và `opacity`), kết hợp progressive enhancement (`html.motion-enabled .reveal-on-scroll`) và tôn trọng thiết lập người dùng `@media (prefers-reduced-motion: reduce)`.

### 5.2. Design Tokens (Trích xuất chính xác từ CSS hệ thống)

#### Bảng màu (Color Palette)
| Nhóm màu | Token đề xuất (trung tính) | Mã HEX / Giá trị chính xác | Vai trò sử dụng |
| :--- | :--- | :--- | :--- |
| Primary | `--app-primary` | `#E87A90` | Màu chủ đạo nút CTA, active nav, badge, icon nhấn |
| Primary Hover | `--app-primary-hover` | `#D6687E` | Trạng thái hover nút và link |
| Primary Active / Deep | `--app-primary-active` | `#C4536C` | Chữ nút outline, nhãn badge tương phản cao |
| Primary Gradient | — | `linear-gradient(135deg, #F0859B 0%, #E87A90 100%)` | Nền nút chính và avatar người dùng (`#F28BA0 -> #E87A90` cho active sidebar) |
| Background (White) | `--app-white` / `--app-bg` | `#FFFFFF` | Nền chính trang công khai, card, topbar |
| Canvas (Admin) | `--app-canvas` | `#FFF9FA` | Nền trang khu vực quản trị |
| Surface (Soft) | `--app-surface` | `#FFF9F7` | Nền khối phụ trợ |
| Subtle Tint | `--app-subtle` | `#FFF5F7` | Nền modal header, thanh công cụ, section tint |
| Soft Accent | `--app-soft` | `#FDE8ED` | Nền icon box, badge mềm, alert cảnh báo nhẹ |
| Hover Tint | `--app-hover-tint` | `#FFF0F3` | Trạng thái hover mục sidebar, alert thành công nhạt |
| Blush & Pastel | `--app-blush` / `--app-pastel` | `#FDEEE9` / `#FAD4DC` | Nền trang trí nhẹ và viền nút outline |
| Text Primary | `--app-text` | `#3B2D2C` | Màu chữ chính (nâu đậm ấm) |
| Text Darker / Nav | `--app-text-darker` / `--app-nav-text` | `#261B1B` / `#5C494A` | Tiêu đề nhấn mạnh và liên kết menu sidebar |
| Text Muted | `--app-muted` | `#7E6E6C` / `#846B6D` | Chữ phụ, mô tả ngắn, placeholder (`#B67D88` cho sidebar group heading) |
| Border Default / Admin | `--app-border` / `--app-border-admin` | `#F4DCE2` / `#F5D5DD` | Viền card, header, bảng, sidebar |
| Border Warm / Input | `--app-border-warm` / `--app-border-input` | `#F4E3DF` / `#F2CED8` / `#F0B6C2` | Viền form input, search pill, nút outline |
| Semantic Success | — | `#2E7D32` (nền `#E8F5E9`, viền `#66BB6A`) | Trạng thái thành công quản trị; ngoài storefront được map về tông `--app-primary` |
| Semantic Warning / Star | — | `#F59E0B` | Hiển thị sao đánh giá / mức độ cảnh báo |
| Semantic Danger | — | `#E53935` / `#C62828` (nền `#FDECEA`) | Nút xóa, cảnh báo lỗi, đăng xuất |
| Frosted Glass | `--app-glass-bg` | `rgba(255, 255, 255, 0.86)` (`0.94` khi cuộn) | Kết hợp `backdrop-filter: blur(12px)` cho sticky header |

#### Typography
| Thuộc tính | Giá trị chính xác | Phạm vi áp dụng |
| :--- | :--- | :--- |
| Font Sans (Chính) | `'Plus Jakarta Sans', system-ui, -apple-system, BlinkMacSystemFont, "Segoe UI", Roboto, sans-serif` | Toàn bộ `body`, form, bảng dữ liệu, điều hướng (weight `400`–`800`) |
| Font Serif (Tiêu đề nổi bật) | `'Playfair Display', Georgia, serif` (`.font-serif`), phụ trợ `'Cormorant Garamond'` | Tên thương hiệu (`1.56rem`, `800`), tiêu đề hero và card đăng nhập (weight `500`–`800`) |
| Cỡ chữ gốc (`html`) | `14px` (mobile) -> `16px` (`@media (min-width: 768px)`) | Căn chỉnh tỷ lệ `rem` toàn hệ thống |
| Scale chữ giao diện | Brand `1.56rem` (`800`), Topbar `h5` (`1.25rem`, `700`), Sidebar item `0.89rem` (`600`–`700`), Sidebar group heading `0.7rem` (`800`, uppercase, `letter-spacing: 0.08rem`), Topbar utility `0.8rem`, Badge `0.6rem`–`0.68rem` | Thống nhất giữa Client và Admin |

#### Spacing, Border-radius, Shadow & Breakpoints
| Nhóm Token | Giá trị chính xác |
| :--- | :--- |
| Kích thước khung Layout | `--sidebar-width: 275px`, `--topbar-height: 66px`, Touch CTA `min-height: 44px`, Search bar `height: 46px` |
| Border-radius | `sm: 10px`, `md: 16px`, `lg: 24px`, `xl: 30px`, `pill: 9999px`; Sidebar item `12px`; KPI `.card-stat` `1.15rem` |
| Box-shadow | Card chuẩn `0 10px 30px rgba(232, 122, 144, 0.08)`, Hover `0 16px 36px rgba(232, 122, 144, 0.16)`, Sidebar `4px 0 24px rgba(232, 122, 144, 0.07)`, Topbar `0 2px 12px rgba(232, 122, 144, 0.05)`, Focus ring `0 0 0 0.2rem rgba(232, 122, 144, 0.22)` |
| Animation Timing | Spring `cubic-bezier(0.22, 1, 0.36, 1)`, Smooth `cubic-bezier(0.25, 0.8, 0.25, 1)` |
| Breakpoints Responsive | `575.98px` (xs mobile), `639.98px` (sm), `768px` (tăng root font lên `16px`), `991.98px / 992px` (thu gọn sidebar thành off-canvas drawer & navbar collapse), `(hover: hover) and (pointer: fine)` (hiệu ứng sheen trên desktop) |

### 5.3. Cấu trúc Phân tách Layout
1. **Layout Công khai (`_LayoutClient.cshtml`)**:
   - **Top Utility Bar**: Dải ruy-băng mảnh trên cùng hiển thị thông tin liên hệ/chính sách nhanh.
   - **Sticky Frosted-Glass Header**: Logo thương hiệu bên trái, thanh tìm kiếm dạng pill tích hợp chọn danh mục ở giữa (`max-width: 610px`), cụm nút tài khoản & hành động bên phải; tự kích hoạt hiệu ứng kính mờ `.is-scrolled` khi cuộn.
   - **Navigation Bar & Main Content & Footer**: Thanh menu điều hướng đa cấp, vùng `@RenderBody()`, chân trang thông tin.
2. **Layout Quản trị (`_AdminLayout.cshtml`)**:
   - **Fixed Left Sidebar (`275px`)**: Render động qua `@await Component.InvokeAsync("AdminSidebar")` dựa theo quyền của user; tự trượt ẩn sang trái (`margin-left: calc(-1 * var(--sidebar-width))`) ở màn hình `<= 992px` và mở bằng nút `#sidebarToggleBtn`.
   - **Sticky Topbar (`66px`)**: Nút toggle mobile, icon + `@ViewData["Title"]`, dropdown tài khoản (Avatar gradient, Họ tên, Nhãn vai trò, link Profile và form POST Logout có AntiForgeryToken).
   - **Main Body & Footer**: Hiển thị tự động `TempData["SuccessMessage"]` / `TempData["ErrorMessage"]`, vùng `@RenderBody()`, footer hệ thống và `#liveToast` cố định góc dưới bên phải.
3. **Layout Dự phòng (`_Layout.cshtml`)**: Navbar ngang tối giản dùng cho các trang lỗi hoặc trang hệ thống độc lập.
4. **Layout Xác thực (`Account/Login.cshtml`, `Register.cshtml`)**: Kế thừa `_LayoutClient`, căn giữa 1 card bo góc (`col-md-7 col-lg-5 col-xl-4`, `rounded-4 shadow-sm`) trên nền chuyển sắc `#FFF5F7 -> #FFFFFF`.

### 5.4. Thư viện Component Tái sử dụng
| Component | Cấu trúc HTML / Class Bootstrap + Custom |
| :--- | :--- |
| **Card & KPI Stat Card** | Khung chuẩn: `card border-0 shadow-sm rounded-3`. Card thống kê: `card card-stat` (bo góc `1.15rem`, viền `1px solid #F5D5DD`, nhấc `-3px` khi hover). |
| **Bảng dữ liệu + Lọc + Phân trang** | Gồm 2 card liên tiếp: (1) Card lọc dùng `<form method="get">` với `input-group` tìm kiếm, `form-select` tự submit khi đổi (`onchange="this.form.submit()"`), nút Lọc & Đặt lại; (2) Card bảng dùng `table-responsive > table table-hover align-middle mb-0`, `thead.table-light`, hàng trống có icon `bi-inbox`, và `card-footer` chứa `ul.pagination.pagination-sm`. |
| **Form nhập liệu** | Nhãn `form-label fw-semibold small`, input bo viền mềm hoặc bọc `input-group`, tag helper `asp-for`, thông báo lỗi field bằng `<span asp-validation-for="..." class="text-danger small"></span>`, cuối trang nhúng `_ValidationScriptsPartial`. |
| **Modal chuẩn** | `div.modal.fade` > `div.modal-dialog.modal-dialog-centered` > `div.modal-content.border-0.rounded-4.shadow-lg.overflow-hidden`; `modal-header` nền `#FFF5F7`; `modal-footer` nền `bg-light` với các nút `rounded-pill`. |
| **Button** | Nút chính `.btn-primary` / `.btn-app-primary` dạng pill gradient (`min-height: 44px` ở storefront, hiệu ứng vệt sáng `::after`), nút phụ `.btn-outline-primary`, nút thao tác nhanh trong bảng dùng `btn-group btn-group-sm`. |
| **Badge trạng thái** | `badge rounded-pill` kết hợp `bg-success` / `bg-secondary`, hoặc badge nền dịu `#FDE8ED` / chữ `#C4536C` / viền `#F5C2CF`; badge trên sidebar dùng `.sidebar-badge`. |
| **Alert & Toast thông báo** | Flash Alert server-side từ `TempData` (`alert alert-success alert-dismissible fade show rounded-4 shadow-sm`). Toast AJAX client-side gọi hàm `showToast(message, type)` hiển thị `#liveToast` (delay `4000ms`), tạo text bằng `document.createTextNode` để chống XSS. |

---

## 6. Các cơ chế Dùng chung & Bảo mật

### 6.1. Xác thực & Kiểm soát Phiên (`CookieSessionValidator`)
- **Cookie Authentication**: Cấu hình `AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme).AddCookie(...)` với `ExpireTimeSpan = TimeSpan.FromHours(8)`, `SlidingExpiration = true`, cùng các đường dẫn `/Account/Login`, `/Account/Logout`, `/Account/AccessDenied`.
- **Distributed Memory Session**: `IdleTimeout = TimeSpan.FromHours(2)`, `Cookie.HttpOnly = true`, `Cookie.IsEssential = true`.
- **Xác thực phiên trên từng request (`CookieSessionValidator.ValidateAsync`)**:
  - Được gắn vào `CookieAuthenticationEvents.OnValidatePrincipal`.
  - Truy vấn `Users` (`AsNoTracking`) trên mỗi request: nếu user không tồn tại hoặc `IsActive == false` thì lập tức gọi `context.RejectPrincipal()` và `SignOutAsync()` (khóa/vô hiệu hóa phiên ngay lập tức).
  - Nếu vai trò hoặc `FullName` thay đổi so với claim hiện tại, tự động tái tạo `ClaimsPrincipal` mới (`context.ReplacePrincipal(...)` + `context.ShouldRenew = true`) mà không bắt người dùng đăng nhập lại.

### 6.2. Phân quyền động (Dynamic Policy-based RBAC)
- **Chuỗi xử lý**: Attribute `[HasPermission("MODULE:ACTION")]` -> `PermissionPolicyProvider` (nhận diện tiền tố `PERMISSION:`, dựng `AuthorizationPolicy` động) -> `PermissionAuthorizationHandler` (tạo DI scope để gọi `IPermissionService.HasPermissionAsync`).
- **Thuật toán phân giải quyền 2 bước**:
  1. Kiểm tra nếu người dùng có vai trò tối cao (`SUPER_ADMIN`) -> cho phép toàn quyền.
  2. Tổng hợp toàn bộ quyền từ danh sách `Role` được gán, sau đó áp dụng bảng ghi đè theo người dùng (`UserPermission`): `is_granted = true` cấp thêm quyền; `is_granted = false` **chặn tuyệt đối** (ưu tiên cao nhất, thắng cả Role).

### 6.3. Validation (Client & Server)
- **Phía Client**: Sử dụng `jquery-validation` và `jquery-validation-unobtrusive` qua partial `_ValidationScriptsPartial`, ánh xạ tự động từ `DataAnnotations` trên DTO sang HTML5 attributes.
- **Phía Server**:
  - Sử dụng `DataAnnotations` (`[Required]`, `[StringLength]`, `[EmailAddress]`, `[Phone]`, `[Compare]`) kết hợp `FluentValidation.AspNetCore`.
  - Controller kiểm tra `ModelState.IsValid`, kiểm tra trùng mã nghiệp vụ trong DB (`AnyAsync`) và chặn các giá trị số nằm ngoài ngưỡng bằng `Math.Clamp(...)` cho các API cấu hình.

### 6.4. Xử lý Ngoại lệ, Audit Log & Upload File
- **Exception Handling**: Môi trường non-Development bật `app.UseExceptionHandler("/Home/Error")` và `app.UseHsts()`; tầng Domain định nghĩa các Custom Exception nghiệp vụ; log lỗi tập trung qua `ILogger<T>`.
- **Audit Logging**: Mọi hành động `CREATE`, `UPDATE`, `DELETE` ghi nhận bản ghi vào `audit_logs` gồm `TableName`, `RecordId`, `Action`, `ChangedBy`, `ChangedAt`, `OldValues`/`NewValues` (serialize với `ReferenceHandler.IgnoreCycles`) và `IpAddress`.
- **Upload File / Ảnh an toàn**:
  - Kiểm tra rỗng (`imageFile == null || imageFile.Length == 0`).
  - Lọc đuôi file bằng danh sách cho phép (`AllowedImageExtensions`: `.jpg`, `.jpeg`, `.jfif`, `.png`, `.webp`, `.svg`, `.gif`, `.bmp`) sau khi `ToLowerInvariant()`.
  - Giới hạn dung lượng tối đa (5MB–15MB).
  - Sinh tên file mới an toàn (tránh path traversal từ tên gốc) và lưu vào `wwwroot/images/<feature>/`, trả về đường dẫn tương đối `/images/<feature>/<fileName>`.

### 6.5. Các biện pháp Bảo mật Cốt lõi
- **Chống CSRF**: Toàn bộ form POST và endpoint thay đổi dữ liệu gắn `[ValidateAntiForgeryToken]` + `@Html.AntiForgeryToken()`; các lời gọi `fetch()` truyền header `'RequestVerificationToken'`.
- **Chống SQL Injection**: Sử dụng 100% EF Core LINQ truy vấn tham số hóa; tránh ghép chuỗi SQL động có đầu vào người dùng.
- **Mã hóa Mật khẩu**: `PasswordHasherService` dùng `BCrypt.Net.BCrypt.HashPassword` với `WorkFactor = 12` và chuẩn hóa chuỗi Unicode `NormalizationForm.FormC` trước khi băm/kiểm tra.
- **Chống Open Redirect & XSS**: Kiểm tra `Url.IsLocalUrl(returnUrl)` trước khi điều hướng sau đăng nhập; không chèn chuỗi người dùng vào `innerHTML` (dùng Razor `@Model.Prop` tự động encode hoặc `document.createTextNode` trong JS).

---

## 7. Code mẫu chuẩn (Reference Skeletons)

### 7.1. Model / Entity & Cấu hình DbContext (`SampleEntity`)

#### `<ProjectName>.Domain/Entities/BaseEntity.cs`
```csharp
using System;

namespace <ProjectName>.Domain.Entities
{
    public abstract class BaseEntity
    {
        public Guid Id { get; set; } = Guid.NewGuid();
        public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
        public DateTimeOffset? UpdatedAt { get; set; }
    }
}
```

#### `<ProjectName>.Domain/Entities/SampleEntity.cs`
```csharp
namespace <ProjectName>.Domain.Entities
{
    public class SampleEntity : BaseEntity
    {
        public string Code { get; set; } = string.Empty;
        public string Name { get; set; } = string.Empty;
        public string? Description { get; set; }
        public int DisplayOrder { get; set; }
        public bool IsActive { get; set; } = true;
    }
}
```

#### Cấu hình Fluent API trong `ApplicationDbContext.cs`
```csharp
modelBuilder.Entity<SampleEntity>(entity =>
{
    entity.ToTable("sample_entities");
    entity.HasKey(e => e.Id);
    entity.Property(e => e.Id).HasDefaultValueSql("NEWSEQUENTIALID()");
    entity.Property(e => e.Code).HasMaxLength(50).IsRequired();
    entity.HasIndex(e => e.Code).IsUnique();
    entity.Property(e => e.Name).HasMaxLength(150).IsRequired();
    entity.Property(e => e.Description).HasMaxLength(500);
    entity.Property(e => e.IsActive).HasDefaultValue(true);
    entity.Property(e => e.CreatedAt).HasDefaultValueSql("SYSDATETIMEOFFSET()");
});
```

---

### 7.2. Controller CRUD chuẩn (`SampleEntityController.cs`)
```csharp
using System;
using System.Linq;
using System.Security.Claims;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using <ProjectName>.Application.DTOs;
using <ProjectName>.Domain.Entities;
using <ProjectName>.Domain.Interfaces;
using <ProjectName>.Infrastructure.Data;
using <ProjectName>.Web.Authorization;

namespace <ProjectName>.Web.Controllers
{
    [Authorize]
    [HasPermission("SAMPLE:VIEW")]
    public class SampleEntityController : Controller
    {
        private static readonly JsonSerializerOptions _jsonOptions = new()
        {
            ReferenceHandler = ReferenceHandler.IgnoreCycles,
            WriteIndented = false
        };

        private readonly IUnitOfWork _unitOfWork;
        private readonly ApplicationDbContext _context;

        public SampleEntityController(IUnitOfWork unitOfWork, ApplicationDbContext context)
        {
            _unitOfWork = unitOfWork;
            _context = context;
        }

        // =====================================================================
        // 1. GET: /SampleEntity/Index
        // =====================================================================
        [HttpGet]
        [HasPermission("SAMPLE:VIEW")]
        public async Task<IActionResult> Index(string? searchTerm, string? statusFilter, int page = 1, int pageSize = 10)
        {
            if (page < 1) page = 1;
            if (pageSize < 5) pageSize = 10;

            var query = _context.SampleEntities.AsNoTracking().AsQueryable();

            if (!string.IsNullOrWhiteSpace(searchTerm))
            {
                var term = searchTerm.Trim().ToLower();
                query = query.Where(x => x.Code.ToLower().Contains(term) || x.Name.ToLower().Contains(term));
            }

            if (string.Equals(statusFilter, "ACTIVE", StringComparison.OrdinalIgnoreCase))
                query = query.Where(x => x.IsActive);
            else if (string.Equals(statusFilter, "INACTIVE", StringComparison.OrdinalIgnoreCase))
                query = query.Where(x => !x.IsActive);

            var totalCount = await query.CountAsync();
            var items = await query
                .OrderByDescending(x => x.CreatedAt)
                .Skip((page - 1) * pageSize)
                .Take(pageSize)
                .Select(x => new SampleEntityDto
                {
                    Id = x.Id,
                    Code = x.Code,
                    Name = x.Name,
                    Description = x.Description,
                    IsActive = x.IsActive,
                    CreatedAt = x.CreatedAt
                })
                .ToListAsync();

            var viewModel = new SampleEntityListViewModel
            {
                Items = items,
                PageNumber = page,
                PageSize = pageSize,
                TotalCount = totalCount,
                SearchTerm = searchTerm,
                StatusFilter = statusFilter
            };

            return View(viewModel);
        }

        // =====================================================================
        // 2. GET & POST: /SampleEntity/Create
        // =====================================================================
        [HttpGet]
        [HasPermission("SAMPLE:CREATE")]
        public IActionResult Create() => View(new SampleEntityFormDto());

        [HttpPost]
        [ValidateAntiForgeryToken]
        [HasPermission("SAMPLE:CREATE")]
        public async Task<IActionResult> Create(SampleEntityFormDto model)
        {
            var normalizedCode = model.Code.Trim().ToUpperInvariant();
            if (await _context.SampleEntities.AnyAsync(x => x.Code.ToUpper() == normalizedCode))
            {
                ModelState.AddModelError(nameof(model.Code), "Mã bản ghi đã tồn tại trong hệ thống.");
            }

            if (!ModelState.IsValid) return View(model);

            var entity = new SampleEntity
            {
                Code = normalizedCode,
                Name = model.Name.Trim(),
                Description = model.Description?.Trim(),
                IsActive = model.IsActive
            };

            await _unitOfWork.Repository<SampleEntity>().AddAsync(entity);
            await LogAuditAsync("sample_entities", entity.Id.ToString(), "CREATE", null, JsonSerializer.Serialize(entity, _jsonOptions));
            await _unitOfWork.CommitAsync();

            TempData["SuccessMessage"] = $"Thêm mới '{entity.Name}' thành công!";
            return RedirectToAction(nameof(Index));
        }

        // =====================================================================
        // 3. GET & POST: /SampleEntity/Edit/{id}
        // =====================================================================
        [HttpGet]
        [HasPermission("SAMPLE:EDIT")]
        public async Task<IActionResult> Edit(Guid id)
        {
            var entity = await _unitOfWork.Repository<SampleEntity>().GetByIdAsync(id);
            if (entity == null)
            {
                TempData["ErrorMessage"] = "Không tìm thấy dữ liệu yêu cầu.";
                return RedirectToAction(nameof(Index));
            }

            return View(new SampleEntityFormDto
            {
                Id = entity.Id,
                Code = entity.Code,
                Name = entity.Name,
                Description = entity.Description,
                IsActive = entity.IsActive
            });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        [HasPermission("SAMPLE:EDIT")]
        public async Task<IActionResult> Edit(SampleEntityFormDto model)
        {
            if (!ModelState.IsValid) return View(model);

            var entity = await _unitOfWork.Repository<SampleEntity>().GetByIdAsync(model.Id);
            if (entity == null)
            {
                TempData["ErrorMessage"] = "Không tìm thấy dữ liệu cần cập nhật.";
                return RedirectToAction(nameof(Index));
            }

            var oldValues = JsonSerializer.Serialize(entity, _jsonOptions);
            entity.Code = model.Code.Trim().ToUpperInvariant();
            entity.Name = model.Name.Trim();
            entity.Description = model.Description?.Trim();
            entity.IsActive = model.IsActive;

            _unitOfWork.Repository<SampleEntity>().Update(entity);
            await LogAuditAsync("sample_entities", entity.Id.ToString(), "UPDATE", oldValues, JsonSerializer.Serialize(entity, _jsonOptions));
            await _unitOfWork.CommitAsync();

            TempData["SuccessMessage"] = $"Cập nhật '{entity.Name}' thành công!";
            return RedirectToAction(nameof(Index));
        }

        // =====================================================================
        // 4. POST: /SampleEntity/Delete/{id} (Soft Delete JSON)
        // =====================================================================
        [HttpPost]
        [ValidateAntiForgeryToken]
        [HasPermission("SAMPLE:DELETE")]
        public async Task<IActionResult> Delete(Guid id)
        {
            var entity = await _unitOfWork.Repository<SampleEntity>().GetByIdAsync(id);
            if (entity == null)
            {
                return NotFound(new { success = false, message = "Không tìm thấy bản ghi." });
            }

            entity.IsActive = false;
            _unitOfWork.Repository<SampleEntity>().Update(entity);
            await LogAuditAsync("sample_entities", entity.Id.ToString(), "DELETE", null, JsonSerializer.Serialize(new { IsActive = false }));
            await _unitOfWork.CommitAsync();

            return Json(new { success = true, message = $"Đã ngừng kích hoạt '{entity.Name}'." });
        }

        private async Task LogAuditAsync(string table, string recordId, string action, string? oldVal, string? newVal)
        {
            var userIdStr = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
            Guid? userId = Guid.TryParse(userIdStr, out var g) ? g : null;

            await _unitOfWork.Repository<AuditLog>().AddAsync(new AuditLog
            {
                TableName = table,
                RecordId = recordId,
                Action = action,
                ChangedBy = userId,
                ChangedAt = DateTimeOffset.UtcNow,
                OldValues = oldVal,
                NewValues = newVal,
                IpAddress = HttpContext.Connection.RemoteIpAddress?.ToString()
            });
        }
    }
}
```

---

### 7.3. List View chuẩn (`Views/SampleEntity/Index.cshtml`)
```cshtml
@model <ProjectName>.Application.DTOs.SampleEntityListViewModel
@{
    ViewData["Title"] = "Quản lý danh mục mẫu";
    Layout = "_AdminLayout";
}

<div class="d-flex justify-content-between align-items-center mb-4">
    <div>
        <h4 class="mb-1 text-dark fw-bold">
            <i class="bi bi-grid-fill me-2 text-primary"></i>Danh sách đối tượng mẫu
        </h4>
        <p class="text-muted small mb-0">Quản lý thông tin, tìm kiếm, lọc trạng thái và thao tác nhanh</p>
    </div>
    <div class="d-flex gap-2">
        <a asp-action="Create" class="btn btn-primary shadow-sm">
            <i class="bi bi-plus-circle me-1"></i>Thêm mới
        </a>
    </div>
</div>

<!-- Bộ lọc tìm kiếm -->
<div class="card border-0 shadow-sm rounded-3 mb-4">
    <div class="card-body p-3">
        <form method="get" asp-action="Index">
            <div class="row g-2 align-items-center">
                <div class="col-md-6">
                    <div class="input-group">
                        <span class="input-group-text bg-white border-end-0 text-muted"><i class="bi bi-search"></i></span>
                        <input type="text" name="searchTerm" class="form-control border-start-0"
                               placeholder="Tìm theo mã hoặc tên..." value="@Model.SearchTerm" />
                    </div>
                </div>
                <div class="col-md-3">
                    <select name="statusFilter" class="form-select" onchange="this.form.submit()">
                        <option value="">-- Tất cả trạng thái --</option>
                        <option value="ACTIVE" selected="@(Model.StatusFilter == "ACTIVE")">Đang hoạt động</option>
                        <option value="INACTIVE" selected="@(Model.StatusFilter == "INACTIVE")">Ngừng hoạt động</option>
                    </select>
                </div>
                <div class="col-md-3 d-flex gap-2">
                    <button type="submit" class="btn btn-primary flex-fill">
                        <i class="bi bi-funnel me-1"></i>Lọc
                    </button>
                    <a asp-action="Index" class="btn btn-outline-secondary" title="Đặt lại">
                        <i class="bi bi-arrow-counterclockwise"></i>
                    </a>
                </div>
            </div>
        </form>
    </div>
</div>

<!-- Bảng dữ liệu -->
<div class="card border-0 shadow-sm rounded-3">
    <div class="card-body p-0">
        <div class="table-responsive">
            <table class="table table-hover align-middle mb-0">
                <thead class="table-light">
                    <tr>
                        <th class="ps-3" style="width: 140px;">Mã</th>
                        <th style="min-width: 220px;">Tên hiển thị</th>
                        <th>Mô tả</th>
                        <th class="text-center" style="width: 140px;">Trạng thái</th>
                        <th class="text-center pe-3" style="width: 120px;">Thao tác</th>
                    </tr>
                </thead>
                <tbody>
                    @if (Model.Items.Count == 0)
                    {
                        <tr>
                            <td colspan="5" class="text-center py-5 text-muted">
                                <i class="bi bi-inbox fs-1 d-block mb-2 text-secondary opacity-50"></i>
                                Không tìm thấy dữ liệu phù hợp
                            </td>
                        </tr>
                    }
                    else
                    {
                        @foreach (var item in Model.Items)
                        {
                            <tr id="row-@item.Id">
                                <td class="ps-3">
                                    <span class="badge bg-light text-dark border font-monospace">@item.Code</span>
                                </td>
                                <td><strong class="text-dark">@item.Name</strong></td>
                                <td><small class="text-muted">@(string.IsNullOrEmpty(item.Description) ? "—" : item.Description)</small></td>
                                <td class="text-center">
                                    <span class="badge @(item.IsActive ? "bg-success" : "bg-secondary")" id="badge-@item.Id">
                                        @(item.IsActive ? "Đang hoạt động" : "Ngừng hoạt động")
                                    </span>
                                </td>
                                <td class="text-center pe-3">
                                    <div class="btn-group btn-group-sm">
                                        <a asp-action="Edit" asp-route-id="@item.Id" class="btn btn-outline-primary" title="Chỉnh sửa">
                                            <i class="bi bi-pencil"></i>
                                        </a>
                                        @if (item.IsActive)
                                        {
                                            <button type="button" class="btn btn-outline-danger" title="Ngừng kích hoạt"
                                                    onclick="deactivateSample('@item.Id', '@item.Name')">
                                                <i class="bi bi-trash"></i>
                                            </button>
                                        }
                                    </div>
                                </td>
                            </tr>
                        }
                    }
                </tbody>
            </table>
        </div>
    </div>

    @if (Model.TotalPages > 1)
    {
        <div class="card-footer bg-white border-0 py-3 d-flex justify-content-between align-items-center">
            <span class="text-muted small">
                Trang @Model.PageNumber / @Model.TotalPages (Tổng @Model.TotalCount bản ghi)
            </span>
            <nav>
                <ul class="pagination pagination-sm mb-0">
                    <li class="page-item @(!Model.HasPreviousPage ? "disabled" : "")">
                        <a class="page-link" asp-action="Index" asp-route-page="@(Model.PageNumber - 1)"
                           asp-route-searchTerm="@Model.SearchTerm" asp-route-statusFilter="@Model.StatusFilter">
                            <i class="bi bi-chevron-left"></i>
                        </a>
                    </li>
                    @for (int p = 1; p <= Model.TotalPages; p++)
                    {
                        <li class="page-item @(p == Model.PageNumber ? "active" : "")">
                            <a class="page-link" asp-action="Index" asp-route-page="@p"
                               asp-route-searchTerm="@Model.SearchTerm" asp-route-statusFilter="@Model.StatusFilter">@p</a>
                        </li>
                    }
                    <li class="page-item @(!Model.HasNextPage ? "disabled" : "")">
                        <a class="page-link" asp-action="Index" asp-route-page="@(Model.PageNumber + 1)"
                           asp-route-searchTerm="@Model.SearchTerm" asp-route-statusFilter="@Model.StatusFilter">
                            <i class="bi bi-chevron-right"></i>
                        </a>
                    </li>
                </ul>
            </nav>
        </div>
    }
</div>

<form id="antiForgeryForm">
    @Html.AntiForgeryToken()
</form>

@section Scripts {
<script>
    async function deactivateSample(id, name) {
        if (!confirm(`Bạn có chắc muốn ngừng kích hoạt '${name}' không?`)) return;

        const token = document.querySelector('#antiForgeryForm input[name="__RequestVerificationToken"]').value;
        try {
            const res = await fetch(`/SampleEntity/Delete/${id}`, {
                method: 'POST',
                headers: { 'RequestVerificationToken': token }
            });
            const data = await res.json();
            if (data.success) {
                const badge = document.getElementById(`badge-${id}`);
                if (badge) {
                    badge.className = 'badge bg-secondary';
                    badge.textContent = 'Ngừng hoạt động';
                }
                showToast(data.message, 'success');
            } else {
                showToast(data.message || 'Không thể xử lý yêu cầu.', 'danger');
            }
        } catch {
            showToast('Lỗi kết nối tới máy chủ.', 'danger');
        }
    }
</script>
}
```

---

## 8. Checklist Khởi tạo Dự án Mới

1. **Khởi tạo Solution và 4 Project Clean Architecture**:
   ```powershell
   dotnet new sln -n <ProjectName>
   dotnet new classlib -n <ProjectName>.Domain -f net8.0
   dotnet new classlib -n <ProjectName>.Application -f net8.0
   dotnet new classlib -n <ProjectName>.Infrastructure -f net8.0
   dotnet new mvc -n <ProjectName>.Web -f net8.0

   dotnet sln add <ProjectName>.Domain <ProjectName>.Application <ProjectName>.Infrastructure <ProjectName>.Web
   dotnet add <ProjectName>.Application reference <ProjectName>.Domain
   dotnet add <ProjectName>.Infrastructure reference <ProjectName>.Domain <ProjectName>.Application
   dotnet add <ProjectName>.Web reference <ProjectName>.Application <ProjectName>.Infrastructure
   ```

2. **Cài đặt các gói NuGet chuẩn**:
   ```powershell
   dotnet add <ProjectName>.Application package FluentValidation.AspNetCore --version 11.3.0
   dotnet add <ProjectName>.Infrastructure package Microsoft.EntityFrameworkCore.SqlServer --version 8.0.8
   dotnet add <ProjectName>.Infrastructure package EFCore.NamingConventions --version 8.0.3
   dotnet add <ProjectName>.Infrastructure package BCrypt.Net-Next --version 4.0.3
   dotnet add <ProjectName>.Web package Microsoft.EntityFrameworkCore.Design --version 8.0.8
   dotnet add <ProjectName>.Web package Microsoft.EntityFrameworkCore.Tools --version 8.0.8
   ```

3. **Dựng hạ tầng cốt lõi (Boilerplate)**:
   - Tạo `BaseEntity`, `IRepository<T>`, `IUnitOfWork` ở `Domain`.
   - Tạo `PermissionCodes`, `IPermissionService`, `IPasswordHasherService`, `LoginRequestDto` ở `Application`.
   - Tạo `ApplicationDbContext` (bật `SplitQuery` + `UseSnakeCaseNamingConvention()` + tự động set `UpdatedAt`), `Repository<T>`, `UnitOfWork`, `PasswordHasherService`, `PermissionService`, `DataSeeder` ở `Infrastructure`.
   - Tạo `HasPermissionAttribute`, `PermissionPolicyProvider`, `PermissionAuthorizationHandler`, `CookieSessionValidator` và `AdminSidebarViewComponent` ở `Web`.

4. **Cấu hình `appsettings.json` & `Program.cs`**:
   - Khai báo `ConnectionStrings:DefaultConnection` với thông số SQL Server của dự án mới.
   - Đăng ký DI, `AddDistributedMemoryCache`, `AddSession`, `AddAuthentication` (Cookie + `CookieSessionValidator`), `AddControllersWithViews`, cấu hình thứ tự Middleware (`Routing -> Session -> Authentication -> Authorization`) và gọi `DataSeeder.SeedAsync(...)` khi khởi động.

5. **Sao chép Design System & Layouts**:
   - Đảm bảo `wwwroot/lib/` có Bootstrap `5.1.0`, jQuery `3.6.0`, `jquery-validation`, `jquery-validation-unobtrusive`.
   - Copy hệ thống token màu, typography, button pill, elevation & motion từ `wwwroot/css/site.css` (đổi tiền tố token theo tên dự án mới).
   - Tạo `_LayoutClient.cshtml`, `_AdminLayout.cshtml` (gồm Bootstrap Icons CDN `1.11.3`, Chart.js CDN, `#liveToast` + `showToast()`), `_ValidationScriptsPartial.cshtml`, và `Views/Account/Login.cshtml`.

6. **Tạo Migration đầu tiên & Cập nhật CSDL**:
   ```powershell
   dotnet ef migrations add InitialCreate --project <ProjectName>.Infrastructure --startup-project <ProjectName>.Web
   dotnet ef database update --project <ProjectName>.Infrastructure --startup-project <ProjectName>.Web
   ```

7. **Chạy "Hello World" & Kiểm thử xác nhận**:
   - Chạy `dotnet run --project <ProjectName>.Web` và mở `https://localhost:7079`.
   - Kiểm tra kết nối SQL Server thành công và dữ liệu seed (Role + Admin mặc định) đã được tạo.
   - Kiểm tra đăng nhập tại `/Account/Login`, kiểm tra `CookieSessionValidator` từ chối khi tài khoản bị set `IsActive = false`, và kiểm tra `[HasPermission(...)]` chặn truy cập trái phép sang `/Account/AccessDenied`.
   - Tạo thử một module `SampleEntity` CRUD theo Skeleton mục 7 và xác nhận hiển thị đúng Layout, phân trang và thông báo Toast.

---

> **Ghi chú về `.agent/rules`:** Dự án hiện tại **không có** thư mục `.agent/rules` hoặc file cấu hình rule riêng cho AI Agent ở thư mục gốc. Khi khởi tạo dự án mới, bạn nên tạo mới thư mục `.agent/rules/` và thêm file quy chuẩn (ví dụ `project-standards.md`) tham chiếu tới `PROJECT_BLUEPRINT.md` này để tự động duy trì nhất quán kiến trúc, quy ước đặt tên và Design System.
