# BỘ PROMPT PHÂN TÁCH ĐỘC LẬP: QUẢN TRỊ VIÊN HỆ THỐNG (ADMIN) VS DƯỢC SĨ QUẦY THUỐC (PHARMACIST)
## Hệ Thống Nhà Thuốc Chuẩn GPP OmniPharmacy (.NET 8 MVC, Clean Architecture, SQL Server)

---

## I. PHÂN TÍCH KIẾN TRÚC & NGUYÊN TẮC BẢO MẬT DƯỢC PHẨM GPP

### 1. Bản Chất và Ranh Giới Giữa Hai Vai Trò
Trong các hệ thống phần mềm quản lý Nhà thuốc đạt chuẩn **GPP (Good Pharmacy Practice)** và tuân thủ các quy định bảo mật dữ liệu y tế (HIPAA / Thông tư Bộ Y Tế):

| Đặc Điểm | Người Quản Trị Hệ Thống (System Admin)<br>*(Ví dụ: Hoàng Mai Hương)* | Dược Sĩ Chuyên Môn / Người Bán Hàng (Pharmacist)<br>*(Ví dụ: Vương Văn Tường)* |
| :--- | :--- | :--- |
| **Bản chất vai trò** | Chuyên viên CNTT / Kỹ thuật viên hạ tầng, xây dựng và duy trì sự ổn định của nền tảng website. | Chuyên gia y tế có Chứng chỉ hành nghề Dược, chịu trách nhiệm pháp lý cao nhất về kinh doanh thuốc và an toàn người bệnh. |
| **Trọng tâm công việc** | Vận hành máy chủ, tài khoản người dùng, phân quyền RBAC, CMS giao diện, cấu hình hệ thống, bảo mật IT, sao lưu CSDL. | Bán thuốc tại quầy POS, thẩm định đơn thuốc bác sĩ (Rx), quản lý kho lô hạn FEFO, tư vấn dị ứng & tương tác thuốc (DDI), quản lý dòng tiền quầy. |
| **Quyền xem dữ liệu kinh doanh & bệnh án** | **TUYỆT ĐỐI KHÔNG ĐƯỢC XEM (Zero-Knowledge):** Không xem doanh thu két, đơn hàng, toa thuốc riêng tư, tiền sử dị ứng bệnh nhân, báo cáo lãi lỗ P&L, công nợ. | **TOÀN QUYỀN TRUY CẬP:** Xem và thao tác toàn bộ dữ liệu quầy thuốc, doanh thu bán hàng, lợi nhuận, công nợ nhà cung cấp, hồ sơ CRM bệnh nhân. |
| **Quyền can thiệp hạ tầng CNTT** | **TOÀN QUYỀN QUẢN TRỊ:** Quản lý người dùng, phân quyền, cấu hình hệ thống, nhật ký kiểm toán (Audit Trail), quản lý cây menu, Media CSDL. | **KHÔNG ĐƯỢC TRUY CẬP:** Bị chặn hoàn toàn khỏi các phân hệ cấu hình hệ thống, ma trận phân quyền, nhật ký kiểm toán hệ thống. |
| **Dashboard chỉ định** | **Admin IT Health Dashboard (`/Admin/Dashboard`):** Giám sát người dùng, sức khỏe hệ thống, bảo mật, nhật ký thay đổi. | **Pharmacist Dashboard (`/Report/Dashboard`):** Doanh thu hôm nay, đơn hàng mới, cảnh báo hạn dùng FEFO, cảnh báo tương tác DDI. |

---

## II. MA TRẬN PHÂN CHIA 28 ĐẦU MỤC MENU THEO VAI TRÒ

| STT | Tên Đầu Mục Menu | URL Định Tuyến | Phân Vùng Quyền Hạn | Mã Quyền RBAC Yêu Cầu |
| :---: | :--- | :--- | :---: | :--- |
| **A** | **PHÂN HỆ DƯỢC SĨ QUẦY THUỐC (STOREFRONT & CLINICAL OPERATIONS)** | | | |
| 1 | Bảng Điều Khiển Quầy Thuốc | `/Report/Dashboard` | **Chỉ Dược sĩ / Thu ngân** | `REPORT:VIEW` |
| 2 | Quầy Thu Ngân (POS) | `/POS` | **Chỉ Dược sĩ / Thu ngân** | `ORDER:CREATE` |
| 3 | Quản Lý Đơn Hàng | `/Order` | **Chỉ Dược sĩ / Bán lẻ** | `ORDER:VIEW` |
| 4 | Toa Thuốc Bác Sĩ (Rx) | `/PrescriptionAdmin` | **Chỉ Dược sĩ chuyên môn** | `PRESCRIPTION:VIEW` |
| 5 | Khách Hàng (CRM) & Bệnh Án | `/CrmAdmin` | **Chỉ Dược sĩ chuyên môn** | `CRM:VIEW` |
| 6 | Thành Viên & Loyalty | `/LoyaltyAdmin` | **Chỉ Dược sĩ / Thu ngân** | `LOYALTY:VIEW` |
| 7 | Khuyến Mãi & Voucher | `/PromotionAdmin` | **Chỉ Dược sĩ / Bán lẻ** | `PROMOTION:VIEW` |
| 8 | Kho & Hạn Lô FEFO | `/BatchAdmin` | **Chỉ Dược sĩ chuyên môn** | `BATCH:VIEW` |
| 9 | Hộp Thư Giao Ca Dược Sĩ | `/InternalMailAdmin` | **Chỉ Dược sĩ chuyên môn** | `INTERNAL_MAIL:VIEW` |
| 10 | Trung Tâm Thông Báo [Live] | `/NotificationAdmin` | **Chỉ Dược sĩ chuyên môn** | `NOTIFICATION:VIEW` |
| 11 | AI Cảnh Báo Tương Tác [AI] | `/DrugAlertAdmin` | **Chỉ Dược sĩ chuyên môn** | `DDI:VIEW` |
| 12 | Danh Mục Sản Phẩm Dược Phẩm | `/Medicine` | **Chỉ Dược sĩ chuyên môn** | `MEDICINE:VIEW` |
| 13 | Thuộc Tính & AI Advisor | `/AiAdvisorAdmin` | **Chỉ Dược sĩ chuyên môn** | `AI_ADVISOR:VIEW` |
| 14 | Báo Cáo Lãi Lỗ (P&L) | `/FinanceAdmin/ProfitLoss` | **Chỉ Dược sĩ trưởng** | `FINANCE:PROFIT_LOSS` |
| 15 | Sổ Cái Thu Chi Quầy | `/FinanceAdmin/Ledger` | **Chỉ Dược sĩ / Thu ngân** | `FINANCE:LEDGER` |
| 16 | Công Nợ Nhà Cung Cấp Dược | `/FinanceAdmin/SupplierDebt`| **Chỉ Dược sĩ chuyên môn** | `FINANCE:SUPPLIER_DEBT` |
| 17 | Đối Soát Vận Chuyển COD | `/FinanceAdmin/CodReconciliation` | **Chỉ Dược sĩ / Bán lẻ** | `FINANCE:COD` |
| **B** | **PHÂN HỆ QUẢN TRỊ VIÊN HỆ THỐNG (SYSTEM & IT PLATFORM ADMIN)** | | | |
| 18 | Tổng Quan Sức Khỏe Hệ Thống | `/Admin/Dashboard` | **Chỉ Quản trị viên (Admin)** | `SYSTEM:DASHBOARD` |
| 19 | Quản Lý Tài Khoản Nhân Sự | `/UserAdmin` | **Chỉ Quản trị viên (Admin)** | `USER:VIEW` |
| 20 | Ma Trận Phân Quyền (RBAC) | `/RbacAdmin` | **Chỉ Quản trị viên (Admin)** | `RBAC:MANAGE` |
| 21 | Cây Menu Điều Hướng | `/MenuAdmin` | **Chỉ Quản trị viên (Admin)** | `MENU:VIEW` |
| 22 | Thư Viện Media CSDL | `/MediaAdmin` | **Chỉ Quản trị viên (Admin)** | `MEDIA:VIEW` |
| 23 | Banner Quảng Cáo Trang Chủ | `/BannerAdmin` | **Chỉ Quản trị viên (Admin)** | `BANNER:VIEW` |
| 24 | Bài Viết & Cẩm Nang Sức Khỏe | `/ArticleAdmin` | **Chỉ Quản trị viên (Admin)** | `ARTICLE:VIEW` |
| 25 | Bố Cục Trang Chủ (Layout) | `/LayoutAdmin` | **Chỉ Quản trị viên (Admin)** | `LAYOUT:VIEW` |
| 26 | Tùy Biến Giao Diện Theme & Màu | `/ThemeAdmin` | **Chỉ Quản trị viên (Admin)** | `THEME:VIEW` |
| 27 | Đánh Giá Khách Hàng | `/ReviewAdmin` | **Chỉ Quản trị viên (Admin)** | `REVIEW:VIEW` |
| 28 | Giám Sát Hội Thoại Chat AI | `/AiChatAdmin` | **Chỉ Quản trị viên (Admin)** | `AI_CHAT:VIEW` |
| 29 | Cài Đặt Hệ Thống GPP | `/SettingsAdmin` | **Chỉ Quản trị viên (Admin)** | `SETTINGS:MANAGE` |
| 30 | Nhật Ký Kiểm Toán (Audit Trail) | `/AuditLogAdmin` | **Chỉ Quản trị viên (Admin)** | `AUDIT:VIEW` |

---

# BỘ PROMPT THEO TỪNG PHIÊN CHI TIẾT (DÀNH CHO AI THỰC THI)

```markdown
================================================================================
📌 PROMPT PHIÊN 1: TÁI CẤU TRÚC MENU SIDEBAR ĐỘNG & BỘ LỌC RBAC THEO VAI TRÒ
================================================================================

Đóng vai trò là Senior .NET Full-Stack Architect & Security Specialist.
Dự án: OmniPharmacy (.NET 8 MVC, Clean Architecture, SQL Server).

BỐI CẢNH VÀ MỤC TIÊU:
Hiện tại, cả Quản trị viên hệ thống (Admin - Hoàng Mai Hương) và Dược sĩ chuyên môn (Pharmacist - Vương Văn Tường) đều nhìn thấy chung toàn bộ 28 mục trên thanh Sidebar do các bản ghi menu_items đang để `RequiredPermission = null`.
Theo nguyên tắc bảo mật Nhà thuốc chuẩn GPP:
- Quản trị viên hệ thống chỉ là người tạo nền tảng IT, KHÔNG được nhìn thấy các mục bán hàng, tiền két, đơn thuốc, CRM và báo cáo lãi lỗ.
- Dược sĩ là người vận hành quầy thuốc, TOÀN QUYỀN xem các đầu mục bán hàng quầy thuốc nhưng KHÔNG được truy cập cấu hình hệ thống và phân quyền IT.

NHIỆM VỤ CẦN THỰC HIỆN TRONG PHIÊN 1:

1. CẬP NHẬT DATABASE SEEDER (DataSeeder.cs):
   - Cập nhật hàm `SeedAdminSidebarAsync`: Gán chính xác giá trị `RequiredPermission` cho từng mục trong 28 menu items theo đúng bảng Ma Trận Phân Quyền.
   - Các mục thuộc nghiệp vụ Dược sĩ: Gán mã quyền tương ứng (`REPORT:VIEW`, `ORDER:CREATE`, `ORDER:VIEW`, `BATCH:VIEW`, `CRM:VIEW`, `FINANCE:VIEW`, `MEDICINE:VIEW`, v.v.).
   - Các mục thuộc nghiệp vụ Quản trị hệ thống: Gán mã quyền hệ thống (`USER:VIEW`, `RBAC:MANAGE`, `MENU:VIEW`, `MEDIA:VIEW`, `BANNER:VIEW`, `SETTINGS:MANAGE`, `AUDIT:VIEW`, `ARTICLE:VIEW`).
   - Đảm bảo trong hàm `SeedRolesAndPermissionsAsync`:
     + Role `ADMIN`: Chỉ được cấp các quyền hệ thống (USER, RBAC, MENU, MEDIA, BANNER, SETTINGS, AUDIT, ARTICLE, THEME, LAYOUT). Tuyệt đối KHÔNG cấp quyền bán hàng (ORDER, POS, FINANCE, BATCH, CRM, PRESCRIPTION, DDI).
     + Role `PHARMACIST`: Được cấp toàn bộ quyền nghiệp vụ quầy thuốc (ORDER, MEDICINE, BATCH, CRM, LOYALTY, FINANCE, REPORT, PRESCRIPTION, DDI, INTERNAL_MAIL). Tuyệt đối KHÔNG cấp quyền IT (RBAC, SETTINGS, AUDIT, MENU, USER).

2. CẬP NHẬT CƠ CHẾ MENU DYNAMIC PRUNING (MenuService.cs & AdminSidebarViewComponent.cs):
   - Đảm bảo hàm `PruneByPermission` loại bỏ triệt để các mục menu mà User hiện tại không sở hữu quyền tương ứng trong bảng `role_permissions`.
   - Nếu toàn bộ các mục con của một Nhóm bị ẩn, thì Nhóm cha (Header nhóm) phải tự động ẩn đi để giao diện hoàn toàn sạch đẹp và chuyên nghiệp.
   - Header thương hiệu ở đầu Sidebar hiển thị đúng ngữ cảnh:
     + Nếu là Admin: "OMNIPHARMACY - SYSTEM CONTROL PANEL"
     + Nếu là Dược sĩ: "OMNIPHARMACY - GPP PHARMACY SUITE"

3. TIÊU CHÍ NGHIỆM THU PHIÊN 1:
   - Đăng nhập tài khoản `admin` (Hoàng Mai Hương): Sidebar chỉ hiển thị tối đa 10 mục IT/CMS, không hề xuất hiện POS, Đơn hàng, Kho FEFO, Khách hàng CRM, Báo cáo Lãi Lỗ.
   - Đăng nhập tài khoản `pharmacist` (Vương Văn Tường): Sidebar hiển thị đầy đủ các mục Quầy thuốc, Đơn hàng, Lô FEFO, Lãi lỗ P&L, Sổ cái, Cảnh báo DDI; hoàn toàn ẩn Cài đặt hệ thống, Ma trận phân quyền, Nhật ký kiểm toán.
   - Dự án biên dịch không lỗi (`dotnet build`).
```

```markdown
================================================================================
📌 PROMPT PHIÊN 2: KHÓA CHẶT CONTROLLER BACKEND & TRANG ACCESS DENIED 403
================================================================================

Tiếp tục dự án OmniPharmacy (.NET 8, Clean Architecture).
Mục tiêu phiên 2: Đảm bảo tính toàn vẹn bảo mật (Security Enforcement) ở tầng Controller và Middleware, ngăn chặn tuyệt đối việc người dùng gõ trực tiếp URL trên trình duyệt để truy cập trái phép.

NHIỆM VỤ CẦN THỰC HIỆN TRONG PHIÊN 2:

1. KHÓA CHẶT CÁC CONTROLLER NGHIỆP VỤ BÁN THUỐC (CHỈ DÀNH CHO DƯỢC SĨ / THU NGÂN):
   - Bổ sung Attribute xác thực quyền hạn chuyên sâu trên đầu Controller hoặc Action:
     + `POSController.cs`: `[Authorize(Roles = "PHARMACIST,CASHIER")]` hoặc `[HasPermission("ORDER:CREATE")]`
     + `OrderController.cs`: `[Authorize(Roles = "PHARMACIST,CASHIER")]` hoặc `[HasPermission("ORDER:VIEW")]`
     + `PrescriptionAdminController.cs`: `[Authorize(Roles = "PHARMACIST")]` hoặc `[HasPermission("PRESCRIPTION:VIEW")]`
     + `CrmAdminController.cs`: `[Authorize(Roles = "PHARMACIST")]` hoặc `[HasPermission("CRM:VIEW")]`
     + `LoyaltyAdminController.cs`: `[Authorize(Roles = "PHARMACIST,CASHIER")]` hoặc `[HasPermission("LOYALTY:VIEW")]`
     + `BatchAdminController.cs`: `[Authorize(Roles = "PHARMACIST")]` hoặc `[HasPermission("BATCH:VIEW")]`
     + `DrugAlertAdminController.cs`: `[Authorize(Roles = "PHARMACIST")]` hoặc `[HasPermission("DDI:VIEW")]`
     + `InternalMailAdminController.cs`: `[Authorize(Roles = "PHARMACIST")]` hoặc `[HasPermission("INTERNAL_MAIL:VIEW")]`
     + `FinanceAdminController.cs`: `[Authorize(Roles = "PHARMACIST")]` hoặc `[HasPermission("FINANCE:VIEW")]`
     + `ReportController.cs`: `[Authorize(Roles = "PHARMACIST")]` hoặc `[HasPermission("REPORT:VIEW")]`
   - *Quy tắc bất biến*: Nếu Admin truy cập vào bất kỳ URL nào ở trên, hệ thống phải từ chối truy cập ngay lập tức.

2. KHÓA CHẶT CÁC CONTROLLER QUẢN TRỊ KỸ THUẬT (CHỈ DÀNH CHO QUẢN TRỊ VIÊN HỆ THỐNG):
   - Đảm bảo các Controller sau chỉ cho phép Role `ADMIN`:
     + `RbacAdminController.cs`: `[Authorize(Roles = "ADMIN")]` hoặc `[HasPermission("RBAC:MANAGE")]`
     + `SettingsAdminController.cs`: `[Authorize(Roles = "ADMIN")]` hoặc `[HasPermission("SETTINGS:MANAGE")]`
     + `AuditLogAdminController.cs`: `[Authorize(Roles = "ADMIN")]` hoặc `[HasPermission("AUDIT:VIEW")]`
     + `MenuAdminController.cs`: `[Authorize(Roles = "ADMIN")]` hoặc `[HasPermission("MENU:VIEW")]`
     + `UserAdminController.cs`: `[Authorize(Roles = "ADMIN")]` hoặc `[HasPermission("USER:VIEW")]`
     + `MediaAdminController.cs`, `BannerAdminController.cs`, `ThemeAdminController.cs`, `LayoutAdminController.cs`.

3. XÂY DỰNG GIAO DIỆN TRANG TỪ CHỐI TRUY CẬP CHUẨN GPP (Views/Account/AccessDenied.cshtml):
   - Giao diện thân thiện, hiện đại với icon khiên bảo mật (`bi-shield-x`), thông điệp rõ ràng theo ngữ cảnh:
     + *"Khu Vực Hạn Chế Quyền Truy Cập"*
     + Nêu rõ lý do chuẩn mực: *"Hệ thống OmniPharmacy tuân thủ nguyên tắc Tách biệt nhiệm vụ (Separation of Duties - GPP). Quản trị viên hệ thống chỉ quản lý hạ tầng CNTT và không có quyền truy cập dữ liệu kinh doanh/toa thuốc riêng tư. Ngược lại, Dược sĩ chuyên môn không có quyền can thiệp cấu hình hệ sinh thái kỹ thuật."*
     + Nút điều hướng thông minh: Tự động phát hiện vai trò của tài khoản đang đăng nhập để hiển thị nút "Quay lại Bảng điều khiển phù hợp" (Nếu là Pharmacist thì quay về `/Report/Dashboard`, nếu là Admin thì quay về `/Admin/Dashboard`).

4. TIÊU CHÍ NGHIỆM THU PHIÊN 2:
   - Dùng tài khoản `admin` gõ URL `/POS` hoặc `/FinanceAdmin/ProfitLoss` -> Chặn ngay lập tức và hiển thị trang Access Denied giải thích nguyên tắc GPP.
   - Dùng tài khoản `pharmacist` gõ URL `/RbacAdmin` hoặc `/SettingsAdmin` -> Chặn ngay lập tức và hiển thị trang Access Denied.
```

```markdown
================================================================================
📌 PROMPT PHIÊN 3: THIẾT KẾ 2 BẢNG ĐIỀU KHIỂN CHUYÊN BIỆT (ADMIN VS PHARMACIST)
================================================================================

Tiếp tục dự án OmniPharmacy (.NET 8, Clean Architecture).
Mục tiêu phiên 3: Tách biệt hoàn toàn trải nghiệm Dashboard khi đăng nhập của 2 đối tượng người dùng: Admin (Quản trị hạ tầng) và Dược sĩ (Điều hành quầy thuốc).

NHIỆM VỤ CẦN THỰC HIỆN TRONG PHIÊN 3:

1. NÂNG CẤP BẢNG ĐIỀU KHIỂN DƯỢC SĨ (/Report/Dashboard - Dành cho Dược sĩ Vương Văn Tường):
   - Đây là Dashboard chính của Dược sĩ khi đăng nhập vào hệ thống:
   - Thẻ KPI thời gian thực:
     + Doanh Thu Hôm Nay (VND) - Cập nhật tức thời từ đơn POS và đơn Web thành công.
     + Đơn Hàng Hôm Nay - Số lượng đơn thuốc đã bán trong ngày.
     + Thuốc Sắp Hết Hạn FEFO - Số lô thuốc có hạn dùng dưới 30 ngày cần thanh lý/đổi trả.
     + Đơn Thuốc Bác Sĩ Chờ Duyệt - Số toa thuốc bệnh nhân tải lên qua web cần dược sĩ kiểm tra.
   - Biểu đồ doanh thu 7 ngày gần nhất (sử dụng Chart.js mượt mà).
   - Thao tác nhanh (Quick Actions): Bán hàng POS, Thêm thuốc mới, Kiểm kê kho FEFO, Tra cứu tương tác thuốc DDI.
   - Bảng 5 đơn hàng phát sinh gần nhất tại quầy và online.

2. XÂY DỰNG MỚI BẢNG ĐIỀU KHIỂN HẠ TẦNG IT (/Admin/Dashboard - Dành cho Admin Hoàng Mai Hương):
   - Controller: `AdminController.cs` (Action `Dashboard`).
   - Yêu cầu tuyệt đối: KHÔNG hiển thị doanh thu, KHÔNG hiển thị số tiền quầy thuốc, KHÔNG hiển thị đơn hàng bệnh nhân.
   - Nội dung chuyên sâu về Sức Khỏe & Vận Hành Hệ Thống IT (System & Platform Operations):
     + KPI 1: Tổng Số Tài Khoản Nhân Sự & Phân bổ vai trò (Admin, Dược sĩ, Thu ngân, Khách hàng).
     + KPI 2: Trạng Thái Kết Nối Máy Chủ CSDL (SQL Server connection status: Healthy - Ổn định, Độ trễ ping).
     + KPI 3: Dung Lượng Lưu Trữ Media & Tệp Đính Kèm (Tổng số file ảnh thuốc, toa thuốc, banner đã lưu trong hệ thống).
     + KPI 4: Cảnh Báo An Ninh & Phiên Đăng Nhập Hoạt Động (Active user sessions trong 24 giờ qua).
   - Biểu đồ phân bổ vai trò tài khoản trong hệ sinh thái (Pie / Doughnut Chart).
   - Bảng 10 thao tác hệ thống mới nhất trích xuất từ bảng `audit_logs` (Gồm: Thời gian, Người thao tác, Hành động, IP truy cập, Trạng thái thành công).
   - Phím tắt quản trị kỹ thuật: Quản lý người dùng, Ma trận phân quyền RBAC, Sao lưu CSDL, Cài đặt hệ thống GPP.

3. TIÊU CHÍ NGHIỆM THU PHIÊN 3:
   - Khi Dược sĩ đăng nhập -> Chuyển hướng trực tiếp vào Dashboard Bán hàng quầy thuốc (`/Report/Dashboard`).
   - Khi Admin đăng nhập -> Chuyển hướng trực tiếp vào Dashboard Hạ tầng IT (`/Admin/Dashboard`).
   - Cả 2 giao diện đều đạt chuẩn UI/UX cao cấp, phản hồi nhanh, sử dụng Bootstrap 5 và Chart.js chuyên nghiệp.
```

```markdown
================================================================================
📌 PROMPT PHIÊN 4: ĐĂNG NHẬP CHUYỂN HƯỚNG THÔNG MINH, KIỂM THỬ E2E & HOÀN THIỆN
================================================================================

Tiếp tục dự án OmniPharmacy (.NET 8, Clean Architecture).
Mục tiêu phiên 4: Hoàn thiện logic chuyển hướng thông minh sau khi đăng nhập (Smart Role-Based Redirect), kiểm thử chéo toàn diện (Cross-Role E2E Validation) và đảm bảo không xảy ra rò rỉ dữ liệu (No Data Leakage).

NHIỆM VỤ CẦN THỰC HIỆN TRONG PHIÊN 4:

1. TỐI ƯU HÓA LOGIC ĐĂNG NHẬP & CHUYỂN HƯỚNG (AccountController.cs):
   - Khi người dùng đăng nhập thành công qua form `/Account/Login`:
     + Nếu tài khoản sở hữu vai trò `ADMIN`: Tự động chuyển hướng ngay về `/Admin/Dashboard`.
     + Nếu tài khoản sở hữu vai trò `PHARMACIST` hoặc `CASHIER`: Tự động chuyển hướng ngay về `/Report/Dashboard` (hoặc `/POS`).
     + Nếu là `CUSTOMER` (Khách hàng): Giữ nguyên tại trang chủ storefront (`/Home/Index`).
   - Đảm bảo cookie xác thực lưu đúng Claims (`Role`, `NameIdentifier`, `FullName`, `Permissions`) để hệ thống phân giải quyền hạn tức thì mà không cần truy vấn DB lặp lại.

2. TẠO TẬP LỆNH SEED TỰ ĐỘNG ĐỂ KIỂM THỬ NHANH (Test Accounts & Credentials):
   - Đảm bảo có sẵn 2 tài khoản kiểm thử tiêu chuẩn:
     + Tài khoản Quản trị viên: Username `admin` | Password `Admin@123` | Họ tên: Hoàng Mai Hương (Quản trị viên hệ thống).
     + Tài khoản Dược sĩ: Username `pharmacist` | Password `Pharmacist@123` | Họ tên: Vương Văn Tường (Dược sĩ chuyên môn).
   - Seed đầy đủ phân quyền tương ứng cho 2 tài khoản trên để có thể kiểm thử đăng nhập ngay lập tức.

3. QUY TRÌNH KIỂM THỬ CHÉO CHUẨN GPP (E2E TEST CHECKLIST):
   - [ ] Test Case 1: Đăng nhập `admin` -> Vào `/Admin/Dashboard` thành công. Thanh Sidebar chỉ hiện các mục IT. Thử gõ `/POS` hoặc `/FinanceAdmin/ProfitLoss` -> Bị chặn 403 Access Denied.
   - [ ] Test Case 2: Đăng nhập `pharmacist` -> Vào `/Report/Dashboard` thành công. Thanh Sidebar hiện toàn bộ chức năng bán thuốc. Thử gõ `/RbacAdmin` hoặc `/SettingsAdmin` -> Bị chặn 403 Access Denied.
   - [ ] Test Case 3: Kiểm tra hiển thị responsive trên thiết bị di động và máy tính bảng, đảm bảo thanh điều hướng hoạt động trơn tru.
   - [ ] Test Case 4: Chạy lệnh `dotnet build` để xác nhận toàn bộ solution không có cảnh báo hay lỗi biên dịch nào.

TIÊU CHUẨN HOÀN THÀNH:
Toàn bộ dự án đáp ứng 100% nguyên tắc Tách biệt nhiệm vụ (Separation of Duties) chuẩn quốc tế, bảo mật y tế GPP tuyệt đối, mã nguồn sạch đẹp chuẩn Clean Architecture.
```

