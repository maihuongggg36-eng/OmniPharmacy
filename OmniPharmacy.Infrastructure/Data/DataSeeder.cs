using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using OmniPharmacy.Application.Interfaces;
using OmniPharmacy.Application.Security;
using OmniPharmacy.Domain.Entities;
using OmniPharmacy.Infrastructure.Services;

namespace OmniPharmacy.Infrastructure.Data
{
    public static class DataSeeder
    {
        public static async Task SeedAsync(ApplicationDbContext context, IPasswordHasherService passwordHasher)
        {
            await EnsureSchemaUpgradedAsync(context);
            await MigrateExistingMedicinesAndCategoriesToBakeryAsync(context);
            await SeedRolesAndPermissionsAsync(context);
            await SeedUsersAsync(context, passwordHasher);
            await SeedCategoriesAsync(context);
            await SeedSuppliersAsync(context);
            await SeedMedicinesAsync(context);
            await SeedBannersAsync(context);
            await SeedMenusAsync(context);
            await SeedAdminSidebarAsync(context);
            await SeedSubAdminsAsync(context, passwordHasher);
            await SeedPrescriptionSubmissionsAsync(context);
            await SeedDrugInteractionsAsync(context);
        }

        private static async Task EnsureSchemaUpgradedAsync(ApplicationDbContext context)
        {
            if (!await context.Database.CanConnectAsync())
            {
                await context.Database.MigrateAsync();
            }

            if (!context.Database.IsRelational())
            {
                return;
            }

            const string sql = @"
IF OBJECT_ID(N'dbo.menu_items', N'U') IS NOT NULL
BEGIN
    IF COL_LENGTH(N'dbo.menu_items', N'target_type') IS NULL
        ALTER TABLE [dbo].[menu_items] ADD [target_type] nvarchar(50) NULL;
    IF COL_LENGTH(N'dbo.menu_items', N'target_id') IS NULL
        ALTER TABLE [dbo].[menu_items] ADD [target_id] uniqueidentifier NULL;
    IF COL_LENGTH(N'dbo.menu_items', N'custom_url') IS NULL
        ALTER TABLE [dbo].[menu_items] ADD [custom_url] nvarchar(1000) NULL;
    IF COL_LENGTH(N'dbo.menu_items', N'badge_text') IS NULL
        ALTER TABLE [dbo].[menu_items] ADD [badge_text] nvarchar(50) NULL;
    IF COL_LENGTH(N'dbo.menu_items', N'depth_level') IS NULL
        ALTER TABLE [dbo].[menu_items] ADD [depth_level] int NOT NULL CONSTRAINT [DF_menu_items_depth_level] DEFAULT (1);
    IF COL_LENGTH(N'dbo.menu_items', N'is_target_reachable') IS NULL
        ALTER TABLE [dbo].[menu_items] ADD [is_target_reachable] bit NOT NULL CONSTRAINT [DF_menu_items_is_target_reachable] DEFAULT (1);
    IF COL_LENGTH(N'dbo.menu_items', N'required_permission') IS NULL
        ALTER TABLE [dbo].[menu_items] ADD [required_permission] nvarchar(100) NULL;
END

IF OBJECT_ID(N'dbo.users', N'U') IS NOT NULL
BEGIN
    IF COL_LENGTH(N'dbo.users', N'date_of_birth') IS NULL
        ALTER TABLE [dbo].[users] ADD [date_of_birth] date NULL;
    IF COL_LENGTH(N'dbo.users', N'birthday_reward_claimed_year') IS NULL
        ALTER TABLE [dbo].[users] ADD [birthday_reward_claimed_year] int NULL;
    IF COL_LENGTH(N'dbo.users', N'birthday_reward_claimed_at') IS NULL
        ALTER TABLE [dbo].[users] ADD [birthday_reward_claimed_at] datetimeoffset NULL;
    IF COL_LENGTH(N'dbo.users', N'loyalty_tier_override') IS NULL
        ALTER TABLE [dbo].[users] ADD [loyalty_tier_override] nvarchar(30) NULL;
END

IF OBJECT_ID(N'dbo.user_menu_items', N'U') IS NULL
BEGIN
    CREATE TABLE [dbo].[user_menu_items] (
        [user_id] uniqueidentifier NOT NULL,
        [menu_item_id] uniqueidentifier NOT NULL,
        [is_allowed] bit NOT NULL,
        [assigned_at] datetimeoffset NOT NULL CONSTRAINT [DF_user_menu_items_assigned_at] DEFAULT (SYSDATETIMEOFFSET()),
        CONSTRAINT [PK_user_menu_items] PRIMARY KEY ([user_id], [menu_item_id]),
        CONSTRAINT [FK_user_menu_items_users_user_id] FOREIGN KEY ([user_id]) REFERENCES [dbo].[users] ([id]) ON DELETE CASCADE,
        CONSTRAINT [FK_user_menu_items_menu_items_menu_item_id] FOREIGN KEY ([menu_item_id]) REFERENCES [dbo].[menu_items] ([id]) ON DELETE CASCADE
    );
END

IF OBJECT_ID(N'dbo.warehouse_receipts', N'U') IS NOT NULL
BEGIN
    IF COL_LENGTH(N'dbo.warehouse_receipts', N'importer_name') IS NULL
        ALTER TABLE [dbo].[warehouse_receipts] ADD [importer_name] nvarchar(200) NULL;
    IF COL_LENGTH(N'dbo.warehouse_receipts', N'importer_signature') IS NULL
        ALTER TABLE [dbo].[warehouse_receipts] ADD [importer_signature] nvarchar(max) NULL;
END";
            await context.Database.ExecuteSqlRawAsync(sql);

            const string bannerSql = @"
IF OBJECT_ID(N'dbo.banners', N'U') IS NOT NULL
BEGIN
    IF COL_LENGTH(N'dbo.banners', N'subtitle') IS NULL
        ALTER TABLE [dbo].[banners] ADD [subtitle] nvarchar(255) NULL;
    IF COL_LENGTH(N'dbo.banners', N'description') IS NULL
        ALTER TABLE [dbo].[banners] ADD [description] nvarchar(max) NULL;
    IF COL_LENGTH(N'dbo.banners', N'button_text') IS NULL
        ALTER TABLE [dbo].[banners] ADD [button_text] nvarchar(100) NULL;
    IF COL_LENGTH(N'dbo.banners', N'badge_text') IS NULL
        ALTER TABLE [dbo].[banners] ADD [badge_text] nvarchar(100) NULL;
    IF COL_LENGTH(N'dbo.banners', N'title_font_size') IS NULL
        ALTER TABLE [dbo].[banners] ADD [title_font_size] int NOT NULL CONSTRAINT [DF_banners_title_font_size] DEFAULT (36);
    IF COL_LENGTH(N'dbo.banners', N'subtitle_font_size') IS NULL
        ALTER TABLE [dbo].[banners] ADD [subtitle_font_size] int NOT NULL CONSTRAINT [DF_banners_subtitle_font_size] DEFAULT (15);
    IF COL_LENGTH(N'dbo.banners', N'description_font_size') IS NULL
        ALTER TABLE [dbo].[banners] ADD [description_font_size] int NOT NULL CONSTRAINT [DF_banners_description_font_size] DEFAULT (14);
    IF COL_LENGTH(N'dbo.banners', N'text_align') IS NULL
        ALTER TABLE [dbo].[banners] ADD [text_align] nvarchar(20) NULL;
    IF COL_LENGTH(N'dbo.banners', N'description_color') IS NULL
        ALTER TABLE [dbo].[banners] ADD [description_color] nvarchar(100) NULL;
    IF COL_LENGTH(N'dbo.banners', N'button_bg_color') IS NULL
        ALTER TABLE [dbo].[banners] ADD [button_bg_color] nvarchar(100) NULL;
    IF COL_LENGTH(N'dbo.banners', N'button_text_color') IS NULL
        ALTER TABLE [dbo].[banners] ADD [button_text_color] nvarchar(100) NULL;
    IF COL_LENGTH(N'dbo.banners', N'border_radius') IS NULL
        ALTER TABLE [dbo].[banners] ADD [border_radius] int NOT NULL CONSTRAINT [DF_banners_border_radius] DEFAULT (22);
    IF COL_LENGTH(N'dbo.banners', N'border_width') IS NULL
        ALTER TABLE [dbo].[banners] ADD [border_width] int NOT NULL CONSTRAINT [DF_banners_border_width] DEFAULT (1);
    IF COL_LENGTH(N'dbo.banners', N'border_style') IS NULL
        ALTER TABLE [dbo].[banners] ADD [border_style] nvarchar(20) NULL;
    IF COL_LENGTH(N'dbo.banners', N'border_color') IS NULL
        ALTER TABLE [dbo].[banners] ADD [border_color] nvarchar(100) NULL;
    IF COL_LENGTH(N'dbo.banners', N'banner_height') IS NULL
        ALTER TABLE [dbo].[banners] ADD [banner_height] int NOT NULL CONSTRAINT [DF_banners_banner_height] DEFAULT (360);
    IF COL_LENGTH(N'dbo.banners', N'banner_width') IS NULL
        ALTER TABLE [dbo].[banners] ADD [banner_width] nvarchar(20) NULL;
    IF COL_LENGTH(N'dbo.banners', N'image_width') IS NULL
        ALTER TABLE [dbo].[banners] ADD [image_width] int NOT NULL CONSTRAINT [DF_banners_image_width] DEFAULT (100);
    IF COL_LENGTH(N'dbo.banners', N'image_shape') IS NULL
        ALTER TABLE [dbo].[banners] ADD [image_shape] nvarchar(30) NULL;
    IF COL_LENGTH(N'dbo.banners', N'image_zoom') IS NULL
        ALTER TABLE [dbo].[banners] ADD [image_zoom] int NOT NULL CONSTRAINT [DF_banners_image_zoom] DEFAULT (100);
    IF COL_LENGTH(N'dbo.banners', N'image_offset_x') IS NULL
        ALTER TABLE [dbo].[banners] ADD [image_offset_x] float NOT NULL CONSTRAINT [DF_banners_image_offset_x] DEFAULT (0);
    IF COL_LENGTH(N'dbo.banners', N'image_offset_y') IS NULL
        ALTER TABLE [dbo].[banners] ADD [image_offset_y] float NOT NULL CONSTRAINT [DF_banners_image_offset_y] DEFAULT (0);
END";
            await context.Database.ExecuteSqlRawAsync(bannerSql);

            const string categoryDiscountSql = @"
IF OBJECT_ID(N'dbo.categories', N'U') IS NOT NULL
BEGIN
    IF COL_LENGTH(N'dbo.categories', N'discount_percent') IS NULL
        ALTER TABLE [dbo].[categories] ADD [discount_percent] int NOT NULL CONSTRAINT [DF_categories_discount_percent] DEFAULT (0);
END";
            await context.Database.ExecuteSqlRawAsync(categoryDiscountSql);

            const string medicineAlterSql = @"
IF OBJECT_ID(N'dbo.medicines', N'U') IS NOT NULL
BEGIN
    IF COL_LENGTH(N'dbo.medicines', N'image_url') IS NULL AND COL_LENGTH(N'dbo.medicines', N'ImageUrl') IS NULL
        ALTER TABLE [dbo].[medicines] ADD [image_url] nvarchar(500) NULL;
END";
            await context.Database.ExecuteSqlRawAsync(medicineAlterSql);

            const string medicineUpdateSql = @"
IF OBJECT_ID(N'dbo.medicines', N'U') IS NOT NULL AND COL_LENGTH(N'dbo.medicines', N'image_url') IS NOT NULL
BEGIN
    UPDATE [dbo].[medicines] SET [image_url] = 'https://images.unsplash.com/photo-1578985545062-69928b1d9587?auto=format&fit=crop&w=600&q=80' WHERE [image_url] IS NULL OR LTRIM(RTRIM([image_url])) = '';
END";
            await context.Database.ExecuteSqlRawAsync(medicineUpdateSql);
            const string prescriptionSql = @"
IF OBJECT_ID(N'dbo.prescription_submissions', N'U') IS NULL
BEGIN
    CREATE TABLE [dbo].[prescription_submissions] (
        [id] uniqueidentifier NOT NULL CONSTRAINT [DF_prescription_submissions_id] DEFAULT (NEWSEQUENTIALID()),
        [submission_code] nvarchar(50) NOT NULL,
        [customer_id] uniqueidentifier NULL,
        [patient_name] nvarchar(255) NOT NULL,
        [patient_phone] nvarchar(20) NOT NULL,
        [doctor_diagnosis] nvarchar(500) NULL,
        [health_notes] nvarchar(1000) NULL,
        [prescription_image_url] nvarchar(1000) NOT NULL,
        [status] nvarchar(50) NOT NULL CONSTRAINT [DF_prescription_submissions_status] DEFAULT ('SUBMITTED'),
        [assigned_pharmacist_id] uniqueidentifier NULL,
        [pharmacist_notes] nvarchar(2000) NULL,
        [rejection_reason] nvarchar(1000) NULL,
        [order_id] uniqueidentifier NULL,
        [reviewed_at] datetimeoffset NULL,
        [created_at] datetimeoffset NOT NULL CONSTRAINT [DF_prescription_submissions_created_at] DEFAULT (SYSDATETIMEOFFSET()),
        [updated_at] datetimeoffset NULL,
        CONSTRAINT [PK_prescription_submissions] PRIMARY KEY ([id]),
        CONSTRAINT [FK_prescription_submissions_users_customer_id] FOREIGN KEY ([customer_id]) REFERENCES [dbo].[users] ([id]) ON DELETE SET NULL,
        CONSTRAINT [FK_prescription_submissions_users_assigned_pharmacist_id] FOREIGN KEY ([assigned_pharmacist_id]) REFERENCES [dbo].[users] ([id]),
        CONSTRAINT [FK_prescription_submissions_orders_order_id] FOREIGN KEY ([order_id]) REFERENCES [dbo].[orders] ([id]) ON DELETE SET NULL
    );
    CREATE UNIQUE INDEX [IX_prescription_submissions_submission_code] ON [dbo].[prescription_submissions] ([submission_code]);
END

IF OBJECT_ID(N'dbo.prescription_items', N'U') IS NULL
BEGIN
    CREATE TABLE [dbo].[prescription_items] (
        [id] uniqueidentifier NOT NULL CONSTRAINT [DF_prescription_items_id] DEFAULT (NEWSEQUENTIALID()),
        [prescription_submission_id] uniqueidentifier NOT NULL,
        [medicine_id] uniqueidentifier NOT NULL,
        [unit_id] uniqueidentifier NOT NULL,
        [quantity] decimal(18, 2) NOT NULL,
        [unit_price] decimal(18, 2) NOT NULL,
        [line_total] decimal(18, 2) NOT NULL,
        [dosage_instruction] nvarchar(500) NULL,
        CONSTRAINT [PK_prescription_items] PRIMARY KEY ([id]),
        CONSTRAINT [FK_prescription_items_prescription_submissions_prescription_submission_id] FOREIGN KEY ([prescription_submission_id]) REFERENCES [dbo].[prescription_submissions] ([id]) ON DELETE CASCADE,
        CONSTRAINT [FK_prescription_items_medicines_medicine_id] FOREIGN KEY ([medicine_id]) REFERENCES [dbo].[medicines] ([id]),
        CONSTRAINT [FK_prescription_items_medicine_units_unit_id] FOREIGN KEY ([unit_id]) REFERENCES [dbo].[medicine_units] ([id])
    );
END

IF OBJECT_ID(N'dbo.menu_items', N'U') IS NOT NULL
BEGIN
    UPDATE [dbo].[menu_items] SET [title] = N'Đặt Bánh Theo Mẫu', [icon] = 'bi-cake2 text-danger' WHERE [url] = '/PrescriptionAdmin' OR [custom_url] = '/PrescriptionAdmin';
    IF NOT EXISTS (SELECT 1 FROM [dbo].[menu_items] WHERE [url] = '/PrescriptionAdmin')
    BEGIN
        DECLARE @orderParentId uniqueidentifier;
        SELECT TOP 1 @orderParentId = [id] FROM [dbo].[menu_items] WHERE [title] LIKE N'%Bán Hàng%' AND [depth_level] = 1;
        IF @orderParentId IS NOT NULL
        BEGIN
            INSERT INTO [dbo].[menu_items] ([id], [menu_id], [parent_id], [title], [url], [custom_url], [target_type], [icon], [required_permission], [sort_order], [depth_level], [is_active], [created_at])
            SELECT NEWID(), [menu_id], @orderParentId, N'Đặt Bánh Theo Mẫu', '/PrescriptionAdmin', '/PrescriptionAdmin', 'CUSTOM_URL', 'bi-cake2 text-danger', 'ORDER:VIEW', 3, 2, 1, SYSDATETIMEOFFSET()
            FROM [dbo].[menu_items] WHERE [id] = @orderParentId;
        END
    END
END";
            await context.Database.ExecuteSqlRawAsync(prescriptionSql);
            const string indicationsSql = @"
IF OBJECT_ID(N'dbo.medicines', N'U') IS NOT NULL
BEGIN
    IF COL_LENGTH(N'dbo.medicines', N'indications') IS NULL
        ALTER TABLE [dbo].[medicines] ADD [indications] nvarchar(max) NULL;
END";
            await context.Database.ExecuteSqlRawAsync(indicationsSql);

            const string ddiSql = @"
IF OBJECT_ID(N'dbo.drug_interactions', N'U') IS NULL
BEGIN
    CREATE TABLE [dbo].[drug_interactions] (
        [id] uniqueidentifier NOT NULL CONSTRAINT [DF_drug_interactions_id] DEFAULT (NEWSEQUENTIALID()),
        [drug_a_id] uniqueidentifier NOT NULL,
        [drug_b_id] uniqueidentifier NOT NULL,
        [severity_level] nvarchar(30) NOT NULL CONSTRAINT [DF_drug_interactions_severity] DEFAULT ('MAJOR'),
        [warning_title] nvarchar(255) NOT NULL,
        [warning_message] nvarchar(1000) NOT NULL,
        [mechanism_description] nvarchar(2000) NULL,
        [clinical_management] nvarchar(2000) NULL,
        [is_active] bit NOT NULL CONSTRAINT [DF_drug_interactions_is_active] DEFAULT (1),
        [created_at] datetimeoffset NOT NULL CONSTRAINT [DF_drug_interactions_created_at] DEFAULT (SYSDATETIMEOFFSET()),
        [updated_at] datetimeoffset NULL,
        CONSTRAINT [PK_drug_interactions] PRIMARY KEY ([id]),
        CONSTRAINT [FK_drug_interactions_medicines_drug_a_id] FOREIGN KEY ([drug_a_id]) REFERENCES [dbo].[medicines] ([id]),
        CONSTRAINT [FK_drug_interactions_medicines_drug_b_id] FOREIGN KEY ([drug_b_id]) REFERENCES [dbo].[medicines] ([id])
    );
    CREATE INDEX [IX_drug_interactions_drug_a_id_drug_b_id] ON [dbo].[drug_interactions] ([drug_a_id], [drug_b_id]);
END";
            await context.Database.ExecuteSqlRawAsync(ddiSql);

            // Tự động chuẩn hóa toàn bộ dữ liệu sang thương hiệu Tiệm Bánh Hương Cake
            const string fixEncodingSql = @"
IF OBJECT_ID(N'dbo.categories', N'U') IS NOT NULL
BEGIN
    UPDATE [dbo].[categories] SET [name] = N'Bánh Kem Sinh Nhật', [slug] = 'banh-kem-sinh-nhat' WHERE [slug] = 'thuoc-ke-don' OR [slug] = 'banh-kem-sinh-nhat';
    UPDATE [dbo].[categories] SET [name] = N'Bánh Mousse & Cheesecake', [slug] = 'banh-mousse-cheesecake' WHERE [slug] = 'thuoc-khong-ke-don' OR [slug] = 'banh-mousse-cheesecake';
    UPDATE [dbo].[categories] SET [name] = N'Bánh Mì & Pastry Nướng Nóng', [slug] = 'banh-mi-pastry' WHERE [slug] = 'thuc-pham-chuc-nang' OR [slug] = 'banh-mi-pastry';
    UPDATE [dbo].[categories] SET [name] = N'Bánh Cupcake & Mini Cake', [slug] = 'banh-cupcake-mini' WHERE [slug] = 'dung-cu-y-te' OR [slug] = 'banh-cupcake-mini';
    UPDATE [dbo].[categories] SET [name] = N'Bánh Quy & Bánh Trà Chiều', [slug] = 'banh-quy-tra-chieu' WHERE [slug] = 'my-pham' OR [slug] = 'banh-quy-tra-chieu';
END

IF OBJECT_ID(N'dbo.suppliers', N'U') IS NOT NULL
BEGIN
    UPDATE [dbo].[suppliers] SET [name] = N'Công ty Cổ phần Fonterra - Bơ Sữa New Zealand (Anchor)', [address] = N'Tòa nhà Bitexco, Q. 1, TP. Hồ Chí Minh' WHERE [supplier_code] = 'SUP-DHG';
    UPDATE [dbo].[suppliers] SET [name] = N'Công ty TNHH Puratos Grand-Place Việt Nam', [address] = N'KCN Việt Nam - Singapore, Bình Dương' WHERE [supplier_code] = 'SUP-TRA';
    UPDATE [dbo].[suppliers] SET [name] = N'Công ty TNHH Elle & Vire Vietnam - Kem Sữa Bơ Pháp', [address] = N'Số 10 Hàm Nghi, Q. 1, TP. Hồ Chí Minh' WHERE [supplier_code] = 'SUP-SAN';
END

IF OBJECT_ID(N'dbo.medicine_units', N'U') IS NOT NULL
BEGIN
    UPDATE [dbo].[medicine_units] SET [unit_name] = N'Cái' WHERE [unit_name] = N'Viên';
    UPDATE [dbo].[medicine_units] SET [unit_name] = N'Hộp (4 cái)' WHERE [unit_name] = N'Vỉ';
    UPDATE [dbo].[medicine_units] SET [unit_name] = N'Hộp Bánh' WHERE [unit_name] IN (N'Lọ', N'Chai');
END

IF OBJECT_ID(N'dbo.banners', N'U') IS NOT NULL
BEGIN
    UPDATE [dbo].[banners] SET [target_url] = '#bestSellingSection'
    WHERE [target_url] IS NULL OR [target_url] = '/#bestSellingSection';
END";
            await context.Database.ExecuteSqlRawAsync(fixEncodingSql);



            // Äáº£m báº£o má»¥c 'Chỉnh Sửa Banner' luôn có mặt trong menu Ä‘iá»u hÆ°á»›ng quản trị
            // Khởi tạo 1 lần mục 'Chỉnh Sửa Banner' trong menu điều hướng quản trị; nếu Super Admin xóa thì không tự tạo lại
            const string bannerMenuSyncKey = "SYNC_BANNER_MENU_SUPERADMIN_V2";
            if (!await context.AuditLogs.AnyAsync(a => a.Action == bannerMenuSyncKey))
            {
                var adminMenu = await context.Menus.Include(m => m.Items).FirstOrDefaultAsync(m => m.Code == MenuAdminService.AdminSidebarCode);
                if (adminMenu != null && !adminMenu.Items.Any(i => i.Url != null && i.Url.Trim().Equals("/BannerAdmin", StringComparison.OrdinalIgnoreCase)))
                {
                    var group = adminMenu.Items.FirstOrDefault(i => i.DepthLevel == 1 && (i.Title.Contains("CMS") || i.Title.Contains("Hệ Thống") || i.Title.Contains("Quản Trị")));
                    var parentId = group?.Id;
                    var maxSort = adminMenu.Items.Where(i => i.ParentId == parentId).Select(i => (int?)i.SortOrder).Max() ?? 10;
                    var bannerMenuItem = new MenuItem
                    {
                        MenuId = adminMenu.Id,
                        ParentId = parentId,
                        Title = "Chỉnh Sửa Banner",
                        Url = "/BannerAdmin",
                        CustomUrl = "/BannerAdmin",
                        TargetType = "CUSTOM_URL",
                        Icon = "bi-palette2",
                        BadgeText = "Studio",
                        SortOrder = maxSort + 1,
                        DepthLevel = parentId.HasValue ? 2 : 1,
                        RequiredPermission = "BANNER:VIEW",
                        IsActive = true
                    };
                    await context.MenuItems.AddAsync(bannerMenuItem);
                }

                context.AuditLogs.Add(new AuditLog
                {
                    TableName = "menu_items",
                    RecordId = bannerMenuSyncKey,
                    Action = bannerMenuSyncKey,
                    ChangedAt = DateTimeOffset.UtcNow,
                    NewValues = "Khởi tạo một lần đầu mục Chỉnh Sửa Banner trong menu Super Admin."
                });
                await context.SaveChangesAsync();
            }

            // Äáº£m báº£o cĂ¡c quyá»n module BANNER được tạo trong permissions vĂ  gán cho ADMIN & PHARMACIST
            var bannerPerms = await context.Permissions.Where(p => p.ModuleGroup == "BANNER").ToListAsync();
            if (bannerPerms.Count == 0)
            {
                var newBannerPerms = new List<Permission>
                {
                    new Permission { Id = Guid.NewGuid(), Code = "BANNER:VIEW", ModuleGroup = "BANNER", Action = "VIEW", Description = "Xem danh sách và cấu hình banner quảng cáo", CreatedAt = DateTimeOffset.UtcNow },
                    new Permission { Id = Guid.NewGuid(), Code = "BANNER:CREATE", ModuleGroup = "BANNER", Action = "CREATE", Description = "Tạo mới banner quảng cáo", CreatedAt = DateTimeOffset.UtcNow },
                    new Permission { Id = Guid.NewGuid(), Code = "BANNER:EDIT", ModuleGroup = "BANNER", Action = "EDIT", Description = "Chỉnh sửa câu chữ, hình ảnh và liên kết banner", CreatedAt = DateTimeOffset.UtcNow },
                    new Permission { Id = Guid.NewGuid(), Code = "BANNER:DELETE", ModuleGroup = "BANNER", Action = "DELETE", Description = "Xóa banner quảng cáo", CreatedAt = DateTimeOffset.UtcNow },
                    new Permission { Id = Guid.NewGuid(), Code = "BANNER:APPROVE", ModuleGroup = "BANNER", Action = "APPROVE", Description = "Duyệt xuất bản banner lên trang chủ", CreatedAt = DateTimeOffset.UtcNow },
                    new Permission { Id = Guid.NewGuid(), Code = "BANNER:EXPORT", ModuleGroup = "BANNER", Action = "EXPORT", Description = "Xuất dữ liệu banner", CreatedAt = DateTimeOffset.UtcNow }
                };
                await context.Permissions.AddRangeAsync(newBannerPerms);
                await context.SaveChangesAsync();
                bannerPerms = newBannerPerms;
            }

            // Chỉ cấp mặc định MỘT LẦN: sau Ä‘Ă³ Admin toĂ n quyá»n thêm/bớt quyá»n BANNER cá»§a má»i vai trò mà không bị khởi động lại ghi đè
            const string bannerSeedKey = "SEED_BANNER_PERMS_V1";
            var bannerAlreadySeeded = await context.AuditLogs.AnyAsync(a => a.Action == bannerSeedKey);
            var adminRoleObj = bannerAlreadySeeded ? null : await context.Roles.FirstOrDefaultAsync(r => r.Code == "ADMIN");
            if (adminRoleObj != null)
            {
                context.AuditLogs.Add(new AuditLog
                {
                    TableName = "role_permissions",
                    RecordId = bannerSeedKey,
                    Action = bannerSeedKey,
                    ChangedAt = DateTimeOffset.UtcNow,
                    NewValues = "Cấp mặc định quyá»n BANNER cho ADMIN vĂ  PHARMACIST (má»™t láº§n)."
                });
            }
            if (adminRoleObj != null)
            {
                foreach (var bp in bannerPerms)
                {
                    if (!await context.RolePermissions.AnyAsync(rp => rp.RoleId == adminRoleObj.Id && rp.PermissionId == bp.Id))
                    {
                        context.RolePermissions.Add(new RolePermission { RoleId = adminRoleObj.Id, PermissionId = bp.Id });
                    }
                }
            }

            var pharmacistRoleObj = bannerAlreadySeeded ? null : await context.Roles.FirstOrDefaultAsync(r => r.Code == "PHARMACIST");
            if (pharmacistRoleObj != null)
            {
                foreach (var bp in bannerPerms)
                {
                    if (!await context.RolePermissions.AnyAsync(rp => rp.RoleId == pharmacistRoleObj.Id && rp.PermissionId == bp.Id))
                    {
                        context.RolePermissions.Add(new RolePermission { RoleId = pharmacistRoleObj.Id, PermissionId = bp.Id });
                    }
                }
            }
            await context.SaveChangesAsync();
        }

        private static async Task SeedRolesAndPermissionsAsync(ApplicationDbContext context)
        {
                        // 1. Roles
            var rolesToSeed = new List<Role>
            {
                new Role { Code = "ADMIN", Name = "Quản trị viên hệ thống", Description = "Quản trị hệ thống: tài khoản, phân quyền và cài đặt hệ thống", IsSystem = true },
                new Role { Code = "PHARMACIST", Name = "Bếp trưởng / Thợ làm bánh chính", Description = "Quản lý công thức bánh, chất lượng bánh tươi, duyệt đơn theo mẫu và kiểm soát hạn dùng FEFO", IsSystem = true },
                new Role { Code = "CASHIER", Name = "Nhân viên bán bánh & Thu ngân", Description = "Bán bánh tại quầy POS và phục vụ khách hàng", IsSystem = true },
                new Role { Code = "CUSTOMER", Name = "Khách hàng mua bánh", Description = "Khách hàng mua sắm bánh tươi & đặt bánh sinh nhật online", IsSystem = true }
            };

            var newRoleCodes = new HashSet<string>();
            foreach (var r in rolesToSeed)
            {
                if (!await context.Roles.AnyAsync(x => x.Code == r.Code))
                {
                    // TĂ´n trá»ng quyáº¿t Ä‘á»‹nh cá»§a Admin: vai trò (khĂ´ng pháº£i ADMIN/CUSTOMER) đã bị xóa chủ động thì không tự tạo lại
                    if (r.Code != "ADMIN" && r.Code != "CUSTOMER")
                    {
                        var codeMarker = "\"Code\":\"" + r.Code + "\"";
                        var deletedByAdmin = await context.AuditLogs.AnyAsync(a =>
                            a.Action == "DELETE_ROLE" && a.OldValues != null && a.OldValues.Contains(codeMarker));
                        if (deletedByAdmin) continue;
                    }

                    await context.Roles.AddAsync(r);
                    newRoleCodes.Add(r.Code);
                }
            }
            await context.SaveChangesAsync();

            // Đồng bộ tên và mô tả vai trò theo Bakery Tiệm Bánh Hương Cake cho mọi vai trò hiện có trong CSDL
            var roleRenames = new Dictionary<string, (string Name, string Description)>
            {
                ["ADMIN"] = ("Quản trị viên hệ thống", "Quản trị hệ thống: tài khoản, phân quyền và cài đặt hệ thống"),
                ["PHARMACIST"] = ("Bếp trưởng / Thợ làm bánh chính", "Quản lý công thức bánh, chất lượng bánh tươi, duyệt đơn theo mẫu và kiểm soát hạn dùng FEFO"),
                ["CASHIER"] = ("Nhân viên bán bánh & Thu ngân", "Bán bánh tại quầy POS và phục vụ khách hàng"),
                ["CUSTOMER"] = ("Khách hàng mua bánh", "Khách hàng mua sắm bánh tươi & đặt bánh sinh nhật online"),
                ["STORE_MANAGER"] = ("Quản lý tiệm bánh", "Quản lý điều phối hoạt động kinh doanh tiệm bánh và doanh thu"),
                ["WAREHOUSE_STAFF"] = ("Quản lý kho nguyên liệu", "Kiểm soát nhập xuất kho bột mì, bơ sữa, nguyên liệu làm bánh và số lô")
            };
            var existingRolesList = await context.Roles.ToListAsync();
            foreach (var r in existingRolesList)
            {
                if (roleRenames.TryGetValue(r.Code, out var rInfo))
                {
                    r.Name = rInfo.Name;
                    r.Description = rInfo.Description;
                }
            }
            await context.SaveChangesAsync();

            // 2. Permissions
            var permissionsToSeed = new List<Permission>
            {
                // Module MEDICINE (Sản phẩm bánh)
                new Permission { Code = "MEDICINE.VIEW", ModuleGroup = "MEDICINE", Action = "VIEW", Description = "Xem danh sách và thông tin sản phẩm bánh" },
                new Permission { Code = "MEDICINE.CREATE", ModuleGroup = "MEDICINE", Action = "CREATE", Description = "Thêm sản phẩm bánh mới" },
                new Permission { Code = "MEDICINE.UPDATE", ModuleGroup = "MEDICINE", Action = "UPDATE", Description = "Cập nhật thông tin bánh" },
                new Permission { Code = "MEDICINE.DELETE", ModuleGroup = "MEDICINE", Action = "DELETE", Description = "Xóa hoặc ngừng bán sản phẩm bánh" },

                // Module ORDER (Bán hàng & Đơn đặt bánh)
                new Permission { Code = "ORDER.VIEW", ModuleGroup = "ORDER", Action = "VIEW", Description = "Xem danh sách và chi tiết đơn đặt bánh" },
                new Permission { Code = "ORDER.CREATE", ModuleGroup = "ORDER", Action = "CREATE", Description = "Tạo đơn đặt bánh mới (POS / Web)" },
                new Permission { Code = "ORDER.UPDATE", ModuleGroup = "ORDER", Action = "UPDATE", Description = "Cập nhật trạng thái đơn đặt bánh" },
                new Permission { Code = "ORDER.CANCEL", ModuleGroup = "ORDER", Action = "CANCEL", Description = "Hủy đơn đặt bánh và hoàn tồn kho" },

                // Module WAREHOUSE (Quản lý kho bánh & Nguyên liệu)
                new Permission { Code = "WAREHOUSE.VIEW", ModuleGroup = "WAREHOUSE", Action = "VIEW", Description = "Xem tồn kho bánh & nguyên liệu" },
                new Permission { Code = "WAREHOUSE.IMPORT", ModuleGroup = "WAREHOUSE", Action = "IMPORT", Description = "Tạo phiếu nhập kho nguyên liệu làm bánh" },
                new Permission { Code = "WAREHOUSE.ADJUST", ModuleGroup = "WAREHOUSE", Action = "ADJUST", Description = "Điều chỉnh số lượng tồn kho bánh & nguyên liệu" },

                // Module SUPPLIER (Nhà cung cấp nguyên liệu)
                new Permission { Code = "SUPPLIER.VIEW", ModuleGroup = "SUPPLIER", Action = "VIEW", Description = "Xem danh sách nhà cung cấp nguyên liệu" },
                new Permission { Code = "SUPPLIER.CREATE", ModuleGroup = "SUPPLIER", Action = "CREATE", Description = "Thêm nhà cung cấp nguyên liệu" },
                new Permission { Code = "SUPPLIER.UPDATE", ModuleGroup = "SUPPLIER", Action = "UPDATE", Description = "Cập nhật nhà cung cấp nguyên liệu" },
                new Permission { Code = "SUPPLIER.DELETE", ModuleGroup = "SUPPLIER", Action = "DELETE", Description = "Xóa hoặc ngừng hợp tác nhà cung cấp" },

                // Module USER & PHÂN QUYỀN
                new Permission { Code = "USER.VIEW", ModuleGroup = "USER", Action = "VIEW", Description = "Xem danh sách người dùng" },
                new Permission { Code = "USER.CREATE", ModuleGroup = "USER", Action = "CREATE", Description = "Thêm tài khoản người dùng" },
                new Permission { Code = "USER.UPDATE", ModuleGroup = "USER", Action = "UPDATE", Description = "Sửa thông tin và phân quyền người dùng" },
                new Permission { Code = "USER.DELETE", ModuleGroup = "USER", Action = "DELETE", Description = "Vô hiệu hóa tài khoản người dùng" },

                // Module REPORT (Báo cáo & Thống kê)
                new Permission { Code = "REPORT.VIEW", ModuleGroup = "REPORT", Action = "VIEW", Description = "Xem báo cáo doanh thu tiệm bánh, tồn kho" },
                new Permission { Code = "REPORT.EXPORT", ModuleGroup = "REPORT", Action = "EXPORT", Description = "Xuất dữ liệu báo cáo ra Excel/PDF" }
            };

            // So khớp theo khóa chuẩn hóa để không tạo trùng (vd: MEDICINE.UPDATE ~ MEDICINE:EDIT)
            var existingPerms = await context.Permissions.AsNoTracking()
                .Select(p => new { p.Code, p.ModuleGroup, p.Action })
                .ToListAsync();
            var existingTuples = existingPerms.Select(p => (p.Code, p.ModuleGroup, p.Action)).ToList();
            var existingKeys = new HashSet<string>(StringComparer.Ordinal);
            foreach (var p in existingTuples)
            {
                foreach (var key in PermissionCodes.KeysOf(p.Code, p.ModuleGroup, p.Action)) existingKeys.Add(key);
            }

            var extraPermissions = new List<Permission>
            {
                new Permission { Code = "CRM:VIEW", ModuleGroup = "CRM", Action = "VIEW", Description = "Xem hồ sơ khách hàng & lưu ý dị ứng/khẩu vị" },
                new Permission { Code = "CRM:EDIT", ModuleGroup = "CRM", Action = "EDIT", Description = "Cập nhật khẩu vị và lưu ý dị ứng thực phẩm" },
                new Permission { Code = "LOYALTY:VIEW", ModuleGroup = "LOYALTY", Action = "VIEW", Description = "Xem chương trình thành viên và điểm thưởng" },
                new Permission { Code = "PROMOTION:VIEW", ModuleGroup = "PROMOTION", Action = "VIEW", Description = "Xem khuyến mãi và mã giảm giá" },
                new Permission { Code = "PRESCRIPTION:VIEW", ModuleGroup = "PRESCRIPTION", Action = "VIEW", Description = "Xem và duyệt đơn đặt bánh theo mẫu & thiết kế riêng" },
                new Permission { Code = "DDI:VIEW", ModuleGroup = "DDI", Action = "VIEW", Description = "Xem cảnh báo dị ứng thành phần & hạn bánh tươi FEFO" },
                new Permission { Code = "INTERNAL_MAIL:VIEW", ModuleGroup = "INTERNAL_MAIL", Action = "VIEW", Description = "Xem sổ giao ca bếp và trao đổi nội bộ tiệm bánh" },
                new Permission { Code = "NOTIFICATION:VIEW", ModuleGroup = "NOTIFICATION", Action = "VIEW", Description = "Xem trung tâm thông báo đơn bánh & quầy thu ngân" },
                new Permission { Code = "AI_ADVISOR:VIEW", ModuleGroup = "AI_ADVISOR", Action = "VIEW", Description = "Xem thuộc tính và AI tư vấn chọn bánh kem, bánh sinh nhật" },
                new Permission { Code = "FINANCE:VIEW", ModuleGroup = "FINANCE", Action = "VIEW", Description = "Xem tài chính: P&L, sổ cái, công nợ, COD" },
                new Permission { Code = "MEDIA:VIEW", ModuleGroup = "MEDIA", Action = "VIEW", Description = "Xem thư viện Media và hình ảnh bánh kem CSDL" },
                new Permission { Code = "THEME:VIEW", ModuleGroup = "THEME", Action = "VIEW", Description = "Xem và tùy biến giao diện Theme" },
                new Permission { Code = "LAYOUT:VIEW", ModuleGroup = "LAYOUT", Action = "VIEW", Description = "Xem và cấu hình bố cục trang chủ" },
                new Permission { Code = "REVIEW:VIEW", ModuleGroup = "REVIEW", Action = "VIEW", Description = "Xem và duyệt đánh giá của khách hàng" },
                new Permission { Code = "AI_CHAT:VIEW", ModuleGroup = "AI_CHAT", Action = "VIEW", Description = "Xem và giám sát hội thoại Chat AI" },
                new Permission { Code = "SETTINGS:MANAGE", ModuleGroup = "SETTINGS", Action = "MANAGE", Description = "Cấu hình cài đặt thông tin tiệm bánh Hương Cake" },
                new Permission { Code = "AUDIT:VIEW", ModuleGroup = "AUDIT", Action = "VIEW", Description = "Xem nhật ký kiểm toán Audit Trail" },
                new Permission { Code = "RBAC:MANAGE", ModuleGroup = "RBAC", Action = "MANAGE", Description = "Quản lý ma trận phân quyền vai trò" },
                new Permission { Code = "SYSTEM:DASHBOARD", ModuleGroup = "SYSTEM", Action = "DASHBOARD", Description = "Xem tổng quan sức khỏe hệ thống IT" }
            };
            permissionsToSeed.AddRange(extraPermissions);

            // Đồng bộ mô tả các quyền sẵn có trong CSDL sang Bakery
            var permRenames = new Dictionary<string, string>
            {
                ["MEDICINE.VIEW"] = "Xem danh sách và thông tin sản phẩm bánh",
                ["MEDICINE.CREATE"] = "Thêm sản phẩm bánh mới",
                ["MEDICINE.UPDATE"] = "Cập nhật thông tin bánh",
                ["MEDICINE.DELETE"] = "Xóa hoặc ngừng bán sản phẩm bánh",
                ["ORDER.VIEW"] = "Xem danh sách và chi tiết đơn đặt bánh",
                ["ORDER.CREATE"] = "Tạo đơn đặt bánh mới (POS / Web)",
                ["ORDER.UPDATE"] = "Cập nhật trạng thái đơn đặt bánh",
                ["ORDER.CANCEL"] = "Hủy đơn đặt bánh và hoàn tồn kho",
                ["WAREHOUSE.VIEW"] = "Xem tồn kho bánh & nguyên liệu",
                ["WAREHOUSE.IMPORT"] = "Tạo phiếu nhập kho nguyên liệu làm bánh",
                ["WAREHOUSE.ADJUST"] = "Điều chỉnh số lượng tồn kho bánh & nguyên liệu",
                ["SUPPLIER.VIEW"] = "Xem danh sách nhà cung cấp nguyên liệu",
                ["SUPPLIER.CREATE"] = "Thêm nhà cung cấp nguyên liệu",
                ["SUPPLIER.UPDATE"] = "Cập nhật nhà cung cấp nguyên liệu",
                ["SUPPLIER.DELETE"] = "Xóa hoặc ngừng hợp tác nhà cung cấp",
                ["PRESCRIPTION:VIEW"] = "Xem và duyệt đơn đặt bánh theo mẫu & thiết kế riêng",
                ["DDI:VIEW"] = "Xem cảnh báo dị ứng thành phần & hạn bánh tươi FEFO",
                ["INTERNAL_MAIL:VIEW"] = "Xem sổ giao ca bếp và trao đổi nội bộ tiệm bánh",
                ["NOTIFICATION:VIEW"] = "Xem trung tâm thông báo đơn bánh & quầy thu ngân",
                ["AI_ADVISOR:VIEW"] = "Xem thuộc tính và AI tư vấn chọn bánh kem, bánh sinh nhật",
                ["SETTINGS:MANAGE"] = "Cấu hình cài đặt thông tin tiệm bánh Hương Cake"
            };
            var allDbPerms = await context.Permissions.ToListAsync();
            foreach (var p in allDbPerms)
            {
                if (permRenames.TryGetValue(p.Code, out var desc))
                {
                    p.Description = desc;
                }
            }
            await context.SaveChangesAsync();

            var newlyAddedPermIds = new HashSet<Guid>();
            foreach (var p in permissionsToSeed)
            {
                var keys = PermissionCodes.KeysOf(p.Code, p.ModuleGroup, p.Action).ToList();
                if (keys.Any(existingKeys.Contains)) continue;

                await context.Permissions.AddAsync(p);
                newlyAddedPermIds.Add(p.Id);
                existingTuples.Add((p.Code, p.ModuleGroup, p.Action));
                foreach (var key in keys) existingKeys.Add(key);
            }

            // Quyá»n chuáº©n (MENU, BANNER, ARTICLE, BATCH... x VIEW/CREATE/EDIT/DELETE/APPROVE/EXPORT)
            foreach (var p in PermissionService.BuildMissingStandardPermissions(existingTuples))
            {
                await context.Permissions.AddAsync(p);
                newlyAddedPermIds.Add(p.Id);
            }
            await context.SaveChangesAsync();

            // 3. RolePermissions Mapping
            var allPermissions = await context.Permissions.AsNoTracking().ToListAsync();
            var allRoles = await context.Roles.ToListAsync();
            var mapped = (await context.RolePermissions.AsNoTracking()
                    .Select(rp => new { rp.RoleId, rp.PermissionId }).ToListAsync())
                .Select(x => (x.RoleId, x.PermissionId))
                .ToHashSet();

            var adminRole = allRoles.FirstOrDefault(r => r.Code == "ADMIN");
            var pharmacistRole = allRoles.FirstOrDefault(r => r.Code == "PHARMACIST");
            var cashierRole = allRoles.FirstOrDefault(r => r.Code == "CASHIER");
            var customerRole = allRoles.FirstOrDefault(r => r.Code == "CUSTOMER");

            bool IsSystemModule(Permission p) => PermissionCodes.SystemModules.Contains(p.ModuleGroup.ToUpperInvariant());
            bool HasKey(Permission p, string key) => PermissionCodes.KeysOf(p.Code, p.ModuleGroup, p.Action).Contains(key);
            bool InModule(Permission p, params string[] modules) => modules.Contains(p.ModuleGroup.ToUpperInvariant());

            void Grant(Role? role, IEnumerable<Permission> perms)
            {
                if (role == null) return;
                foreach (var perm in perms)
                {
                    if (mapped.Add((role.Id, perm.Id)))
                    {
                        context.RolePermissions.Add(new RolePermission { RoleId = role.Id, PermissionId = perm.Id });
                    }
                }
            }

            // Mặc định chỉ áp dụng cho vai trò Má»I Táº O hoáº·c quyá»n Má»I Táº O. Nhá» váº­y cĂ¡c thay Ä‘á»•i do Quản trị viên
            // cáº¥u hĂ¬nh trong ma tráº­n phĂ¢n quyá»n sáº½ khĂ´ng bá»‹ khá»Ÿi Ä‘á»™ng láº¡i á»©ng dá»¥ng ghi Ä‘Ă¨.
            IEnumerable<Permission> Scope(Role? role, Func<Permission, bool> filter) =>
                role == null
                    ? Enumerable.Empty<Permission>()
                    : allPermissions.Where(p => filter(p) && (newRoleCodes.Contains(role.Code) || newlyAddedPermIds.Contains(p.Id)));

            // ADMIN: chỉ quản trị hệ thống (USER, MENU) - KHĂ”NG cĂ³ quyá»n nghiệp vụ bán thuốc
            Grant(adminRole, Scope(adminRole, IsSystemModule));

            // PHARMACIST: thuốc, đơn hàng, kho, lô hạn dùng, nhà cung cấp, xem báo cáo
            Grant(pharmacistRole, Scope(pharmacistRole, p =>
                InModule(p, "MEDICINE", "ORDER", "WAREHOUSE", "BATCH", "SUPPLIER") || HasKey(p, "REPORT:VIEW")));

            // CASHIER: bán hàng POS và xem thuốc
            Grant(cashierRole, Scope(cashierRole, p =>
                HasKey(p, "ORDER:CREATE") || HasKey(p, "ORDER:VIEW") || HasKey(p, "MEDICINE:VIEW")));

            // CUSTOMER (NgÆ°á»i mua hàng): mua sắm trên cửa hàng công khai (/), máº·c Ä‘á»‹nh khĂ´ng cĂ³ quyá»n truy cáº­p trang quản trị ná»™i bá»™
            _ = customerRole;

            // Quy tắc BẤT BIẾN: ADMIN luĂ´n giá»¯ cĂ¡c quyá»n quản trị há»‡ thá»‘ng Ä‘á»ƒ khĂ´ng bao giá» tá»± khĂ³a mĂ¬nh.
            // SUPER_ADMIN toàn quyền hệ thống. Quyền của vai trò ADMIN do Admin Tổng phân quyền trong RbacAdmin.
            await EnsureSuperAdminRoleAsync(context, adminRole);

            // 4. Nâng cấp một lần (chạy đúng 1 lần cho mỗi CSDL, đánh dấu bằng audit_logs)
            const string upgradeKey = "SEED_RBAC_ADMIN_SYSTEM_ONLY_V1";
            if (!await context.AuditLogs.AnyAsync(a => a.Action == upgradeKey))
            {
                // 4a. Admin chỉ là quản trị há»‡ thá»‘ng: gá»¡ cĂ¡c quyá»n nghiệp vụ từng được cấp máº·c Ä‘á»‹nh trước đây
                if (adminRole != null)
                {
                    var businessPermIds = allPermissions.Where(p => !IsSystemModule(p)).Select(p => p.Id).ToHashSet();
                    var adminBusinessMappings = await context.RolePermissions
                        .Where(rp => rp.RoleId == adminRole.Id)
                        .ToListAsync();
                    adminBusinessMappings = adminBusinessMappings.Where(rp => businessPermIds.Contains(rp.PermissionId)).ToList();
                    context.RolePermissions.RemoveRange(adminBusinessMappings);
                    foreach (var rp in adminBusinessMappings) mapped.Remove((rp.RoleId, rp.PermissionId));
                }

                // 4a-2. Gá»¡ quyá»n ná»™i bá»™ (MEDICINE.VIEW, ORDER.VIEW) khá»i vai trò NgÆ°á»i mua hàng (CUSTOMER)
                if (customerRole != null)
                {
                    var custMappings = await context.RolePermissions.Where(rp => rp.RoleId == customerRole.Id).ToListAsync();
                    context.RolePermissions.RemoveRange(custMappings);
                    foreach (var rp in custMappings) mapped.Remove((rp.RoleId, rp.PermissionId));
                }

                // 4b. DÆ°á»£c sÄ© cáº§n Ä‘Æ°á»£c truy cáº­p LĂ´ & Háº¡n dĂ¹ng (FEFO) và Nhà cung cấp
                Grant(pharmacistRole, allPermissions.Where(p => InModule(p, "BATCH", "SUPPLIER")));

                // 4c. Thá»‘ng nháº¥t tĂªn gá»i vai trò theo nghiệp vụ nhà thuốc
                foreach (var rename in rolesToSeed.Where(r => r.Code is "ADMIN" or "CASHIER" or "CUSTOMER"))
                {
                    var existingRole = allRoles.FirstOrDefault(r => r.Code == rename.Code);
                    if (existingRole != null)
                    {
                        existingRole.Name = rename.Name;
                        existingRole.Description = rename.Description;
                    }
                }

                context.AuditLogs.Add(new AuditLog
                {
                    TableName = "role_permissions",
                    RecordId = upgradeKey,
                    Action = upgradeKey,
                    ChangedAt = DateTimeOffset.UtcNow,
                    NewValues = "Admin chá»‰ giá»¯ quyá»n quản trị há»‡ thá»‘ng; Dược sĩ được cấp BATCH, SUPPLIER."
                });
            }

                        // 4d. Nâng cấp chuẩn GPP V2: Tách biệt hoàn toàn quyá»n Admin vĂ  DÆ°á»£c sÄ© chuyên môn
            const string upgradeV2Key = "SEED_RBAC_PHARMACY_SEPARATION_V2";
            if (!await context.AuditLogs.AnyAsync(a => a.Action == upgradeV2Key))
            {
                var freshPermissions = await context.Permissions.ToListAsync();
                var freshRoles = await context.Roles.ToListAsync();
                var freshAdminRole = freshRoles.FirstOrDefault(r => r.Code == "ADMIN");
                var freshPharmacistRole = freshRoles.FirstOrDefault(r => r.Code == "PHARMACIST");

                // Gá»¡ sáº¡ch má»i quyá»n bán lẻ / quầy thuốc khá»i Admin
                if (freshAdminRole != null)
                {
                    var storePermIds = freshPermissions
                        .Where(p => PermissionCodes.PharmacyStoreModules.Contains(p.ModuleGroup.ToUpperInvariant()))
                        .Select(p => p.Id)
                        .ToHashSet();
                    var adminStoreMappings = await context.RolePermissions
                        .Where(rp => rp.RoleId == freshAdminRole.Id && storePermIds.Contains(rp.PermissionId))
                        .ToListAsync();
                    context.RolePermissions.RemoveRange(adminStoreMappings);

                    // Cấp đủ toàn bộ quyá»n há»‡ thá»‘ng cho Admin
                    var sysPerms = freshPermissions.Where(p => PermissionCodes.SystemModules.Contains(p.ModuleGroup.ToUpperInvariant())).ToList();
                    var existingAdminPermIds = (await context.RolePermissions
                        .Where(rp => rp.RoleId == freshAdminRole.Id)
                        .Select(rp => rp.PermissionId)
                        .ToListAsync()).ToHashSet();
                    foreach (var sp in sysPerms)
                    {
                        if (!existingAdminPermIds.Contains(sp.Id))
                        {
                            context.RolePermissions.Add(new RolePermission { RoleId = freshAdminRole.Id, PermissionId = sp.Id });
                        }
                    }
                }

                // Gá»¡ sáº¡ch cĂ¡c quyá»n há»‡ thá»‘ng khá»i Pharmacist vĂ  cáº¥p toĂ n bá»™ quyá»n nghiệp vụ quầy thuốc
                if (freshPharmacistRole != null)
                {
                    var systemPermIds = freshPermissions
                        .Where(p => PermissionCodes.SystemModules.Contains(p.ModuleGroup.ToUpperInvariant()))
                        .Select(p => p.Id)
                        .ToHashSet();
                    var pharmacistSysMappings = await context.RolePermissions
                        .Where(rp => rp.RoleId == freshPharmacistRole.Id && systemPermIds.Contains(rp.PermissionId))
                        .ToListAsync();
                    context.RolePermissions.RemoveRange(pharmacistSysMappings);

                    var storePerms = freshPermissions.Where(p => PermissionCodes.PharmacyStoreModules.Contains(p.ModuleGroup.ToUpperInvariant())).ToList();
                    var existingPharmPermIds = (await context.RolePermissions
                        .Where(rp => rp.RoleId == freshPharmacistRole.Id)
                        .Select(rp => rp.PermissionId)
                        .ToListAsync()).ToHashSet();
                    foreach (var sp in storePerms)
                    {
                        if (!existingPharmPermIds.Contains(sp.Id))
                        {
                            context.RolePermissions.Add(new RolePermission { RoleId = freshPharmacistRole.Id, PermissionId = sp.Id });
                        }
                    }
                }

                context.AuditLogs.Add(new AuditLog
                {
                    TableName = "role_permissions",
                    RecordId = upgradeV2Key,
                    Action = upgradeV2Key,
                    ChangedAt = DateTimeOffset.UtcNow,
                    NewValues = "Tách biệt hoàn toàn quyá»n Admin vĂ  DÆ°á»£c sÄ© chuyên môn theo chuẩn GPP."
                });
            }

            await context.SaveChangesAsync();
        }

        private static async Task EnsureSuperAdminRoleAsync(ApplicationDbContext context, Role? adminRole)
        {
            var superAdminRole = await context.Roles.FirstOrDefaultAsync(r => r.Code == "SUPER_ADMIN");
            if (superAdminRole == null)
            {
                superAdminRole = new Role
                {
                    Code = "SUPER_ADMIN",
                    Name = "Admin Tổng",
                    Description = "Quản trị viên tối cao: toàn quyền quản trị hệ thống, menu, nhân sự và phân quyền",
                    IsSystem = true
                };
                await context.Roles.AddAsync(superAdminRole);
                await context.SaveChangesAsync();
            }

            // Gán SUPER_ADMIN cho Admin tổng (Hoàng Mai Hương)
            var adminUser = await context.Users.FirstOrDefaultAsync(u => u.Username == "admin" || u.FullName.Contains("Hoàng Mai Hương"));
            if (adminUser != null)
            {
                if (!await context.UserRoles.AnyAsync(ur => ur.UserId == adminUser.Id && ur.RoleId == superAdminRole.Id))
                {
                    await context.UserRoles.AddAsync(new UserRole { UserId = adminUser.Id, RoleId = superAdminRole.Id });
                    await context.SaveChangesAsync();
                }
            }
        }

        private static async Task SeedAdminSidebarAsync(ApplicationDbContext context)
        {
            var menu = await context.Menus.FirstOrDefaultAsync(m => m.Code == MenuAdminService.AdminSidebarCode);
            if (menu == null)
            {
                menu = new Menu
                {
                    Code = MenuAdminService.AdminSidebarCode,
                    Name = "Thanh Ä‘iá»u hÆ°á»›ng quản trị (Sidebar)",
                    IsActive = true
                };
                await context.Menus.AddAsync(menu);
                await context.SaveChangesAsync();
            }

            // Äá»“ng bá»™ toĂ n bá»™ menu sidebar: xóa menu items cũ để nạp đúng 4 nhóm và các chức năng phân chia RBAC chuẩn GPP
            // Chỉ đồng bộ bộ menu đầy đủ một lần để mọi tùy biến menu về sau của Admin Tổng trên /Admin/Menus luôn được giữ nguyên
            const string fullSidebarV4Key = "SEED_ADMIN_SIDEBAR_FULL_V4";
            var existingItems = await context.MenuItems.Where(m => m.MenuId == menu.Id).ToListAsync();
            var alreadySeededFull = existingItems.Count > 0 && await context.AuditLogs.AnyAsync(a => a.Action == fullSidebarV4Key);
            if (alreadySeededFull)
            {
                await EnsureSuperAdminBannerMenuItemAsync(context, menu, existingItems);
                return;
            }

            if (existingItems.Count > 0)
            {
                var existingIds = existingItems.Select(i => i.Id).ToList();
                var oldLinks = await context.UserMenuItems.Where(um => existingIds.Contains(um.MenuItemId)).ToListAsync();
                if (oldLinks.Count > 0)
                {
                    context.UserMenuItems.RemoveRange(oldLinks);
                }
                context.MenuItems.RemoveRange(existingItems);
                await context.SaveChangesAsync();
            }

            // Cáº¥u trĂºc 4 nhĂ³m & cĂ¡c má»¥c phĂ¢n chia chĂ­nh xĂ¡c mĂ£ quyá»n chuáº©n GPP
            var layout = new (string Group, (string Title, string Url, string Icon, string? Badge, string RequiredPermission)[] Items)[]
            {
                ("ĐIỀU HÀNH TIỆM BÁNH & KINH DOANH", new (string, string, string, string?, string)[]
                {
                    ("Tổng Quan Tiệm Bánh", "/Report/Dashboard", "bi-speedometer2", null, "REPORT:VIEW"),
                    ("Quầy Thu Ngân (POS)", "/POS", "bi-cart-check", null, "POS:VIEW"),
                    ("Quản Lý Đơn Hàng & Chốt Đơn", "/Order", "bi-receipt-cutoff", "Chốt đơn", "ORDER:VIEW"),
                    ("Đặt Bánh Theo Mẫu", "/PrescriptionAdmin", "bi-cake2-fill", null, "PRESCRIPTION:VIEW"),
                    ("Danh Mục Bánh Hương Cake", "/Medicine", "bi-cake2", null, "MEDICINE:VIEW"),
                    ("Khách Hàng (CRM)", "/CrmAdmin", "bi-person-lines-fill", null, "CRM:VIEW"),
                    ("Thành Viên & Loyalty", "/LoyaltyAdmin", "bi-award", null, "LOYALTY:VIEW"),
                    ("Khuyến Mãi & Voucher", "/PromotionAdmin", "bi-tags", null, "PROMOTION:VIEW"),
                    ("Kho Bánh & Hạn Lô FEFO", "/BatchAdmin", "bi-boxes", null, "BATCH:VIEW"),
                    ("Kho Nguyên Liệu & Nhập Kho", "/Warehouse/Inventory", "bi-box-seam", null, "WAREHOUSE:VIEW"),
                    ("Phiếu Nhập Kho", "/Warehouse/Receipts", "bi-clipboard-check", null, "WAREHOUSE:VIEW"),
                    ("Nhà Cung Cấp Nguyên Liệu", "/Supplier", "bi-truck", null, "SUPPLIER:VIEW"),
                    ("Giao Ca & Hộp Thư Bếp", "/InternalMailAdmin", "bi-envelope-paper", null, "INTERNAL_MAIL:VIEW"),
                    ("Thông Báo", "/NotificationAdmin", "bi-bell", "Live", "NOTIFICATION:VIEW"),
                    ("AI Cảnh Báo Dị Ứng & Hạn Bánh", "/DrugAlertAdmin", "bi-exclamation-triangle", "AI", "DDI:VIEW"),
                    ("Tư Vấn Chọn Bánh & AI Advisor", "/AiAdvisorAdmin", "bi-stars", null, "AI_ADVISOR:VIEW")
                }),
                ("TÀI CHÍNH & KẾ TOÁN", new (string, string, string, string?, string)[]
                {
                    ("Báo Cáo Lãi Lỗ (P&L)", "/FinanceAdmin/ProfitLoss", "bi-pie-chart", null, "FINANCE:VIEW"),
                    ("Sổ Cái Tài Chính", "/FinanceAdmin/Ledger", "bi-journal-bookmark", null, "FINANCE:VIEW"),
                    ("Công Nợ Nhà Cung Cấp", "/FinanceAdmin/SupplierDebt", "bi-file-earmark-ruled", null, "FINANCE:VIEW"),
                    ("Đối Soát COD", "/FinanceAdmin/CodReconciliation", "bi-cash-coin", null, "FINANCE:VIEW")
                }),
                ("CMS & NỘI DUNG STOREFRONT", new (string, string, string, string?, string)[]
                {
                    ("Cẩm Nang Làm Bánh & Tin Tức", "/ArticleAdmin", "bi-newspaper", null, "ARTICLE:VIEW"),
                    ("Chỉnh Sửa Banner", "/BannerAdmin", "bi-palette2", "Studio", "BANNER:VIEW"),
                    ("Thư Viện Media Ảnh Bánh", "/MediaAdmin", "bi-images", null, "MEDIA:VIEW"),
                    ("Tùy Biến Theme & Màu Tiệm Bánh", "/ThemeAdmin", "bi-palette", null, "THEME:VIEW"),
                    ("Bố Cục Trang Chủ", "/LayoutAdmin", "bi-layers", null, "LAYOUT:VIEW"),
                    ("Cây Menu Điều Hướng", "/MenuAdmin", "bi-list-nested", null, "MENU:VIEW"),
                    ("Đánh Giá Khách Hàng", "/ReviewAdmin", "bi-star-half", null, "REVIEW:VIEW"),
                    ("Hội Thoại Chat AI Tư Vấn Bánh", "/AiChatAdmin", "bi-robot", null, "AI_CHAT:VIEW")
                }),
                ("QUẢN TRỊ HỆ THỐNG & PHÂN QUYỀN", new (string, string, string, string?, string)[]
                {
                    ("Tổng Quan Hệ Thống", "/Admin/Dashboard", "bi-speedometer2", null, "SYSTEM:VIEW"),
                    ("Sửa Menu Bên Trái (Sidebar)", "/Admin/Menus", "bi-layout-sidebar-inset", null, "MENU:VIEW"),
                    ("Quản Lý Quản Trị Viên", "/UserAdmin", "bi-shield-person", null, "USER:VIEW"),
                    ("Quản Lý Khách Hàng", "/UserAdmin/Customers", "bi-people", null, "USER:VIEW"),
                    ("Ma Trận Phân Quyền (RBAC)", "/RbacAdmin", "bi-shield-shaded", null, "RBAC:VIEW"),
                    ("Nhật Ký Kiểm Toán", "/AuditLogAdmin", "bi-clipboard-data", null, "AUDIT:VIEW"),
                    ("Cài Đặt Hệ Thống", "/SettingsAdmin", "bi-sliders", null, "SETTINGS:VIEW")
                })
            };

            var items = new List<MenuItem>();
            var groupOrder = 0;
            foreach (var (groupTitle, children) in layout)
            {
                var group = new MenuItem
                {
                    MenuId = menu.Id,
                    Title = groupTitle,
                    Url = "#",
                    TargetType = "CUSTOM_URL",
                    CustomUrl = "#",
                    SortOrder = ++groupOrder,
                    DepthLevel = 1,
                    IsActive = true
                };
                group.NodePath = $"/{group.Id}";
                items.Add(group);

                var childOrder = 0;
                foreach (var (title, url, icon, badge, requiredPermission) in children)
                {
                    var child = new MenuItem
                    {
                        MenuId = menu.Id,
                        ParentId = group.Id,
                        Title = title,
                        Url = url,
                        TargetType = "CUSTOM_URL",
                        CustomUrl = url,
                        Icon = icon,
                        BadgeText = badge,
                        RequiredPermission = requiredPermission,
                        SortOrder = ++childOrder,
                        DepthLevel = 2,
                        IsActive = true
                    };
                    child.NodePath = $"{group.NodePath}/{child.Id}";
                    items.Add(child);
                }
            }

            await context.MenuItems.AddRangeAsync(items);
            context.AuditLogs.Add(new AuditLog
            {
                TableName = "menu_items",
                RecordId = fullSidebarV4Key,
                Action = fullSidebarV4Key,
                ChangedAt = DateTimeOffset.UtcNow,
                NewValues = "Đồng bộ đầy đủ 4 nhóm đầu mục menu của Super Admin (Hệ thống Tiệm bánh Hương Cake)."
            });
            await context.SaveChangesAsync();
        }

        private static async Task EnsureSuperAdminBannerMenuItemAsync(ApplicationDbContext context, Menu menu, List<MenuItem> existingItems)
        {
            const string syncKey = "SYNC_BANNER_MENU_SUPERADMIN_V2";
            if (await context.AuditLogs.AnyAsync(a => a.Action == syncKey))
            {
                return;
            }

            var bannerItems = existingItems
                .Where(i => i.Url != null && i.Url.Trim().Equals("/BannerAdmin", StringComparison.OrdinalIgnoreCase))
                .ToList();

            if (bannerItems.Count == 0)
            {
                var targetGroup = existingItems.FirstOrDefault(i => i.DepthLevel == 1 && (i.Title.Contains("CMS") || i.Title.Contains("ĐIỀU HÀNH TIỆM BÁNH") || i.Title.Contains("Quản Trị") || i.Title.Contains("Hệ Thống")))
                                  ?? existingItems.FirstOrDefault(i => i.DepthLevel == 1);
                var parentId = targetGroup?.Id;
                var maxSort = existingItems.Where(i => i.ParentId == parentId).Select(i => (int?)i.SortOrder).Max() ?? 10;

                var item = new MenuItem
                {
                    MenuId = menu.Id,
                    ParentId = parentId,
                    Title = "Chỉnh Sửa Banner",
                    Url = "/BannerAdmin",
                    TargetType = "CUSTOM_URL",
                    CustomUrl = "/BannerAdmin",
                    Icon = "bi-palette2",
                    BadgeText = "Studio",
                    RequiredPermission = "BANNER:VIEW",
                    SortOrder = maxSort + 1,
                    DepthLevel = parentId.HasValue ? 2 : 1,
                    IsActive = true
                };
                item.NodePath = parentId.HasValue ? $"{targetGroup!.NodePath}/{item.Id}" : $"/{item.Id}";
                await context.MenuItems.AddAsync(item);
            }
            else
            {
                foreach (var bm in bannerItems)
                {
                    bm.Title = "Chỉnh Sửa Banner";
                    bm.Icon = "bi-palette2";
                    bm.BadgeText = "Studio";
                    bm.RequiredPermission = "BANNER:VIEW";
                    bm.IsActive = true;
                }
            }

            context.AuditLogs.Add(new AuditLog
            {
                TableName = "menu_items",
                RecordId = syncKey,
                Action = syncKey,
                ChangedAt = DateTimeOffset.UtcNow,
                NewValues = "Cập nhật đầu mục Chỉnh Sửa Banner trong menu Super Admin."
            });
            await context.SaveChangesAsync();
        }

        private static async Task SeedUsersAsync(ApplicationDbContext context, IPasswordHasherService passwordHasher)
        {
            var adminUser = await context.Users.FirstOrDefaultAsync(u => u.Username == "admin");
            if (adminUser == null)
            {
                adminUser = new User
                {
                    Username = "admin",
                    PasswordHash = passwordHasher.HashPassword("Admin@123"),
                    Email = "admin@omnipharmacy.vn",
                    PhoneNumber = "0901234567",
                    FullName = "Nguyễn Quản Trị Hệ Thống",
                    PharmacistLicenseNo = null,
                    IsActive = true
                };
                await context.Users.AddAsync(adminUser);
                await context.SaveChangesAsync();
            }
            else if (string.IsNullOrWhiteSpace(adminUser.PasswordHash))
            {
                adminUser.PasswordHash = passwordHasher.HashPassword("Admin@123");
                context.Users.Update(adminUser);
                await context.SaveChangesAsync();
            }

            // Assign ADMIN role
            var adminRole = await context.Roles.FirstOrDefaultAsync(r => r.Code == "ADMIN");
            if (adminRole != null)
            {
                if (!await context.UserRoles.AnyAsync(ur => ur.UserId == adminUser.Id && ur.RoleId == adminRole.Id))
                {
                    await context.UserRoles.AddAsync(new UserRole { UserId = adminUser.Id, RoleId = adminRole.Id });
                    await context.SaveChangesAsync();
                }
            }

            // Khá»Ÿi táº¡o 1 láº§n cĂ¡c tài khoản mẫu Ä‘áº¡i diá»‡n cho DÆ°á»£c sÄ©, NhĂ¢n viĂªn bán hàng vĂ  NgÆ°á»i mua hàng
            const string sampleUsersKey = "SEED_SAMPLE_ROLE_USERS_V1";
            if (!await context.AuditLogs.AnyAsync(a => a.Action == sampleUsersKey))
            {
                if (adminUser.PharmacistLicenseNo == "CCHN-HN-001234")
                {
                    adminUser.PharmacistLicenseNo = null;
                }

                var sampleAccounts = new (string Username, string Password, string FullName, string Phone, string Email, string? License, string RoleCode)[]
                {
                    ("duocsi", "DuocSi@123", "Tráº§n Dược Sĩ Chuyên Môn", "0902345678", "duocsi@omnipharmacy.vn", "CCHN-HN-002468", "PHARMACIST"),
                    ("banhang", "BanHang@123", "LĂª NhĂ¢n Viên Bán Hàng", "0903456789", "banhang@omnipharmacy.vn", null, "CASHIER"),
                    ("khachhang", "KhachHang@123", "Pháº¡m NgÆ°á»i Mua Hàng", "0904567890", "khachhang@omnipharmacy.vn", null, "CUSTOMER")
                };

                var rolesByCode = await context.Roles.ToDictionaryAsync(r => r.Code);
                foreach (var acc in sampleAccounts)
                {
                    if (await context.Users.AnyAsync(u => u.Username == acc.Username || u.PhoneNumber == acc.Phone))
                    {
                        continue;
                    }

                    var user = new User
                    {
                        Username = acc.Username,
                        PasswordHash = passwordHasher.HashPassword(acc.Password),
                        FullName = acc.FullName,
                        PhoneNumber = acc.Phone,
                        Email = acc.Email,
                        PharmacistLicenseNo = acc.License,
                        IsActive = true
                    };
                    await context.Users.AddAsync(user);

                    if (rolesByCode.TryGetValue(acc.RoleCode, out var role))
                    {
                        await context.UserRoles.AddAsync(new UserRole { UserId = user.Id, RoleId = role.Id });
                    }
                }

                await context.AuditLogs.AddAsync(new AuditLog
                {
                    TableName = "users",
                    RecordId = sampleUsersKey,
                    Action = sampleUsersKey,
                    ChangedAt = DateTimeOffset.UtcNow,
                    NewValues = "Khá»Ÿi táº¡o tài khoản mẫu cho DÆ°á»£c sÄ©, NhĂ¢n viĂªn bán hàng vĂ  NgÆ°á»i mua hàng."
                });
                await context.SaveChangesAsync();
            }

            // Đồng bộ tài khoản mẫu sang thương hiệu Tiệm Bánh Hương Cake
            var oldDuocSi = await context.Users.FirstOrDefaultAsync(u => u.Username == "duocsi" || u.FullName.Contains("Dược Sĩ"));
            if (oldDuocSi != null)
            {
                oldDuocSi.FullName = "Trần Bếp Trưởng HuongCake";
                oldDuocSi.Email = "beptruong@huongcake.vn";
                oldDuocSi.PharmacistLicenseNo = "BẾP-TRƯỞNG-01";
                await context.SaveChangesAsync();
            }
            var oldBanHang = await context.Users.FirstOrDefaultAsync(u => u.Username == "banhang");
            if (oldBanHang != null)
            {
                oldBanHang.FullName = "Lê Nhân Viên Bán Bánh";
                oldBanHang.Email = "banhang@huongcake.vn";
                await context.SaveChangesAsync();
            }
            var oldKhach = await context.Users.FirstOrDefaultAsync(u => u.Username == "khachhang");
            if (oldKhach != null)
            {
                oldKhach.FullName = "Phạm Khách Mua Bánh";
                oldKhach.Email = "khachhang@huongcake.vn";
                await context.SaveChangesAsync();
            }

            // SeedSubAdminsAsync sẽ được gọi sau SeedAdminSidebarAsync để đồng bộ chính xác từng đầu mục menu
        }

        private static async Task SeedSubAdminsAsync(ApplicationDbContext context, IPasswordHasherService passwordHasher)
        {
            const string subAdminsV2Key = "SEED_SUBADMINS_MENU_ITEMS_V2";
            if (await context.AuditLogs.AnyAsync(a => a.Action == subAdminsV2Key))
            {
                return;
            }

            var adminRole = await context.Roles.FirstOrDefaultAsync(r => r.Code == "ADMIN");
            if (adminRole == null) return;

            var allDbPerms = await context.Permissions.ToListAsync();
            var sidebarItems = await context.MenuItems
                .AsNoTracking()
                .Where(mi => mi.Menu.Code == MenuAdminService.AdminSidebarCode && mi.IsActive)
                .ToListAsync();

            var subAdminSpecs = new (string Username, string Password, string FullName, string Phone, string Email, string[] Modules, string[] AllowedUrls)[]
            {
                (
                    "admin1", "Admin1@123", "Quản Trị Viên 1 (Kinh Doanh & Chốt Đơn)", "0901111111", "admin1@huongcake.vn",
                    new[] { "ORDER", "POS", "MEDICINE", "PRESCRIPTION", "CRM", "LOYALTY", "PROMOTION" },
                    new[] { "/Order", "/POS", "/PrescriptionAdmin", "/Medicine", "/CrmAdmin", "/LoyaltyAdmin", "/PromotionAdmin", "/UserAdmin/Customers" }
                ),
                (
                    "admin2", "Admin2@123", "Quản Trị Viên 2 (Kho Bánh & Hạn Lô FEFO)", "0902222222", "admin2@huongcake.vn",
                    new[] { "BATCH", "WAREHOUSE", "SUPPLIER", "MEDICINE" },
                    new[] { "/BatchAdmin", "/Warehouse/Inventory", "/Warehouse/Receipts", "/Supplier", "/Medicine" }
                )
            };

            foreach (var spec in subAdminSpecs)
            {
                var user = await context.Users
                    .Include(u => u.UserRoles)
                    .Include(u => u.UserPermissions)
                    .FirstOrDefaultAsync(u => u.Username == spec.Username);

                if (user == null)
                {
                    user = new User
                    {
                        Username = spec.Username,
                        PasswordHash = passwordHasher.HashPassword(spec.Password),
                        FullName = spec.FullName,
                        PhoneNumber = spec.Phone,
                        Email = spec.Email,
                        IsActive = true
                    };
                    user.UserRoles.Add(new UserRole { UserId = user.Id, RoleId = adminRole.Id });
                    await context.Users.AddAsync(user);
                    await context.SaveChangesAsync();
                }

                // Đồng bộ quyền phân hệ
                context.UserPermissions.RemoveRange(user.UserPermissions);
                var allowCustomerView = spec.AllowedUrls.Any(u => u.Equals("/UserAdmin/Customers", StringComparison.OrdinalIgnoreCase));

                foreach (var p in allDbPerms)
                {
                    bool isGranted = spec.Modules.Contains(p.ModuleGroup, StringComparer.OrdinalIgnoreCase)
                                     || (allowCustomerView && p.ModuleGroup.Equals("USER", StringComparison.OrdinalIgnoreCase) && p.Action.Equals("VIEW", StringComparison.OrdinalIgnoreCase))
                                     || (spec.Modules.Contains("POS", StringComparer.OrdinalIgnoreCase) && p.ModuleGroup.Equals("ORDER", StringComparison.OrdinalIgnoreCase) && p.Action.Equals("CREATE", StringComparison.OrdinalIgnoreCase));

                    user.UserPermissions.Add(new UserPermission
                    {
                        UserId = user.Id,
                        PermissionId = p.Id,
                        IsGranted = isGranted,
                        AssignedAt = DateTimeOffset.UtcNow
                    });
                }

                // Đồng bộ danh sách đầu mục menu được hiển thị trên Sidebar cho từng Admin con
                var oldMenuItems = await context.UserMenuItems.Where(um => um.UserId == user.Id).ToListAsync();
                if (oldMenuItems.Count > 0)
                {
                    context.UserMenuItems.RemoveRange(oldMenuItems);
                }

                foreach (var mi in sidebarItems)
                {
                    bool isMenuAllowed = mi.Url != "#" &&
                        spec.AllowedUrls.Any(u => string.Equals(u, mi.Url, StringComparison.OrdinalIgnoreCase));

                    context.UserMenuItems.Add(new UserMenuItem
                    {
                        UserId = user.Id,
                        MenuItemId = mi.Id,
                        IsAllowed = isMenuAllowed,
                        AssignedAt = DateTimeOffset.UtcNow
                    });
                }

                await context.SaveChangesAsync();
            }

            context.AuditLogs.Add(new AuditLog
            {
                TableName = "user_menu_items",
                RecordId = subAdminsV2Key,
                Action = subAdminsV2Key,
                ChangedAt = DateTimeOffset.UtcNow,
                NewValues = "Khởi tạo phân quyền chi tiết đầu mục menu cho admin1, admin2."
            });
            await context.SaveChangesAsync();
        }

        private static async Task MigrateExistingMedicinesAndCategoriesToBakeryAsync(ApplicationDbContext context)
        {
            // 1. CẬP NHẬT TẤT CẢ CATEGORIES SANG DANH MỤC TIỆM BÁNH HƯƠNG CAKE
            var allCategories = await context.Categories.ToListAsync();
            foreach (var c in allCategories)
            {
                var slug = (c.Slug ?? "").ToLower().Trim();
                var name = (c.Name ?? "").ToLower().Trim();
                string? newName = null;
                string? newSlug = null;

                if (slug == "thuoc-khang-sinh" || name.Contains("kháng sinh") || name.Contains("kháng khuẩn"))
                {
                    newName = "Bánh Sinh Nhật & Bánh Kem Tiệc";
                    newSlug = "banh-sinh-nhat-kem-tiec";
                }
                else if (slug == "thuoc-tim-mach" || name.Contains("tim mạch") || name.Contains("huyết áp"))
                {
                    newName = "Bánh Mì Châu Âu & Sourdough";
                    newSlug = "banh-mi-chau-au";
                }
                else if (slug == "thuoc-ke-don" || name.Contains("kê đơn"))
                {
                    newName = "Bánh Kem Sinh Nhật";
                    newSlug = "banh-kem-sinh-nhat";
                }
                else if (slug == "thuoc-khong-ke-don" || name.Contains("không kê đơn"))
                {
                    newName = "Bánh Mousse & Cheesecake";
                    newSlug = "banh-mousse-cheesecake";
                }
                else if (slug == "thuc-pham-chuc-nang" || name.Contains("chức năng"))
                {
                    newName = "Bánh Mì & Pastry Nướng Nóng";
                    newSlug = "banh-mi-pastry";
                }
                else if (slug == "dung-cu-y-te" || slug == "thiet-bi-y-te" || name.Contains("y tế") || name.Contains("dụng cụ") || name.Contains("thiết bị"))
                {
                    newName = "Bánh Cupcake & Mini Cake";
                    newSlug = "cupcake-mini-cake";
                }
                else if (slug == "my-pham" || name.Contains("mỹ phẩm"))
                {
                    newName = "Bánh Quy & Bánh Trà Chiều";
                    newSlug = "banh-quy-tra-chieu";
                }
                else if (slug == "giam-dau-ha-sot" || name.Contains("giảm đau") || name.Contains("hạ sốt"))
                {
                    newName = "Bánh Bông Lan & Bánh Cuộn";
                    newSlug = "banh-bong-lan-cuon";
                }
                else if (name.Contains("thuốc") || slug.Contains("thuoc") || name.Contains("dược") || slug.Contains("duoc") || name.Contains("pharma"))
                {
                    newName = "Bánh Tráng Miệng & Dessert Hảo Hạng";
                    newSlug = "banh-trang-mieng-dessert";
                }

                if (newName != null && newSlug != null)
                {
                    c.Name = newName;
                    bool slugTaken = allCategories.Any(other => other.Id != c.Id && string.Equals(other.Slug, newSlug, StringComparison.OrdinalIgnoreCase));
                    if (!slugTaken)
                    {
                        c.Slug = newSlug;
                        c.NodePath = "/" + newSlug;
                    }
                }
            }
            await context.SaveChangesAsync();

            // 2. CHỈ CHUYỂN ĐỔI CÁC BẢN GHI CÒN TÊN/THÀNH PHẦN THUỐC CŨ — TUYỆT ĐỐI KHÔNG GHI ĐÈ BÁNH ADMIN ĐÃ LƯU
            var allMedicines = await context.Medicines.ToListAsync();
            foreach (var med in allMedicines)
            {
                var n = (med.Name ?? "").ToLower();
                var c = (med.Code ?? "").ToUpper();
                var ing = (med.ActiveIngredient ?? "").ToLower();

                bool isLegacyDrug =
                    n.Contains("augmentin") || n.Contains("amlodipin") || n.Contains("panadol") ||
                    n.Contains("paracetamol") || n.Contains("amoxicillin") || n.Contains("omeprazol") ||
                    n.Contains("berberin") || n.Contains("boganic") || n.Contains("efferalgan") ||
                    n.Contains("tiffy") || n.Contains("povidine") || n.Contains("sát trùng") ||
                    n.Contains("cồn") || n.Contains("khẩu trang") || n.Contains("cerave") ||
                    n.Contains("dưỡng ẩm") || n.Contains("cefixim") || n.Contains("aspirin") ||
                    n.Contains("ibuprofen") || n.Contains("cipro") || n.Contains("maalox") ||
                    n.Contains("thuốc") || n.Contains("dược") || n.Contains("kháng") ||
                    ing.Contains("paracetamol") || ing.Contains("amoxicillin") || ing.Contains("mg");

                if (!isLegacyDrug)
                {
                    if (string.IsNullOrWhiteSpace(med.ImageUrl))
                    {
                        med.ImageUrl = "https://images.unsplash.com/photo-1578985545062-69928b1d9587?auto=format&fit=crop&w=600&q=80";
                    }
                    continue;
                }

                if (n.Contains("augmentin") || c.Contains("AUGM") || c.Contains("AUG"))
                {
                    med.Name = "Bánh New York Cheesecake Dâu Tây Đà Lạt";
                    med.ActiveIngredient = "Kem phô mai Philadelphia nướng nhiệt thấp, mứt dâu tây tươi Đà Lạt thủ công, đế bánh quy bơ thơm bùi";
                    med.Indications = "Bánh phô mai nướng thơm ngậy, vị chua nhẹ thanh mát của dâu tươi, thích hợp tiệc sinh nhật & kỷ niệm";
                    med.DosageForm = "Ổ tròn 16cm (4-6 người)";
                    med.PackagingSpec = "Hộp giấy kraft sang trọng kèm dao nến";
                    med.Manufacturer = "Bếp Bánh Tươi Hương Cake Patisserie";
                    med.OriginCountry = "Việt Nam";
                    med.RegistrationNo = "CAKE-HN-007";
                    med.ImageUrl = "https://images.unsplash.com/photo-1563729784474-d77dbb933a9e?auto=format&fit=crop&w=600&q=80";
                    med.IsPrescription = false;
                }
                else if (n.Contains("amlodipin") || c.Contains("AMLO"))
                {
                    med.Name = "Bánh Sừng Bò Croissant Bơ Pháp Elle & Vire";
                    med.ActiveIngredient = "Bột mì hữu cơ Pháp hảo hạng, bơ tảng Elle & Vire 84% béo, ủ men tự nhiên chậm 48 giờ";
                    med.Indications = "Vỏ ngàn lớp giòn rụm béo ngậy, ruột bánh tổ ong mềm mượt, nướng mới thơm nức mỗi sáng";
                    med.DosageForm = "Cái lớn (95g)";
                    med.PackagingSpec = "Túi giấy kraft bảo quản bánh giòn";
                    med.Manufacturer = "Bếp Bánh Tươi Hương Cake Patisserie";
                    med.OriginCountry = "Chuẩn công thức Pháp";
                    med.RegistrationNo = "CAKE-HN-008";
                    med.ImageUrl = "https://images.unsplash.com/photo-1555507036-ab1f4038808a?auto=format&fit=crop&w=600&q=80";
                    med.IsPrescription = false;
                }
                else if (n.Contains("panadol") || c.Contains("PANA") || n.Contains("paracetamol extra"))
                {
                    med.Name = "Hộp Bánh Macaron Pháp 6 Vị Hảo Hạng";
                    med.ActiveIngredient = "Bột hạnh nhân Mỹ, nhân ganache quả mọng, socola Bỉ, vani, matcha Nhật, chanh vàng";
                    med.Indications = "Hộp quà tặng Macaron đầy màu sắc, lớp vỏ xốp dẻo giòn tan, nhân tan chảy ngọt ngào";
                    med.DosageForm = "Hộp 6 chiếc";
                    med.PackagingSpec = "Hộp quà tặng ngăn trong suốt sang trọng";
                    med.Manufacturer = "Bếp Bánh Tươi Hương Cake Patisserie";
                    med.OriginCountry = "Việt Nam";
                    med.RegistrationNo = "CAKE-HN-009";
                    med.ImageUrl = "https://images.unsplash.com/photo-1563729784474-d77dbb933a9e?auto=format&fit=crop&w=600&q=80";
                    med.IsPrescription = false;
                }
                else if (n.Contains("paracetamol") || c.Contains("PARA"))
                {
                    med.Name = "Bánh Kem Bắp Hoàng Gia (Hương Cake Signature)";
                    med.ActiveIngredient = "Bắp Mỹ tươi ngon, kem phô mai Mascarpone, cốt bông lan vani thơm mềm, hạnh nhân rang bơ";
                    med.Indications = "Vị ngọt thanh tao tự nhiên của bắp Mỹ, hòa quyện kem phô mai béo dịu không ngọt gắt";
                    med.DosageForm = "Ổ tròn 18cm (6-8 người)";
                    med.PackagingSpec = "Hộp giấy kraft cao cấp kèm dao & nến";
                    med.Manufacturer = "Bếp Bánh Tươi Hương Cake Patisserie";
                    med.OriginCountry = "Việt Nam (Nguyên liệu Pháp & New Zealand)";
                    med.RegistrationNo = "CAKE-HN-001";
                    med.ImageUrl = "https://images.unsplash.com/photo-1578985545062-69928b1d9587?auto=format&fit=crop&w=600&q=80";
                    med.IsPrescription = false;
                }
                else if (n.Contains("amoxicillin") || c.Contains("AMOX"))
                {
                    med.Name = "Bánh Tiramisu Ý Mascarpone Cà Phê";
                    med.ActiveIngredient = "Phô mai Mascarpone Ý Galbani, bánh Ladyfinger cà phê Espresso rang xay, bột cacao nguyên chất";
                    med.Indications = "Hương vị nồng nàn quyến rũ chuẩn Ý, lớp kem mát lạnh tan ngay đầu lưỡi, đắng ngọt hài hòa";
                    med.DosageForm = "Ổ vuông 16cm (4-6 người)";
                    med.PackagingSpec = "Hộp mica trong suốt buộc ruy băng lụa";
                    med.Manufacturer = "Bếp Bánh Tươi Hương Cake Patisserie";
                    med.OriginCountry = "Nguyên liệu Mascarpone Ý";
                    med.RegistrationNo = "CAKE-HN-002";
                    med.ImageUrl = "https://images.unsplash.com/photo-1571877227200-a0d98ea607e9?auto=format&fit=crop&w=600&q=80";
                    med.IsPrescription = false;
                }
                else if (n.Contains("omeprazol") || c.Contains("OMEP"))
                {
                    med.Name = "Bánh Red Velvet Kem Phô Mai Tươi";
                    med.ActiveIngredient = "Cốt bánh nhung đỏ cacao nguyên chất, kem tươi Cream Cheese Anchor New Zealand thơm ngậy";
                    med.Indications = "Sắc đỏ quý phái lãng mạn cho ngày kỷ niệm và sinh nhật, hòa quyện kem chua ngọt đặc trưng";
                    med.DosageForm = "Ổ tròn 18cm (6-8 người)";
                    med.PackagingSpec = "Hộp tròn sang trọng kèm dao nến";
                    med.Manufacturer = "Bếp Bánh Tươi Hương Cake Patisserie";
                    med.OriginCountry = "Việt Nam";
                    med.RegistrationNo = "CAKE-HN-003";
                    med.ImageUrl = "https://images.unsplash.com/photo-1586788680434-30d324b2d46f?auto=format&fit=crop&w=600&q=80";
                    med.IsPrescription = false;
                }
                else if (n.Contains("berberin") || c.Contains("BERB") || c.Contains("BBER"))
                {
                    med.Name = "Bánh Mousse Xoài Chanh Dây Nhiệt Đới";
                    med.ActiveIngredient = "Xoài Cát Chu tươi ngọt, chanh dây Đà Lạt chua thanh, kem tươi Whipping Elle & Vire Pháp";
                    med.Indications = "Bánh mousse hoa quả thanh mát chua ngọt nhiệt đới, kết cấu mềm mịn tan trong miệng";
                    med.DosageForm = "Ổ tròn 18cm (6-8 người)";
                    med.PackagingSpec = "Hộp giấy kraft kèm túi giữ nhiệt";
                    med.Manufacturer = "Bếp Bánh Tươi Hương Cake Patisserie";
                    med.OriginCountry = "Việt Nam";
                    med.RegistrationNo = "CAKE-HN-004";
                    med.ImageUrl = "https://images.unsplash.com/photo-1563729784474-d77dbb933a9e?auto=format&fit=crop&w=600&q=80";
                    med.IsPrescription = false;
                }
                else if (n.Contains("boganic") || c.Contains("BOGA"))
                {
                    med.Name = "Bánh Truffle Socola Đậm Vị Bỉ (70% Cacao)";
                    med.ActiveIngredient = "Socola Bỉ Callebaut 70%, ganache socola đen bóng mịn, cốt chiffon mềm mượt";
                    med.Indications = "Đậm đà hương vị cacao Bỉ nguyên chất, đắng nhẹ tinh tế, món quà hoàn hảo cho người yêu socola";
                    med.DosageForm = "Ổ tròn 18cm (6-8 người)";
                    med.PackagingSpec = "Hộp quà socola cao cấp kèm thiệp";
                    med.Manufacturer = "Bếp Bánh Tươi Hương Cake Patisserie";
                    med.OriginCountry = "Nguyên liệu Socola Bỉ";
                    med.RegistrationNo = "CAKE-HN-005";
                    med.ImageUrl = "https://images.unsplash.com/photo-1578985545062-69928b1d9587?auto=format&fit=crop&w=600&q=80";
                    med.IsPrescription = false;
                }
                else if (n.Contains("efferalgan") || c.Contains("EFRA"))
                {
                    med.Name = "Bánh Mousse Phúc Bồn Tử (Raspberry Mousse)";
                    med.ActiveIngredient = "Quả mâm xôi phúc bồn tử tươi Đà Lạt, kem tươi Whipping Pháp, cốt bông lan hạnh nhân";
                    med.Indications = "Màu hồng pastel quyến rũ, hương quả mọng chua ngọt thanh tao cuốn hút";
                    med.DosageForm = "Ổ tròn 16cm (4-6 người)";
                    med.PackagingSpec = "Hộp tròn nắp trong suốt sang trọng";
                    med.Manufacturer = "Bếp Bánh Tươi Hương Cake Patisserie";
                    med.OriginCountry = "Việt Nam";
                    med.RegistrationNo = "CAKE-HN-010";
                    med.ImageUrl = "https://images.unsplash.com/photo-1565958011703-44f9829ba187?auto=format&fit=crop&w=600&q=80";
                    med.IsPrescription = false;
                }
                else if (n.Contains("tiffy") || c.Contains("TIFF"))
                {
                    med.Name = "Bánh Su Kem Vani Madagascar Giòn Rụm";
                    med.ActiveIngredient = "Vỏ su xù craquelin giòn bùi, nhân kem sữa tươi hạt vani Madagascar béo thơm";
                    med.Indications = "Vỏ giòn rụm bên ngoài, nhân kem béo ngậy mát lạnh bên trong bùng nổ vị giác";
                    med.DosageForm = "Hộp 4 chiếc";
                    med.PackagingSpec = "Hộp giấy kraft có cửa sổ";
                    med.Manufacturer = "Bếp Bánh Tươi Hương Cake Patisserie";
                    med.OriginCountry = "Việt Nam";
                    med.RegistrationNo = "CAKE-HN-011";
                    med.ImageUrl = "https://images.unsplash.com/photo-1509440159596-0249088772ff?auto=format&fit=crop&w=600&q=80";
                    med.IsPrescription = false;
                }
                else if (n.Contains("povidine") || c.Contains("POVI") || n.Contains("sát trùng") || n.Contains("cồn"))
                {
                    med.Name = "Bánh Mì Hoa Cúc Pháp Bơ Mật Ong";
                    med.ActiveIngredient = "Bột mì hảo hạng, bơ Pháp thơm lừng, mật ong hoa nhãn, nước hoa cam tự nhiên";
                    med.Indications = "Thớ bánh dai mềm vàng ươm, thơm lừng hương hoa cam và mật ong";
                    med.DosageForm = "Ổ lớn (300g)";
                    med.PackagingSpec = "Túi bao bì hàn nhiệt kín giữ ẩm";
                    med.Manufacturer = "Bếp Bánh Tươi Hương Cake Patisserie";
                    med.OriginCountry = "Việt Nam";
                    med.RegistrationNo = "CAKE-HN-012";
                    med.ImageUrl = "https://images.unsplash.com/photo-1509440159596-0249088772ff?auto=format&fit=crop&w=600&q=80";
                    med.IsPrescription = false;
                }
                else if (n.Contains("khẩu trang") || c.Contains("MASK") || c.Contains("KHAU"))
                {
                    med.Name = "Bánh Bông Lan Trứng Muối Chà Bông Phô Mai";
                    med.ActiveIngredient = "Cốt bông lan mềm ẩm, sốt phô mai béo ngậy, trứng muối nướng rượu mai quế lộ, chà bông gà cay";
                    med.Indications = "Vị mặn ngọt bùi béo kết hợp hoàn hảo, món bánh mặn ăn vặt và ăn sáng được yêu thích nhất";
                    med.DosageForm = "Hộp vuông (500g)";
                    med.PackagingSpec = "Hộp nhựa nắp trong suốt cao cấp";
                    med.Manufacturer = "Bếp Bánh Tươi Hương Cake Patisserie";
                    med.OriginCountry = "Việt Nam";
                    med.RegistrationNo = "CAKE-HN-006";
                    med.ImageUrl = "https://images.unsplash.com/photo-1563729784474-d77dbb933a9e?auto=format&fit=crop&w=600&q=80";
                    med.IsPrescription = false;
                }
                else if (n.Contains("cerave") || c.Contains("CERV") || n.Contains("dưỡng ẩm"))
                {
                    med.Name = "Bánh Tart Trứng Nướng Bồ Đào Nha";
                    med.ActiveIngredient = "Vỏ ngàn lớp giòn rụm bơ Pháp, nhân trứng sữa nướng caramel vàng óng thơm ngậy";
                    med.Indications = "Món bánh tart nướng thơm lừng chuẩn vị Bồ Đào Nha, ăn nóng giòn rụm ngọt ngào";
                    med.DosageForm = "Set 4 chiếc";
                    med.PackagingSpec = "Hộp đựng giữ nhiệt";
                    med.Manufacturer = "Bếp Bánh Tươi Hương Cake Patisserie";
                    med.OriginCountry = "Việt Nam";
                    med.RegistrationNo = "CAKE-HN-013";
                    med.ImageUrl = "https://images.unsplash.com/photo-1509440159596-0249088772ff?auto=format&fit=crop&w=600&q=80";
                    med.IsPrescription = false;
                }
                else if (n.Contains("cefixim"))
                {
                    med.Name = "Bánh Pain au Chocolat Socola Pháp";
                    med.ActiveIngredient = "Bột ngàn lớp bơ Pháp thơm lừng, 2 thanh socola nguyên chất Callebaut giòn tan";
                    med.Indications = "Bánh ngọt kinh điển nước Pháp, vỏ giòn xốp thơm lừng mùi bơ tươi";
                    med.DosageForm = "Cái lớn (85g)";
                    med.PackagingSpec = "Túi giấy thực phẩm";
                    med.Manufacturer = "Bếp Bánh Tươi Hương Cake Patisserie";
                    med.OriginCountry = "Pháp";
                    med.RegistrationNo = "CAKE-HN-014";
                    med.ImageUrl = "https://images.unsplash.com/photo-1555507036-ab1f4038808a?auto=format&fit=crop&w=600&q=80";
                    med.IsPrescription = false;
                }
                else if (n.Contains("aspirin"))
                {
                    med.Name = "Bánh Cupcake Kem Tươi Dâu Tây Đà Lạt";
                    med.ActiveIngredient = "Cốt vanilla mềm xốp, kem bơ tươi bông nhẹ, quả dâu tây tươi mọng";
                    med.Indications = "Bánh mini xinh xắn cho tiệc trà chiều, liên hoan và họp mặt bạn bè";
                    med.DosageForm = "Hộp 6 cái";
                    med.PackagingSpec = "Hộp giấy có khay định hình";
                    med.Manufacturer = "Bếp Bánh Tươi Hương Cake Patisserie";
                    med.OriginCountry = "Việt Nam";
                    med.RegistrationNo = "CAKE-HN-015";
                    med.ImageUrl = "https://images.unsplash.com/photo-1576618148400-f54bed99fcfd?auto=format&fit=crop&w=600&q=80";
                    med.IsPrescription = false;
                }
                else if (n.Contains("ibuprofen") || c.Contains("IBUP"))
                {
                    med.Name = "Bánh Croissant Hạnh Nhân Bơ Tươi";
                    med.ActiveIngredient = "Bánh sừng bò nướng 2 lần, nhân kem hạnh nhân frangipane thơm bùi, phủ hạnh nhân lát";
                    med.Indications = "Bánh ngọt thơm phức giòn rụm đặc biệt được yêu thích tại Hương Cake";
                    med.DosageForm = "Cái lớn (110g)";
                    med.PackagingSpec = "Túi giấy kraft bảo quản";
                    med.Manufacturer = "Bếp Bánh Tươi Hương Cake Patisserie";
                    med.OriginCountry = "Việt Nam";
                    med.RegistrationNo = "CAKE-HN-016";
                    med.ImageUrl = "https://images.unsplash.com/photo-1555507036-ab1f4038808a?auto=format&fit=crop&w=600&q=80";
                    med.IsPrescription = false;
                }
                else if (n.Contains("cipro") || c.Contains("CIPRO"))
                {
                    med.Name = "Bánh Danish Đào Vàng Nướng Hạnh Nhân";
                    med.ActiveIngredient = "Vỏ bánh ngàn lớp bơ Pháp, đào vàng tươi mọng ngâm syrup, sốt custard vani mịn màng";
                    med.Indications = "Sự kết hợp tuyệt vời giữa vị ngọt mát của trái đào và độ béo giòn của bánh nướng";
                    med.DosageForm = "Cái (90g)";
                    med.PackagingSpec = "Túi giấy bảo quản";
                    med.Manufacturer = "Bếp Bánh Tươi Hương Cake Patisserie";
                    med.OriginCountry = "Việt Nam";
                    med.RegistrationNo = "CAKE-HN-017";
                    med.ImageUrl = "https://images.unsplash.com/photo-1509440159596-0249088772ff?auto=format&fit=crop&w=600&q=80";
                    med.IsPrescription = false;
                }
                else if (n.Contains("maalox") || c.Contains("MAAL"))
                {
                    med.Name = "Bánh Mì Baguette Truyền Thống Kiểu Pháp";
                    med.ActiveIngredient = "Bột mì lên men tự nhiên, nước tinh khiết, men bánh tươi, muối biển";
                    med.Indications = "Vỏ giòn rụm màu cánh gián, ruột bánh mềm dai thơm ngát mùi men tự nhiên";
                    med.DosageForm = "Ổ dài (250g)";
                    med.PackagingSpec = "Túi giấy dài bảo quản";
                    med.Manufacturer = "Bếp Bánh Tươi Hương Cake Patisserie";
                    med.OriginCountry = "Chuẩn hương vị Pháp";
                    med.RegistrationNo = "CAKE-HN-018";
                    med.ImageUrl = "https://images.unsplash.com/photo-1509440159596-0249088772ff?auto=format&fit=crop&w=600&q=80";
                    med.IsPrescription = false;
                }
                else if (n.Contains("thuốc") || n.Contains("dược") || n.Contains("kháng") || n.Contains("viên") || 
                         ing.Contains("paracetamol") || ing.Contains("amoxicillin") || ing.Contains("mg") ||
                         (med.Manufacturer != null && (med.Manufacturer.Contains("Dược") || med.Manufacturer.Contains("DHG") || med.Manufacturer.Contains("GSK"))) ||
                         (med.RegistrationNo != null && (med.RegistrationNo.StartsWith("VD-") || med.RegistrationNo.StartsWith("VN-") || med.RegistrationNo.StartsWith("TB-"))))
                {
                    med.Name = "Bánh Mousse Chanh Leo Phô Mai Tươi";
                    med.ActiveIngredient = "Cốt chiffon mềm nhẹ, kem phô mai béo thanh, sốt chanh leo tươi nguyên chất";
                    med.Indications = "Bánh tươi nướng thơm ngon mỗi ngày tại Bếp Bánh Hương Cake Patisserie";
                    med.DosageForm = "Hộp / Ổ bánh";
                    med.PackagingSpec = "Hộp bánh Hương Cake cao cấp";
                    med.Manufacturer = "Bếp Bánh Tươi Hương Cake Patisserie";
                    med.OriginCountry = "Việt Nam";
                    med.RegistrationNo = "CAKE-HN-020";
                    med.ImageUrl = "https://images.unsplash.com/photo-1578985545062-69928b1d9587?auto=format&fit=crop&w=600&q=80";
                    med.IsPrescription = false;
                }

                // Chỉ điền ảnh mặc định nếu sản phẩm hoàn toàn chưa có ảnh (giữ nguyên mọi ảnh /images/medicines/... Admin đã tải lên)
                if (string.IsNullOrWhiteSpace(med.ImageUrl))
                {
                    med.ImageUrl = "https://images.unsplash.com/photo-1578985545062-69928b1d9587?auto=format&fit=crop&w=600&q=80";
                }

                // BẢO ĐẢM 100% THÀNH PHẦN VÀ THUỘC TÍNH KHÔNG CÒN TỪ NGỮ Y DƯỢC
                var cleanIng = (med.ActiveIngredient ?? "").ToLower();
                if (cleanIng.Contains("mg") || cleanIng.Contains("viên") || cleanIng.Contains("paracetamol") || 
                    cleanIng.Contains("acid") || cleanIng.Contains("kháng") || cleanIng.Contains("dược") || 
                    cleanIng.Contains("điều trị") || cleanIng.Contains("tác dụng") || cleanIng.Contains("liều") || 
                    cleanIng.Contains("nhôm") || cleanIng.Contains("magnesi") || cleanIng.Contains("caffeine") ||
                    cleanIng.Contains("hydroclorid") || cleanIng.Contains("sulfa") || cleanIng.Contains("thuốc"))
                {
                    med.ActiveIngredient = "100% bơ lạt Pháp Elle & Vire, kem tươi whipping Anchor New Zealand, bột mì hữu cơ thượng hạng, trứng gà tươi và vani tự nhiên";
                }

                if (string.IsNullOrWhiteSpace(med.Indications) || med.Indications.Contains("thuốc") || med.Indications.Contains("điều trị") || med.Indications.Contains("chỉ định") || med.Indications.Contains("bệnh"))
                {
                    med.Indications = "Bánh tươi nướng mới mỗi ngày từ nguyên liệu bơ sữa nhập khẩu cao cấp, thơm ngậy ngọt ngào, chuẩn vị bánh ngọt Pháp.";
                }

                if (string.IsNullOrWhiteSpace(med.PackagingSpec) || med.PackagingSpec.Contains("vỉ") || med.PackagingSpec.Contains("ống") || med.PackagingSpec.Contains("viên"))
                {
                    med.PackagingSpec = "Hộp giấy kraft cao cấp kèm dao nến";
                }

                if (string.IsNullOrWhiteSpace(med.DosageForm) || med.DosageForm.Contains("viên") || med.DosageForm.Contains("nén") || med.DosageForm.Contains("nang"))
                {
                    med.DosageForm = "Ổ bánh chuẩn tiệm (18cm)";
                }

                if (med.RegistrationNo != null && (med.RegistrationNo.StartsWith("VD-") || med.RegistrationNo.StartsWith("VN-") || med.RegistrationNo.StartsWith("TB-")))
                {
                    med.RegistrationNo = $"CAKE-HN-{Math.Abs(med.Code?.GetHashCode() ?? 100) % 900 + 100}";
                }
            }
            await context.SaveChangesAsync();

            // 3. CẬP NHẬT TẤT CẢ ĐƠN VỊ TÍNH (MEDICINE_UNITS)
            var allUnits = await context.MedicineUnits.ToListAsync();
            foreach (var u in allUnits)
            {
                var uName = (u.UnitName ?? "").Trim();
                if (uName == "Viên") u.UnitName = "Cái";
                else if (uName == "Vỉ") u.UnitName = "Hộp (4 cái)";
                else if (uName == "Lọ" || uName.Contains("Lá»")) u.UnitName = "Hộp Bánh";
                else if (uName == "Chai") u.UnitName = "Hũ Bánh / Chai Trà";
                else if (uName == "Tuýp") u.UnitName = "Hũ Kem";
                else if (uName == "Gói") u.UnitName = "Túi Bánh";
                else if (uName == "Ống") u.UnitName = "Hũ Mini";
                else if (uName == "Thùng") u.UnitName = "Thùng Bánh";
            }
            await context.SaveChangesAsync();

            // 4. CẬP NHẬT CẢNH BÁO TƯƠNG TÁC THÀNH TƯ VẤN DỊ ỨNG & KẾT HỢP BÁNH
            var allInteractions = await context.DrugInteractions.ToListAsync();
            foreach (var inter in allInteractions)
            {
                if (inter.WarningTitle.Contains("NSAID") || inter.WarningTitle.Contains("Aspirin") || inter.WarningTitle.Contains("CHỐNG CHỈ ĐỊNH"))
                {
                    inter.WarningTitle = "LƯU Ý DỊ ỨNG: Bánh Chứa Thành Phần Hạnh Nhân & Các Loại Hạt";
                    inter.WarningMessage = "Sản phẩm chứa bột hạnh nhân nghiền mịn và hạt dinh dưỡng cao cấp. Khách hàng có tiền sử dị ứng hạt cần lưu ý khi lựa chọn.";
                    inter.MechanismDescription = "Protein trong các loại hạt cây có thể kích hoạt phản ứng nhạy cảm ở khách hàng có cơ địa dị ứng.";
                    inter.ClinicalManagement = "Khuyến nghị nhân viên tư vấn đổi sang các dòng bánh Chiffon hoặc Bông lan không chứa hạt.";
                }
                else if (inter.WarningTitle.Contains("Maalox") || inter.WarningTitle.Contains("Ciprofloxacin") || inter.WarningTitle.Contains("CẢNH BÁO NGUY HIỂM"))
                {
                    inter.WarningTitle = "KHUYẾN CÁO BẢO QUẢN: Bánh Kem Tươi & Bánh Mousse Nhiệt Độ Mát";
                    inter.WarningMessage = "Bánh làm từ kem tươi Whipping Cream và phô mai Mascarpone cần bảo quản trong tủ mát từ 2°C - 6°C và thưởng thức trong vòng 48 giờ.";
                    inter.MechanismDescription = "Kem tươi động vật nguyên chất không dùng phụ gia bảo quản, giữ trọn hương vị tự nhiên tốt nhất khi bảo quản lạnh.";
                    inter.ClinicalManagement = "Luôn giao bánh kèm túi giữ nhiệt và đá gel lạnh để đảm bảo chất lượng tuyệt đối.";
                }
                else if (inter.WarningTitle.Contains("Paracetamol") || inter.WarningTitle.Contains("Ibuprofen") || inter.WarningTitle.Contains("Nguy cơ"))
                {
                    inter.WarningTitle = "TƯ VẤN KHẨU VỊ: Bánh Ngọt Đi Kèm Trà Chiều Thanh Nhẹ";
                    inter.WarningMessage = "Các dòng bánh phô mai đậm vị như Tiramisu hay Cheesecake sẽ ngon nhất khi dùng kèm tách trà đen Earl Grey ấm nóng.";
                    inter.MechanismDescription = "Vị chát nhẹ của trà giúp cân bằng độ béo ngậy của kem phô mai, kích thích vị giác trọn vẹn.";
                    inter.ClinicalManagement = "Gợi ý khách hàng thưởng thức bánh cùng set trà hoa quả hoặc trà thảo mộc tự nhiên.";
                }
                else if (inter.WarningTitle.Contains("Omeprazol") || inter.WarningTitle.Contains("pH dạ dày"))
                {
                    inter.WarningTitle = "LƯU Ý THỰC PHẨM: Dòng Bánh Dành Cho Khách Hàng Ăn Kiêng (Keto/Healthy)";
                    inter.WarningMessage = "Bánh làm từ bột hạnh nhân và đường ăn kiêng tự nhiên Isomalt, phù hợp cho người ăn kiêng hoặc kiểm soát đường.";
                    inter.MechanismDescription = "Sử dụng đường ăn kiêng củ cải tự nhiên không làm tăng đột ngột chỉ số đường huyết.";
                    inter.ClinicalManagement = "Gợi ý dòng sản phẩm Healthy cho khách hàng có nhu cầu kiểm soát calo và vóc dáng.";
                }
            }
            await context.SaveChangesAsync();

            // 5. CẬP NHẬT ĐƠN ĐẶT BÁNH THEO MẪU (PRESCRIPTION SUBMISSIONS)
            var allSubs = await context.PrescriptionSubmissions.ToListAsync();
            foreach (var sub in allSubs)
            {
                if (sub.DoctorDiagnosis != null && (sub.DoctorDiagnosis.Contains("Viêm") || sub.DoctorDiagnosis.Contains("Trào ngược") || sub.DoctorDiagnosis.Contains("bác sĩ")))
                {
                    sub.DoctorDiagnosis = "Bánh kem kỷ niệm sinh nhật 2 tầng hoa tươi pastel";
                }
                if (sub.HealthNotes != null && (sub.HealthNotes.Contains("thuốc") || sub.HealthNotes.Contains("khó nuốt") || sub.HealthNotes.Contains("toa")))
                {
                    sub.HealthNotes = "Khách yêu cầu kem phô mai Mascarpone ít ngọt, nến số và giao hàng trước 18h00.";
                }
                if (sub.PharmacistNotes != null && (sub.PharmacistNotes.Contains("Dược sĩ") || sub.PharmacistNotes.Contains("Augmentin") || sub.PharmacistNotes.Contains("Omeprazol")))
                {
                    sub.PharmacistNotes = "Bếp trưởng Hương Cake đã xác nhận đơn: Cốt bánh Tiramisu & hoa quả tươi làm mới trong ngày.";
                }
            }
            await context.SaveChangesAsync();

            // 6. CẬP NHẬT TẤT CẢ PAGES SANG THƯƠNG HIỆU HƯƠNG CAKE
            var allPages = await context.Pages.ToListAsync();
            foreach (var p in allPages)
            {
                var pSlug = (p.Slug ?? "").ToLower();
                var pTitle = (p.Title ?? "").ToLower();
                var pContent = (p.Content ?? "").ToLower();

                if (pSlug.Contains("he-thong") || pSlug.Contains("nha-thuoc") || pTitle.Contains("nhà thuốc") || pContent.Contains("nhà thuốc") || pContent.Contains("dược sĩ"))
                {
                    p.Title = "Hệ Thống Tiệm Bánh Hương Cake Patisserie Toàn Quốc";
                    p.Content = @"<p class='mb-3'>Chào mừng bạn đến với hệ thống tiệm bánh tươi cao cấp <strong>Hương Cake Bakery &amp; Patisserie</strong>. Tự hào là điểm hẹn ngọt ngào của những tín đồ đam mê bánh ngọt phong cách Pháp, chúng tôi sẵn sàng phục vụ tại các chi nhánh:</p>
<ul class='list-unstyled d-flex flex-column gap-2 mb-4'>
    <li><i class='bi bi-geo-alt-fill text-danger me-2'></i><strong>Chi nhánh 1 (Trụ sở chính):</strong> 125 Phố Huế, Q. Hai Bà Trưng, Hà Nội - Hotline: 0902 345 678</li>
    <li><i class='bi bi-geo-alt-fill text-danger me-2'></i><strong>Chi nhánh 2:</strong> 48 Tràng Tiền, Q. Hoàn Kiếm, Hà Nội - Hotline: 0918 765 432</li>
    <li><i class='bi bi-geo-alt-fill text-danger me-2'></i><strong>Chi nhánh 3:</strong> 86 Nguyễn Trãi, P. Bến Thành, Quận 1, TP. Hồ Chí Minh - Hotline: 0903 888 999</li>
    <li><i class='bi bi-geo-alt-fill text-danger me-2'></i><strong>Chi nhánh 4:</strong> 152 Bạch Đằng, Q. Hải Châu, Đà Nẵng - Hotline: 0977 555 444</li>
</ul>
<p class='mb-2'>Toàn bộ các tiệm bánh đều mở cửa từ <strong>06:30 đến 22:30</strong> hàng ngày, phục vụ bánh tươi nướng mới nóng hổi mỗi sáng, tiệc trà chiều thư thái và thiết kế bánh sinh nhật theo yêu cầu trong 2-4 giờ.</p>";
                    p.IsPublished = true;
                }
                else if (pSlug.Contains("giay-phep") || pSlug.Contains("gpp") || pTitle.Contains("gpp") || pContent.Contains("gpp") || pTitle.Contains("giới thiệu"))
                {
                    p.Title = "Giới Thiệu Hương Cake & Tiêu Chuẩn Vệ Sinh An Toàn Thực Phẩm HACCP";
                    p.Content = @"<p class='mb-3'><strong>Hương Cake Bakery &amp; Patisserie</strong> được sáng lập với tình yêu mãnh liệt dành cho nghệ thuật làm bánh thủ công cao cấp kiểu Pháp. Chúng tôi cam kết mang đến những sản phẩm bánh tinh túy, thanh lành và trọn vẹn yêu thương.</p>
<p class='mb-3'>Toàn bộ quy trình nhào bột, ủ men lạnh và nướng bánh đều tuân thủ nghiêm ngặt tiêu chuẩn vệ sinh an toàn thực phẩm <strong>HACCP &amp; ISO 22000</strong>. 100% nguyên liệu sử dụng là bơ lạt động vật nhập khẩu Elle &amp; Vire (Pháp), Cream Cheese Anchor (New Zealand) và Socola Callebaut (Bỉ), tuyệt đối không sử dụng chất bảo quản công nghiệp hoặc đường hóa học.</p>";
                    p.IsPublished = true;
                }
                else if (pSlug.Contains("doi-tra") || pTitle.Contains("đổi trả"))
                {
                    p.Title = "Chính Sách Đổi Trả & Đảm Bảo Bánh Tươi Trong Ngày";
                    p.Content = @"<p>Hương Cake cam kết 100% bánh nướng tươi mới mỗi sáng từ nguyên liệu bơ sữa nhập khẩu cao cấp. Hỗ trợ đổi mới hoặc hoàn tiền ngay lập tức nếu bánh không đạt độ tươi ngon theo cam kết hoặc phát sinh sự cố trong quá trình vận chuyển.</p>";
                    p.IsPublished = true;
                }
                else if (pTitle.Contains("thuốc") || pContent.Contains("thuốc") || pContent.Contains("dược"))
                {
                    p.Title = "Tiệm Bánh Hương Cake - Hương Vị Ngọt Ngào Trọn Vẹn Yêu Thương";
                    p.Content = @"<p>Bếp Bánh Tươi Hương Cake mang đến những chiếc bánh sinh nhật nghệ thuật, bánh mousse thanh mát và bánh mì pastry nướng mới giòn rụm mỗi ngày.</p>";
                    p.IsPublished = true;
                }
            }
            await context.SaveChangesAsync();

            // Đảm bảo có page he-thong-tiem-banh nếu chưa có
            if (!await context.Pages.AnyAsync(p => p.Slug == "he-thong-tiem-banh"))
            {
                await context.Pages.AddAsync(new Page
                {
                    Title = "Hệ Thống Tiệm Bánh Hương Cake Patisserie Toàn Quốc",
                    Slug = "he-thong-tiem-banh",
                    Content = @"<p class='mb-3'>Chào mừng bạn đến với hệ thống tiệm bánh tươi cao cấp <strong>Hương Cake Bakery &amp; Patisserie</strong>. Tự hào là điểm hẹn ngọt ngào của những tín đồ đam mê bánh ngọt phong cách Pháp, chúng tôi sẵn sàng phục vụ tại các chi nhánh:</p>
<ul class='list-unstyled d-flex flex-column gap-2 mb-4'>
    <li><i class='bi bi-geo-alt-fill text-danger me-2'></i><strong>Chi nhánh 1 (Trụ sở chính):</strong> 125 Phố Huế, Q. Hai Bà Trưng, Hà Nội - Hotline: 0902 345 678</li>
    <li><i class='bi bi-geo-alt-fill text-danger me-2'></i><strong>Chi nhánh 2:</strong> 48 Tràng Tiền, Q. Hoàn Kiếm, Hà Nội - Hotline: 0918 765 432</li>
    <li><i class='bi bi-geo-alt-fill text-danger me-2'></i><strong>Chi nhánh 3:</strong> 86 Nguyễn Trãi, P. Bến Thành, Quận 1, TP. Hồ Chí Minh - Hotline: 0903 888 999</li>
    <li><i class='bi bi-geo-alt-fill text-danger me-2'></i><strong>Chi nhánh 4:</strong> 152 Bạch Đằng, Q. Hải Châu, Đà Nẵng - Hotline: 0977 555 444</li>
</ul>
<p class='mb-2'>Toàn bộ các tiệm bánh đều mở cửa từ <strong>06:30 đến 22:30</strong> hàng ngày, phục vụ bánh tươi nướng mới nóng hổi mỗi sáng, tiệc trà chiều thư thái và thiết kế bánh sinh nhật theo yêu cầu trong 2-4 giờ.</p>",
                    IsPublished = true,
                    PublishedAt = DateTimeOffset.UtcNow
                });
                await context.SaveChangesAsync();
            }

            // 7. CẬP NHẬT TẤT CẢ ARTICLES SANG CẨM NANG LÀM BÁNH HƯƠNG CAKE
            var allArticles = await context.Articles.ToListAsync();
            foreach (var a in allArticles)
            {
                var aSlug = (a.Slug ?? "").ToLower();
                var aTitle = (a.Title ?? "").ToLower();
                var aContent = (a.Content ?? "").ToLower();

                if (aSlug.Contains("paracetamol") || aTitle.Contains("paracetamol") || aTitle.Contains("giảm đau") || aContent.Contains("paracetamol"))
                {
                    a.Title = "Bí Quyết Làm Bánh Croissant Bơ Pháp Chuẩn Ngàn Lớp Thơm Ngon Tại Nhà";
                    a.Slug = "bi-quyet-lam-banh-croissant";
                    a.Summary = "Khám phá kỹ thuật cán bơ lạnh tảng và ủ men chậm tạo nên thớ bánh tổ ong giòn rụm béo ngậy chuẩn phong cách Pháp.";
                    a.Content = "Để có mẻ croissant đạt chuẩn, thợ làm bánh cần chú ý nhiệt độ bơ luôn giữ ở mức 16-18°C và thời gian ủ bột lạnh tối thiểu 24 tiếng. Bánh nướng ở 200°C trong 15 phút đầu để tạo lớp vỏ nở xốp hoàn hảo...";
                    a.ThumbnailUrl = "https://images.unsplash.com/photo-1555507036-ab1f4038808a?auto=format&fit=crop&w=600&q=80";
                    a.AuthorName = "Bếp Trưởng Hương Cake";
                    a.IsPublished = true;
                }
                else if (aSlug.Contains("khang-sinh") || aTitle.Contains("kháng sinh") || aContent.Contains("kháng sinh"))
                {
                    a.Title = "Nghệ Thuật Kết Hợp Hương Vị: Bánh Ngọt Và Trà Chiều Anh Quốc";
                    a.Slug = "banh-ngot-va-tra-chieu";
                    a.Summary = "Gợi ý chọn loại trà đen Earl Grey hay trà hoa cúc thanh nhẹ đi kèm từng dòng bánh Tiramisu, Mousse hoa quả hay Tart trứng.";
                    a.Content = "Sự kết hợp giữa vị ngọt béo ngậy của kem phô mai và vị chát nhẹ tinh tế của trà tạo nên sự cân bằng hoàn mỹ cho buổi tiệc trà chiều quý phái...";
                    a.ThumbnailUrl = "https://images.unsplash.com/photo-1517256064527-09c73fc73e38?auto=format&fit=crop&w=600&q=80";
                    a.AuthorName = "Chuyên Gia Ẩm Thực Hương Cake";
                    a.IsPublished = true;
                }
                else if (aSlug.Contains("tieu-duong") || aTitle.Contains("đái tháo đường") || aTitle.Contains("tiểu đường") || aContent.Contains("tiểu đường"))
                {
                    a.Title = "Dòng Bánh Ăn Kiêng Healthy: Ít Đường, Giàu Chất Xơ Cùng Bột Hạnh Nhân";
                    a.Slug = "dong-banh-an-kieng-healthy";
                    a.Summary = "Thưởng thức bánh ngọt không lo tăng cân với công thức bột nguyên cám, đường ăn kiêng Isomalt và trái cây tươi tự nhiên.";
                    a.Content = "Hương Cake tự hào ra mắt bộ sưu tập bánh Healthy Keto và Eat Clean dành riêng cho người theo lối sống lành mạnh và giữ gìn vóc dáng...";
                    a.ThumbnailUrl = "https://images.unsplash.com/photo-1509440159596-0249088772ff?auto=format&fit=crop&w=600&q=80";
                    a.AuthorName = "Bếp Trưởng Hương Cake";
                    a.IsPublished = true;
                }
            }
            await context.SaveChangesAsync();
        }

        private static async Task SeedCategoriesAsync(ApplicationDbContext context)
        {
            var cakeCategories = new List<Category>
            {
                new Category { Name = "Bánh Sinh Nhật & Bánh Kem Tiệc", Slug = "banh-sinh-nhat-kem-tiec", NodePath = "/banh-sinh-nhat-kem-tiec", IsActive = true },
                new Category { Name = "Bánh Mì Châu Âu & Sourdough", Slug = "banh-mi-chau-au", NodePath = "/banh-mi-chau-au", IsActive = true },
                new Category { Name = "Bánh Kem Sinh Nhật", Slug = "banh-kem-sinh-nhat", NodePath = "/banh-kem-sinh-nhat", IsActive = true },
                new Category { Name = "Bánh Mousse & Cheesecake", Slug = "banh-mousse-cheesecake", NodePath = "/banh-mousse-cheesecake", IsActive = true },
                new Category { Name = "Bánh Mì & Pastry Nướng Nóng", Slug = "banh-mi-pastry", NodePath = "/banh-mi-pastry", IsActive = true },
                new Category { Name = "Bánh Cupcake & Mini Cake", Slug = "cupcake-mini-cake", NodePath = "/cupcake-mini-cake", IsActive = true },
                new Category { Name = "Bánh Quy & Bánh Trà Chiều", Slug = "banh-quy-tra-chieu", NodePath = "/banh-quy-tra-chieu", IsActive = true },
                new Category { Name = "Bánh Theo Mùa & Dịp Lễ", Slug = "banh-theo-mua", NodePath = "/banh-theo-mua", IsActive = true }
            };

            foreach (var cat in cakeCategories)
            {
                if (!await context.Categories.AnyAsync(c => c.Slug == cat.Slug))
                {
                    await context.Categories.AddAsync(cat);
                }
            }
            await context.SaveChangesAsync();
        }

        private static async Task SeedSuppliersAsync(ApplicationDbContext context)
        {
            var suppliers = new List<Supplier>
            {
                new Supplier
                {
                    SupplierCode = "SUP-FONTERRA",
                    Name = "Công Ty Bơ Sữa New Zealand (Fonterra / Anchor)",
                    TaxCode = "1800156801",
                    Phone = "02838298526",
                    Email = "anchor.vietnam@fonterra.com",
                    Address = "Tòa nhà Mplaza, 39 Lê Duẩn, Bến Nghé, Quận 1, TP. HCM",
                    IsActive = true
                },
                new Supplier
                {
                    SupplierCode = "SUP-PURATOS",
                    Name = "Nhà Cung Cấp Bột & Nguyên Liệu Bánh Puratos Grand-Place",
                    TaxCode = "0100108656",
                    Phone = "02436815277",
                    Email = "contact@puratosgrandplace.com",
                    Address = "KCN VSIP 1, Thuận An, Bình Dương",
                    IsActive = true
                },
                new Supplier
                {
                    SupplierCode = "SUP-ELLEVIRE",
                    Name = "Công Ty Bơ & Kem Sữa Pháp Elle & Vire Vietnam",
                    TaxCode = "0300819778",
                    Phone = "02838914330",
                    Email = "contact.vn@ellevire.com",
                    Address = "Số 10 Hàm Nghi, P. Bến Nghé, Quận 1, TP. Hồ Chí Minh",
                    IsActive = true
                },
                new Supplier
                {
                    SupplierCode = "SUP-CALLEBAUT",
                    Name = "Nhà Cung Cấp Socola Nguyên Liệu Bỉ Barry Callebaut",
                    TaxCode = "0312456789",
                    Phone = "02839123456",
                    Email = "sales.vn@barry-callebaut.com",
                    Address = "Khu Công Nghệ Cao, TP. Thủ Đức, TP. HCM",
                    IsActive = true
                },
                new Supplier
                {
                    SupplierCode = "SUP-DALATFARM",
                    Name = "Nông Trại Trái Cây Tươi Đà Lạt (Dâu Tây, Việt Quất)",
                    TaxCode = "5801234567",
                    Phone = "02633845678",
                    Email = "dalatfarm@huongcake.vn",
                    Address = "Đường Mai Anh Đào, Phường 8, TP. Đà Lạt, Lâm Đồng",
                    IsActive = true
                }
            };

            var supDhg = await context.Suppliers.FirstOrDefaultAsync(s => s.SupplierCode == "SUP-DHG");
            if (supDhg != null) { supDhg.Name = "Công Ty Bơ Sữa New Zealand (Fonterra / Anchor)"; supDhg.Email = "anchor.vietnam@fonterra.com"; }
            var supTra = await context.Suppliers.FirstOrDefaultAsync(s => s.SupplierCode == "SUP-TRA");
            if (supTra != null) { supTra.Name = "Nhà Cung Cấp Bột & Nguyên Liệu Bánh Puratos Grand-Place"; supTra.Email = "contact@puratosgrandplace.com"; }
            var supSan = await context.Suppliers.FirstOrDefaultAsync(s => s.SupplierCode == "SUP-SAN");
            if (supSan != null) { supSan.Name = "Công Ty Bơ & Kem Sữa Pháp Elle & Vire Vietnam"; supSan.Email = "contact.vn@ellevire.com"; }

            foreach (var sup in suppliers)
            {
                if (!await context.Suppliers.AnyAsync(s => s.SupplierCode == sup.SupplierCode))
                {
                    await context.Suppliers.AddAsync(sup);
                }
            }
            await context.SaveChangesAsync();
        }

        private static async Task SeedMedicinesAsync(ApplicationDbContext context)
        {
            // Không ghi đè dữ liệu bánh đã có mà Admin đã chỉnh sửa; chỉ bổ sung nếu mã bánh chưa tồn tại
            var catKeDon = await context.Categories.FirstOrDefaultAsync(c => c.Slug == "banh-sinh-nhat-kem-tiec" || c.Slug == "banh-kem-sinh-nhat") 
                ?? await context.Categories.FirstAsync();
            var catKhongKeDon = await context.Categories.FirstOrDefaultAsync(c => c.Slug == "banh-mousse-cheesecake") 
                ?? catKeDon;
            var catTpcn = await context.Categories.FirstOrDefaultAsync(c => c.Slug == "banh-mi-pastry") 
                ?? catKhongKeDon;
            var catYTe = await context.Categories.FirstOrDefaultAsync(c => c.Slug == "cupcake-mini-cake") 
                ?? catKhongKeDon;
            var catMyPham = await context.Categories.FirstOrDefaultAsync(c => c.Slug == "banh-quy-tra-chieu") 
                ?? catKhongKeDon;
            var catChauAu = await context.Categories.FirstOrDefaultAsync(c => c.Slug == "banh-mi-chau-au") 
                ?? catTpcn;

            var medicinesData = new List<(Medicine Med, List<MedicineUnit> Units, MedicineBatch Batch)>
            {
                // 1. Bánh Kem Bắp Hoàng Gia
                (
                    new Medicine
                    {
                        CategoryId = catKeDon.Id,
                        Code = "MED-PARA",
                        Name = "Bánh Kem Bắp Hoàng Gia (Hương Cake Signature)",
                        RegistrationNo = "CAKE-HN-001",
                        ActiveIngredient = "Bắp Mỹ tươi ngon, kem phô mai Mascarpone, cốt bông lan vani thơm mềm, hạnh nhân rang bơ",
                        DosageForm = "Ổ tròn 18cm (6-8 người)",
                        PackagingSpec = "Hộp giấy kraft cao cấp kèm dao & nến",
                        Manufacturer = "Bếp Bánh Tươi Hương Cake Patisserie",
                        OriginCountry = "Việt Nam (Nguyên liệu Pháp & New Zealand)",
                        ImageUrl = "https://images.unsplash.com/photo-1578985545062-69928b1d9587?auto=format&fit=crop&w=600&q=80",
                        IsPrescription = false,
                        IsActive = true
                    },
                    new List<MedicineUnit>
                    {
                        new MedicineUnit { UnitName = "Cái", ConversionRate = 1.0000m, IsBaseUnit = true, CostPrice = 500m, SalePrice = 1000m, Barcode = "8934567890011" },
                        new MedicineUnit { UnitName = "Hộp (4 cái)", ConversionRate = 10.0000m, IsBaseUnit = false, CostPrice = 5000m, SalePrice = 10000m, Barcode = "8934567890012" },
                        new MedicineUnit { UnitName = "Ổ Bánh", ConversionRate = 100.0000m, IsBaseUnit = false, CostPrice = 50000m, SalePrice = 95000m, Barcode = "8934567890013" }
                    },
                    new MedicineBatch
                    {
                        BatchNumber = "LOT-202601-001",
                        MfgDate = new DateTime(2026, 1, 10),
                        ExpDate = new DateTime(2028, 1, 10),
                        InitialQuantity = 5000m,
                        RemainingQuantity = 4800m,
                        PurchasePrice = 500m,
                        Status = "ACTIVE"
                    }
                ),

                // 2. Bánh Tiramisu Ý Mascarpone Cà Phê
                (
                    new Medicine
                    {
                        CategoryId = catKhongKeDon.Id,
                        Code = "MED-AMOX",
                        Name = "Bánh Tiramisu Ý Mascarpone Cà Phê",
                        RegistrationNo = "CAKE-HN-002",
                        ActiveIngredient = "Phô mai Mascarpone Ý Galbani, bánh Ladyfinger cà phê Espresso rang xay, bột cacao nguyên chất",
                        DosageForm = "Ổ vuông 16cm (4-6 người)",
                        PackagingSpec = "Hộp mica trong suốt buộc ruy băng lụa",
                        Manufacturer = "Bếp Bánh Tươi Hương Cake Patisserie",
                        OriginCountry = "Nguyên liệu Mascarpone Ý",
                        ImageUrl = "https://images.unsplash.com/photo-1571877227200-a0d98ea607e9?auto=format&fit=crop&w=600&q=80",
                        IsPrescription = false,
                        IsActive = true
                    },
                    new List<MedicineUnit>
                    {
                        new MedicineUnit { UnitName = "Cái", ConversionRate = 1.0000m, IsBaseUnit = true, CostPrice = 1200m, SalePrice = 2000m, Barcode = "8934567890021" },
                        new MedicineUnit { UnitName = "Hộp (4 cái)", ConversionRate = 10.0000m, IsBaseUnit = false, CostPrice = 12000m, SalePrice = 19000m, Barcode = "8934567890022" },
                        new MedicineUnit { UnitName = "Ổ Bánh", ConversionRate = 100.0000m, IsBaseUnit = false, CostPrice = 120000m, SalePrice = 180000m, Barcode = "8934567890023" }
                    },
                    new MedicineBatch
                    {
                        BatchNumber = "LOT-202602-002",
                        MfgDate = new DateTime(2026, 2, 15),
                        ExpDate = new DateTime(2029, 2, 15),
                        InitialQuantity = 2000m,
                        RemainingQuantity = 1950m,
                        PurchasePrice = 1200m,
                        Status = "ACTIVE"
                    }
                ),

                // 3. Bánh Red Velvet Kem Phô Mai Tươi
                (
                    new Medicine
                    {
                        CategoryId = catKeDon.Id,
                        Code = "MED-OMEP",
                        Name = "Bánh Red Velvet Kem Phô Mai Tươi",
                        RegistrationNo = "CAKE-HN-003",
                        ActiveIngredient = "Cốt bánh nhung đỏ cacao nguyên chất, kem tươi Cream Cheese Anchor New Zealand thơm ngậy",
                        DosageForm = "Ổ tròn 18cm (6-8 người)",
                        PackagingSpec = "Hộp tròn sang trọng kèm dao nến",
                        Manufacturer = "Bếp Bánh Tươi Hương Cake Patisserie",
                        OriginCountry = "Việt Nam",
                        ImageUrl = "https://images.unsplash.com/photo-1586788680434-30d324b2d46f?auto=format&fit=crop&w=600&q=80",
                        IsPrescription = false,
                        IsActive = true
                    },
                    new List<MedicineUnit>
                    {
                        new MedicineUnit { UnitName = "Cái", ConversionRate = 1.0000m, IsBaseUnit = true, CostPrice = 1000m, SalePrice = 1800m, Barcode = "8934567890031" },
                        new MedicineUnit { UnitName = "Hộp Bánh", ConversionRate = 14.0000m, IsBaseUnit = false, CostPrice = 14000m, SalePrice = 25000m, Barcode = "8934567890032" }
                    },
                    new MedicineBatch
                    {
                        BatchNumber = "LOT-202603-003",
                        MfgDate = new DateTime(2026, 3, 1),
                        ExpDate = new DateTime(2028, 3, 1),
                        InitialQuantity = 1000m,
                        RemainingQuantity = 920m,
                        PurchasePrice = 1000m,
                        Status = "ACTIVE"
                    }
                ),

                // 4. Bánh Mousse Xoài Chanh Dây Nhiệt Đới
                (
                    new Medicine
                    {
                        CategoryId = catKhongKeDon.Id,
                        Code = "MED-BBER",
                        Name = "Bánh Mousse Xoài Chanh Dây Nhiệt Đới",
                        RegistrationNo = "CAKE-HN-004",
                        ActiveIngredient = "Xoài Cát Chu tươi ngọt, chanh dây Đà Lạt chua thanh, kem tươi Whipping Elle & Vire Pháp",
                        DosageForm = "Ổ tròn 18cm (6-8 người)",
                        PackagingSpec = "Hộp giấy kraft kèm túi giữ nhiệt",
                        Manufacturer = "Bếp Bánh Tươi Hương Cake Patisserie",
                        OriginCountry = "Việt Nam",
                        ImageUrl = "https://images.unsplash.com/photo-1563729784474-d77dbb933a9e?auto=format&fit=crop&w=600&q=80",
                        IsPrescription = false,
                        IsActive = true
                    },
                    new List<MedicineUnit>
                    {
                        new MedicineUnit { UnitName = "Cái", ConversionRate = 1.0000m, IsBaseUnit = true, CostPrice = 300m, SalePrice = 600m, Barcode = "8934567890041" },
                        new MedicineUnit { UnitName = "Hộp Bánh", ConversionRate = 100.0000m, IsBaseUnit = false, CostPrice = 30000m, SalePrice = 55000m, Barcode = "8934567890042" }
                    },
                    new MedicineBatch
                    {
                        BatchNumber = "LOT-202601-004",
                        MfgDate = new DateTime(2026, 1, 20),
                        ExpDate = new DateTime(2029, 1, 20),
                        InitialQuantity = 3000m,
                        RemainingQuantity = 2900m,
                        PurchasePrice = 300m,
                        Status = "ACTIVE"
                    }
                ),

                // 5. Bánh Truffle Socola Đậm Vị Bỉ (70% Cacao)
                (
                    new Medicine
                    {
                        CategoryId = catKhongKeDon.Id,
                        Code = "MED-BOGA",
                        Name = "Bánh Truffle Socola Đậm Vị Bỉ (70% Cacao)",
                        RegistrationNo = "CAKE-HN-005",
                        ActiveIngredient = "Socola Bỉ Callebaut 70%, ganache socola đen bóng mịn, cốt chiffon mềm mượt",
                        DosageForm = "Ổ tròn 18cm (6-8 người)",
                        PackagingSpec = "Hộp quà socola cao cấp kèm thiệp",
                        Manufacturer = "Bếp Bánh Tươi Hương Cake Patisserie",
                        OriginCountry = "Nguyên liệu Socola Bỉ",
                        ImageUrl = "https://images.unsplash.com/photo-1578985545062-69928b1d9587?auto=format&fit=crop&w=600&q=80",
                        IsPrescription = false,
                        IsActive = true
                    },
                    new List<MedicineUnit>
                    {
                        new MedicineUnit { UnitName = "Cái", ConversionRate = 1.0000m, IsBaseUnit = true, CostPrice = 1500m, SalePrice = 2500m, Barcode = "8934567890051" },
                        new MedicineUnit { UnitName = "Hộp (4 cái)", ConversionRate = 10.0000m, IsBaseUnit = false, CostPrice = 15000m, SalePrice = 24000m, Barcode = "8934567890052" },
                        new MedicineUnit { UnitName = "Ổ Bánh", ConversionRate = 50.0000m, IsBaseUnit = false, CostPrice = 75000m, SalePrice = 120000m, Barcode = "8934567890053" }
                    },
                    new MedicineBatch
                    {
                        BatchNumber = "LOT-202602-005",
                        MfgDate = new DateTime(2026, 2, 1),
                        ExpDate = new DateTime(2028, 2, 1),
                        InitialQuantity = 1500m,
                        RemainingQuantity = 1450m,
                        PurchasePrice = 1500m,
                        Status = "ACTIVE"
                    }
                ),

                // 6. Bánh Bông Lan Trứng Muối Chà Bông Phô Mai
                (
                    new Medicine
                    {
                        CategoryId = catTpcn.Id,
                        Code = "MED-KHAU",
                        Name = "Bánh Bông Lan Trứng Muối Chà Bông Phô Mai",
                        RegistrationNo = "CAKE-HN-006",
                        ActiveIngredient = "Cốt bông lan mềm ẩm, sốt phô mai béo ngậy, trứng muối nướng rượu mai quế lộ, chà bông gà cay",
                        DosageForm = "Hộp vuông (500g)",
                        PackagingSpec = "Hộp nhựa nắp trong suốt cao cấp",
                        Manufacturer = "Bếp Bánh Tươi Hương Cake Patisserie",
                        OriginCountry = "Việt Nam",
                        ImageUrl = "https://images.unsplash.com/photo-1563729784474-d77dbb933a9e?auto=format&fit=crop&w=600&q=80",
                        IsPrescription = false,
                        IsActive = true
                    },
                    new List<MedicineUnit>
                    {
                        new MedicineUnit { UnitName = "Cái", ConversionRate = 1.0000m, IsBaseUnit = true, CostPrice = 500m, SalePrice = 1000m, Barcode = "8934567890061" },
                        new MedicineUnit { UnitName = "Hộp Bánh", ConversionRate = 50.0000m, IsBaseUnit = false, CostPrice = 25000m, SalePrice = 45000m, Barcode = "8934567890062" }
                    },
                    new MedicineBatch
                    {
                        BatchNumber = "LOT-202601-006",
                        MfgDate = new DateTime(2026, 1, 5),
                        ExpDate = new DateTime(2031, 1, 5),
                        InitialQuantity = 10000m,
                        RemainingQuantity = 9800m,
                        PurchasePrice = 500m,
                        Status = "ACTIVE"
                    }
                ),

                // 7. Bánh Mì Hoa Cúc Pháp Bơ Mật Ong
                (
                    new Medicine
                    {
                        CategoryId = catTpcn.Id,
                        Code = "MED-POVI",
                        Name = "Bánh Mì Hoa Cúc Pháp Bơ Mật Ong",
                        RegistrationNo = "CAKE-HN-012",
                        ActiveIngredient = "Bột mì hảo hạng, bơ Pháp thơm lừng, mật ong hoa nhãn, nước hoa cam tự nhiên",
                        DosageForm = "Ổ lớn (300g)",
                        PackagingSpec = "Túi bao bì hàn nhiệt kín giữ ẩm",
                        Manufacturer = "Bếp Bánh Tươi Hương Cake Patisserie",
                        OriginCountry = "Việt Nam",
                        ImageUrl = "https://images.unsplash.com/photo-1509440159596-0249088772ff?auto=format&fit=crop&w=600&q=80",
                        IsPrescription = false,
                        IsActive = true
                    },
                    new List<MedicineUnit>
                    {
                        new MedicineUnit { UnitName = "Ổ Bánh", ConversionRate = 1.0000m, IsBaseUnit = true, CostPrice = 8000m, SalePrice = 15000m, Barcode = "8934567890071" }
                    },
                    new MedicineBatch
                    {
                        BatchNumber = "LOT-202603-007",
                        MfgDate = new DateTime(2026, 3, 10),
                        ExpDate = new DateTime(2029, 3, 10),
                        InitialQuantity = 500m,
                        RemainingQuantity = 480m,
                        PurchasePrice = 8000m,
                        Status = "ACTIVE"
                    }
                ),

                // 8. Bánh Tart Trứng Nướng Bồ Đào Nha
                (
                    new Medicine
                    {
                        CategoryId = catYTe.Id,
                        Code = "MED-CERV",
                        Name = "Bánh Tart Trứng Nướng Bồ Đào Nha",
                        RegistrationNo = "CAKE-HN-013",
                        ActiveIngredient = "Vỏ ngàn lớp giòn rụm bơ Pháp, nhân trứng sữa nướng caramel vàng óng thơm ngậy",
                        DosageForm = "Set 4 chiếc",
                        PackagingSpec = "Hộp đựng giữ nhiệt",
                        Manufacturer = "Bếp Bánh Tươi Hương Cake Patisserie",
                        OriginCountry = "Việt Nam",
                        IsPrescription = false,
                        ImageUrl = "https://images.unsplash.com/photo-1509440159596-0249088772ff?auto=format&fit=crop&w=600&q=80",
                        IsActive = true
                    },
                    new List<MedicineUnit>
                    {
                        new MedicineUnit { UnitName = "Chiếc", ConversionRate = 1.0000m, IsBaseUnit = true, CostPrice = 250000m, SalePrice = 380000m, Barcode = "8934567890081" }
                    },
                    new MedicineBatch
                    {
                        BatchNumber = "LOT-202602-008",
                        MfgDate = new DateTime(2026, 2, 10),
                        ExpDate = new DateTime(2029, 2, 10),
                        InitialQuantity = 200m,
                        RemainingQuantity = 185m,
                        PurchasePrice = 250000m,
                        Status = "ACTIVE"
                    }
                )
            };

            foreach (var item in medicinesData)
            {
                if (!await context.Medicines.AnyAsync(m => m.Code == item.Med.Code))
                {
                    await context.Medicines.AddAsync(item.Med);
                    await context.SaveChangesAsync();

                    foreach (var u in item.Units)
                    {
                        u.MedicineId = item.Med.Id;
                        await context.MedicineUnits.AddAsync(u);
                    }

                    item.Batch.MedicineId = item.Med.Id;
                    await context.MedicineBatches.AddAsync(item.Batch);

                    await context.SaveChangesAsync();
                }
            }

            // Đồng bộ cập nhật Indications & Hương vị cho các sản phẩm bánh Hương Cake
            var medsToUpdate = await context.Medicines.ToListAsync();
            foreach (var m in medsToUpdate)
            {
                if (m.Code == "MED-PARA")
                    m.Indications = "Bánh kem bắp thơm ngọt ngậy, bắp Mỹ ngọt thanh, phô mai Mascarpone béo dịu, trang trí nến sinh nhật";
                else if (m.Code == "MED-AMOX")
                    m.Indications = "Bánh Tiramisu truyền thống Ý, cà phê Espresso thơm lừng, cacao đậm đà, phô mai béo ngậy";
                else if (m.Code == "MED-OMEP")
                    m.Indications = "Bánh nhung đỏ Red Velvet mềm mịn, sốt cream cheese béo chua ngọt hòa quyện, thích hợp kỷ niệm";
                else if (m.Code == "MED-BBER")
                    m.Indications = "Bánh mousse xoài chanh dây thanh mát, chua ngọt nhiệt đới, kem whipping Elle & Vire Pháp cao cấp";
                else if (m.Code == "MED-BOGA")
                    m.Indications = "Bánh socola truffle Callebaut 70% Bỉ đậm vị, đắng nhẹ hậu ngọt, món quà sang trọng";
                else if (m.Code == "MED-KHAU")
                    m.Indications = "Bánh phô mai nướng New York Cheesecake mềm mịn, mứt dâu tây Đà Lạt chua ngọt, thơm ngon";
                else if (m.Code == "MED-POVI")
                    m.Indications = "Bánh mì hoa cúc bơ Pháp thơm nức, sớ bánh dai mềm, mật ong hoa nhãn ngọt thanh";
                else if (m.Code == "MED-CERV")
                    m.Indications = "Bánh tart trứng nướng caramel vàng ruộm, vỏ ngàn lớp giòn tan chuẩn vị Bồ Đào Nha";
                else if (m.Code == "MED-PANA")
                    m.Indications = "Hộp Macaron Pháp 6 vị quả mọng, hạnh nhân, vani, socola bỉ, matcha thơm mát";
                else if (m.Code == "MED-TIFF")
                    m.Indications = "Bánh su kem vỏ giòn craquelin, nhân kem sữa hạt vani Madagascar béo thơm ngậy";
                else if (m.Code == "MED-MASK")
                    m.Indications = "Bánh bông lan trứng muối sốt phô mai béo ngậy, chà bông gà cay, trứng muối nướng bùi thơm";
                else if (m.Code == "MED-IBUP")
                    m.Indications = "Bánh sừng bò croissant bơ Pháp ngàn lớp thơm giòn, nướng tươi mới mỗi sáng";
                else if (m.Code == "MED-ASPI")
                    m.Indications = "Bánh cupcake vani phô mai dâu tây nhỏ xinh, thích hợp tiệc trà và quà tặng";
                else if (m.Code == "MED-CIPRO")
                    m.Indications = "Bánh Danish đan nướng đào vàng tươi và hạnh nhân bùi béo";
                else if (m.Code == "MED-MAAL")
                    m.Indications = "Bánh mì baguette vỏ giòn ruột mềm chuẩn kiểu Pháp, dùng kèm bơ mứt";
            }
            await context.SaveChangesAsync();

            // Bổ sung các dòng bánh nổi tiếng Hương Cake
            var newPopularMedicines = new List<(Medicine Med, List<MedicineUnit> Units, MedicineBatch Batch)>
            {
                // 1. Hộp Bánh Macaron Pháp 6 Vị
                (
                    new Medicine
                    {
                        CategoryId = catMyPham.Id,
                        Code = "MED-PANA",
                        Name = "Hộp Bánh Macaron Pháp 6 Vị Hảo Hạng",
                        RegistrationNo = "CAKE-HN-009",
                        ActiveIngredient = "Bột hạnh nhân Mỹ, nhân ganache quả mọng, socola Bỉ, vani, matcha Nhật, chanh vàng",
                        Indications = "Hộp quà tặng Macaron đầy màu sắc, lớp vỏ xốp dẻo giòn tan, nhân tan chảy ngọt ngào",
                        DosageForm = "Hộp 6 chiếc",
                        PackagingSpec = "Hộp quà tặng ngăn trong suốt sang trọng",
                        Manufacturer = "Bếp Bánh Tươi Hương Cake Patisserie",
                        OriginCountry = "Việt Nam",
                        ImageUrl = "https://images.unsplash.com/photo-1563729784474-d77dbb933a9e?auto=format&fit=crop&w=600&q=80",
                        IsPrescription = false,
                        IsActive = true
                    },
                    new List<MedicineUnit>
                    {
                        new MedicineUnit { UnitName = "Chiếc", ConversionRate = 1.0000m, IsBaseUnit = true, CostPrice = 1000m, SalePrice = 1500m, Barcode = "893500120011" },
                        new MedicineUnit { UnitName = "Hộp (4 cái)", ConversionRate = 12.0000m, IsBaseUnit = false, CostPrice = 12000m, SalePrice = 18000m, Barcode = "893500120012" },
                        new MedicineUnit { UnitName = "Hộp Quà (6 chiếc)", ConversionRate = 180.0000m, IsBaseUnit = false, CostPrice = 180000m, SalePrice = 260000m, Barcode = "893500120013" }
                    },
                    new MedicineBatch
                    {
                        BatchNumber = "LOT-202603-010",
                        MfgDate = new DateTime(2026, 3, 1),
                        ExpDate = new DateTime(2029, 3, 1),
                        InitialQuantity = 2000m,
                        RemainingQuantity = 1950m,
                        PurchasePrice = 1000m,
                        Status = "ACTIVE"
                    }
                ),

                // 2. Bánh Mousse Phúc Bồn Tử
                (
                    new Medicine
                    {
                        CategoryId = catKhongKeDon.Id,
                        Code = "MED-EFRA",
                        Name = "Bánh Mousse Phúc Bồn Tử (Raspberry Mousse)",
                        RegistrationNo = "CAKE-HN-010",
                        ActiveIngredient = "Quả mâm xôi phúc bồn tử tươi Đà Lạt, kem tươi Whipping Pháp, cốt bông lan hạnh nhân",
                        Indications = "Màu hồng pastel quyến rũ, hương quả mọng chua ngọt thanh tao cuốn hút",
                        DosageForm = "Ổ tròn 16cm (4-6 người)",
                        PackagingSpec = "Hộp tròn nắp trong suốt sang trọng",
                        Manufacturer = "Bếp Bánh Tươi Hương Cake Patisserie",
                        OriginCountry = "Việt Nam",
                        ImageUrl = "https://images.unsplash.com/photo-1565958011703-44f9829ba187?auto=format&fit=crop&w=600&q=80",
                        IsPrescription = false,
                        IsActive = true
                    },
                    new List<MedicineUnit>
                    {
                        new MedicineUnit { UnitName = "Phần", ConversionRate = 1.0000m, IsBaseUnit = true, CostPrice = 3500m, SalePrice = 4500m, Barcode = "893500120021" },
                        new MedicineUnit { UnitName = "Hộp (4 cái)", ConversionRate = 4.0000m, IsBaseUnit = false, CostPrice = 14000m, SalePrice = 18000m, Barcode = "893500120022" },
                        new MedicineUnit { UnitName = "Ổ Bánh", ConversionRate = 16.0000m, IsBaseUnit = false, CostPrice = 55000m, SalePrice = 68000m, Barcode = "893500120023" }
                    },
                    new MedicineBatch
                    {
                        BatchNumber = "LOT-202603-011",
                        MfgDate = new DateTime(2026, 3, 5),
                        ExpDate = new DateTime(2028, 3, 5),
                        InitialQuantity = 1500m,
                        RemainingQuantity = 1480m,
                        PurchasePrice = 3500m,
                        Status = "ACTIVE"
                    }
                ),

                // 3. Bánh New York Cheesecake Dâu Tây Đà Lạt
                (
                    new Medicine
                    {
                        CategoryId = catKeDon.Id,
                        Code = "MED-AUGM",
                        Name = "Bánh New York Cheesecake Dâu Tây Đà Lạt",
                        RegistrationNo = "CAKE-HN-007",
                        ActiveIngredient = "Kem phô mai Philadelphia nướng nhiệt thấp, mứt dâu tây tươi Đà Lạt thủ công, đế bánh quy bơ thơm bùi",
                        Indications = "Bánh phô mai nướng thơm ngậy, vị chua nhẹ thanh mát của dâu tươi, thích hợp tiệc sinh nhật & kỷ niệm",
                        DosageForm = "Ổ tròn 16cm (4-6 người)",
                        PackagingSpec = "Hộp giấy kraft sang trọng kèm dao nến",
                        Manufacturer = "Bếp Bánh Tươi Hương Cake Patisserie",
                        OriginCountry = "Việt Nam",
                        ImageUrl = "https://images.unsplash.com/photo-1563729784474-d77dbb933a9e?auto=format&fit=crop&w=600&q=80",
                        IsPrescription = false,
                        IsActive = true
                    },
                    new List<MedicineUnit>
                    {
                        new MedicineUnit { UnitName = "Miếng", ConversionRate = 1.0000m, IsBaseUnit = true, CostPrice = 14000m, SalePrice = 18000m, Barcode = "893500120031" },
                        new MedicineUnit { UnitName = "Hộp (4 cái)", ConversionRate = 7.0000m, IsBaseUnit = false, CostPrice = 95000m, SalePrice = 125000m, Barcode = "893500120032" },
                        new MedicineUnit { UnitName = "Ổ Bánh", ConversionRate = 14.0000m, IsBaseUnit = false, CostPrice = 190000m, SalePrice = 240000m, Barcode = "893500120033" }
                    },
                    new MedicineBatch
                    {
                        BatchNumber = "LOT-202603-012",
                        MfgDate = new DateTime(2026, 2, 20),
                        ExpDate = new DateTime(2028, 2, 20),
                        InitialQuantity = 1000m,
                        RemainingQuantity = 960m,
                        PurchasePrice = 14000m,
                        Status = "ACTIVE"
                    }
                ),

                // 4. Bánh Su Kem Vani Madagascar Giòn Rụm
                (
                    new Medicine
                    {
                        CategoryId = catYTe.Id,
                        Code = "MED-TIFF",
                        Name = "Bánh Su Kem Vani Madagascar Giòn Rụm",
                        RegistrationNo = "CAKE-HN-011",
                        ActiveIngredient = "Vỏ su xù craquelin giòn bùi, nhân kem sữa tươi hạt vani Madagascar béo thơm",
                        Indications = "Vỏ giòn rụm bên ngoài, nhân kem béo ngậy mát lạnh bên trong bùng nổ vị giác",
                        DosageForm = "Hộp 4 chiếc",
                        PackagingSpec = "Hộp giấy kraft có cửa sổ",
                        Manufacturer = "Bếp Bánh Tươi Hương Cake Patisserie",
                        OriginCountry = "Việt Nam",
                        ImageUrl = "https://images.unsplash.com/photo-1509440159596-0249088772ff?auto=format&fit=crop&w=600&q=80",
                        IsPrescription = false,
                        IsActive = true
                    },
                    new List<MedicineUnit>
                    {
                        new MedicineUnit { UnitName = "Chiếc", ConversionRate = 1.0000m, IsBaseUnit = true, CostPrice = 800m, SalePrice = 1200m, Barcode = "893500120041" },
                        new MedicineUnit { UnitName = "Hộp (4 cái)", ConversionRate = 4.0000m, IsBaseUnit = false, CostPrice = 3200m, SalePrice = 5000m, Barcode = "893500120042" },
                        new MedicineUnit { UnitName = "Hộp Bánh", ConversionRate = 100.0000m, IsBaseUnit = false, CostPrice = 80000m, SalePrice = 120000m, Barcode = "893500120043" }
                    },
                    new MedicineBatch
                    {
                        BatchNumber = "LOT-202603-013",
                        MfgDate = new DateTime(2026, 1, 15),
                        ExpDate = new DateTime(2029, 1, 15),
                        InitialQuantity = 2500m,
                        RemainingQuantity = 2400m,
                        PurchasePrice = 800m,
                        Status = "ACTIVE"
                    }
                )
            };

            foreach (var item in newPopularMedicines)
            {
                if (!await context.Medicines.AnyAsync(m => m.Code == item.Med.Code))
                {
                    await context.Medicines.AddAsync(item.Med);
                    await context.SaveChangesAsync();

                    foreach (var u in item.Units)
                    {
                        u.MedicineId = item.Med.Id;
                        await context.MedicineUnits.AddAsync(u);
                    }

                    item.Batch.MedicineId = item.Med.Id;
                    await context.MedicineBatches.AddAsync(item.Batch);

                    await context.SaveChangesAsync();
                }
            }
        }

        private static async Task SeedBannersAsync(ApplicationDbContext context)
        {
            const string bannerStudioV3Key = "SEED_BANNER_BAKERY_STUDIO_V3";
            if (!await context.Banners.AnyAsync())
            {
                await context.Banners.AddRangeAsync(
                    new Banner
                    {
                        Title = "Hương Vị Ngọt Ngào — Nướng Mới Mỗi Ngày ♡",
                        Subtitle = "BAKED FRESH • MADE WITH LOVE • HƯƠNG CAKE",
                        Description = "Từ những chiếc bánh kem dâu tây ngọt ngào đến bánh croissant ngàn lớp bơ Pháp & New Zealand, Hương Cake nướng trọn niềm vui vào từng lát bánh.",
                        ImageUrl = "https://images.unsplash.com/photo-1563729784474-d77dbb933a9e?auto=format&fit=crop&w=800&q=80",
                        TargetUrl = "#bestSellingSection",
                        ButtonText = "Khám Phá Menu Bánh",
                        BadgeText = "TIỆM BÁNH TƯƠI MỖI NGÀY",
                        Position = "HOME_HERO",
                        DisplayOrder = 1,
                        IsActive = true,
                        FontFamily = "Playfair Display",
                        TitleFontSize = 44,
                        SubtitleFontSize = 14,
                        DescriptionFontSize = 15,
                        TextAlign = "left",
                        FrameStyle = "modern-rounded",
                        BorderRadius = 26,
                        BorderWidth = 1,
                        BorderStyle = "solid",
                        BorderColor = "#F4E3DF",
                        BgColor = "pastel-blush",
                        BannerHeight = 420,
                        BannerWidth = "100%",
                        ImageHeight = 320,
                        ImageWidth = 100,
                        ImageFit = "cover",
                        ImageShape = "arch",
                        ImagePosition = "side",
                        LayoutType = "split_modern",
                        TextColor = "#3B2D2C",
                        SubtitleColor = "#E87A90",
                        DescriptionColor = "#7A6967",
                        ButtonBgColor = "#E87A90",
                        ButtonTextColor = "#FFFFFF"
                    },
                    new Banner
                    {
                        Title = "Đặt Bánh Sinh Nhật & Thiết Kế Theo Mẫu Riêng",
                        Subtitle = "DỊCH VỤ BÁNH THIẾT KẾ RIÊNG • HƯƠNG CAKE",
                        Description = "Gửi ảnh mẫu bánh mong muốn, lựa chọn hương vị và cốt bánh ít ngọt yêu thích. Nghệ nhân Hương Cake biến ý tưởng của bạn thành chiếc bánh hoàn mỹ nhất.",
                        ImageUrl = "https://images.unsplash.com/photo-1565958011703-44f9829ba187?auto=format&fit=crop&w=700&q=80",
                        TargetUrl = "#rxUploadModal",
                        ButtonText = "Đặt Bánh Theo Mẫu",
                        BadgeText = "TẶNG NẾN & MŨ SINH NHẬT",
                        Position = "HOME_PROMO",
                        DisplayOrder = 2,
                        IsActive = true,
                        FontFamily = "Playfair Display",
                        TitleFontSize = 28,
                        SubtitleFontSize = 13,
                        DescriptionFontSize = 14,
                        TextAlign = "left",
                        FrameStyle = "modern-rounded",
                        BorderRadius = 24,
                        BorderWidth = 1,
                        BorderStyle = "solid",
                        BorderColor = "#F4C4D0",
                        BgColor = "pastel-pink",
                        BannerHeight = 280,
                        BannerWidth = "100%",
                        ImageHeight = 220,
                        ImageWidth = 100,
                        ImageFit = "cover",
                        ImageShape = "rounded",
                        ImagePosition = "side",
                        LayoutType = "split_modern",
                        TextColor = "#3B2D2C",
                        SubtitleColor = "#D6687E",
                        DescriptionColor = "#7A6967",
                        ButtonBgColor = "#E87A90",
                        ButtonTextColor = "#FFFFFF"
                    },
                    new Banner
                    {
                        Title = "Bếp Trưởng Tư Vấn Chọn Bánh & Tiệc Trọn Gói",
                        Subtitle = "NGHỆ NHÂN LÀM BÁNH HƯƠNG CAKE",
                        Description = "Tư vấn vị bánh ít ngọt thanh, bánh eat-clean hạnh nhân hoặc setup bàn tiệc ngọt tea-break sang trọng cho doanh nghiệp & gia đình.",
                        ImageUrl = "https://images.unsplash.com/photo-1555507036-ab1f4038808a?auto=format&fit=crop&w=700&q=80",
                        TargetUrl = "#bestSellingSection",
                        ButtonText = "Xem Gợi Ý Bánh",
                        BadgeText = "TƯ VẤN MIỄN PHÍ 24/7",
                        Position = "HOME_RX",
                        DisplayOrder = 3,
                        IsActive = true,
                        FontFamily = "Plus Jakarta Sans",
                        TitleFontSize = 26,
                        SubtitleFontSize = 13,
                        DescriptionFontSize = 14,
                        TextAlign = "left",
                        FrameStyle = "card-shadow",
                        BorderRadius = 24,
                        BorderWidth = 1,
                        BorderStyle = "solid",
                        BorderColor = "#F8DAD2",
                        BgColor = "pastel-pink",
                        BannerHeight = 280,
                        BannerWidth = "100%",
                        ImageHeight = 220,
                        ImageWidth = 100,
                        ImageFit = "cover",
                        ImageShape = "rounded",
                        ImagePosition = "side",
                        LayoutType = "split_modern",
                        TextColor = "#4A2B29",
                        SubtitleColor = "#D6687E",
                        DescriptionColor = "#7A6967",
                        ButtonBgColor = "#E87A90",
                        ButtonTextColor = "#FFFFFF"
                    }
                );
                await context.SaveChangesAsync();
            }

            // Chuyển đổi một lần các banner cũ còn sót chữ/ảnh nhà thuốc sang Tiệm Bánh Hương Cake & giữ nguyên các sửa đổi của Admin về sau
            if (!await context.AuditLogs.AnyAsync(a => a.Action == bannerStudioV3Key))
            {
                var allBanners = await context.Banners.OrderBy(b => b.DisplayOrder).ToListAsync();
                foreach (var b in allBanners)
                {
                    var t = (b.Title ?? string.Empty).ToLower();
                    var d = (b.Description ?? string.Empty).ToLower();
                    var s = (b.Subtitle ?? string.Empty).ToLower();
                    var url = (b.TargetUrl ?? string.Empty).ToLower();
                    var img = (b.ImageUrl ?? string.Empty).ToLower();

                    if (t.Contains("thực phẩm chức năng") || d.Contains("thực phẩm chức năng") || url.Contains("thuc-pham-chuc-nang"))
                    {
                        b.Title = "Ưu Đãi Đặc Biệt — Giảm 20% Bánh Kem & Mousse";
                        b.Subtitle = "NGỌT NGÀO MỖI NGÀY • HƯƠNG CAKE";
                        b.Description = "Ưu đãi trực tiếp 20% cho bánh kem bắp, bánh New York Cheesecake dâu tây và hộp quà Macaron Pháp.";
                        b.ButtonText = "Xem Ưu Đãi Bánh";
                        b.BadgeText = "ƯU ĐÃI 20%";
                        b.TargetUrl = "/danh-muc/banh-kem-sinh-nhat";
                        b.BgColor = "pastel-pink";
                        b.TextColor = "#4A2B29";
                        b.SubtitleColor = "#D6687E";
                        b.DescriptionColor = "#7A6967";
                        b.ButtonBgColor = "#E87A90";
                        b.ButtonTextColor = "#FFFFFF";
                        b.ImageUrl = "https://images.unsplash.com/photo-1578985545062-69928b1d9587?auto=format&fit=crop&w=800&q=80";
                    }
                    else if (t.Contains("dược sĩ") || s.Contains("dược sĩ") || d.Contains("dược sĩ") || t.Contains("thuốc"))
                    {
                        b.Title = "Bếp Trưởng Tư Vấn Chọn Bánh Tận Tâm";
                        b.Subtitle = "NGHỆ NHÂN LÀM BÁNH HƯƠNG CAKE";
                        b.Description = "Tư vấn vị bánh ít ngọt, nguyên liệu an toàn không chất bảo quản và đặt bánh theo yêu cầu tiệc sinh nhật, cưới hỏi.";
                        b.ButtonText = "Đặt Bánh Ngay";
                        b.BadgeText = "TƯ VẤN 24/7";
                        b.TargetUrl = "#rxUploadModal";
                        b.BgColor = "cream-vanilla";
                        b.TextColor = "#3B2D2C";
                        b.SubtitleColor = "#E87A90";
                        b.DescriptionColor = "#7A6967";
                        b.ButtonBgColor = "#E87A90";
                        b.ButtonTextColor = "#FFFFFF";
                        b.ImageUrl = "https://images.unsplash.com/photo-1555507036-ab1f4038808a?auto=format&fit=crop&w=700&q=80";
                    }
                    else if (img.Contains("banner1") || img.Contains("banner2") || img.Contains("banner3") || img.Contains("banner_mychau_sample") || img.Contains("banner_5da0ba34") || img.Contains("banner_148cfe7c"))
                    {
                        b.ImageUrl = b.Position == "HOME_HERO"
                            ? "https://images.unsplash.com/photo-1563729784474-d77dbb933a9e?auto=format&fit=crop&w=800&q=80"
                            : "https://images.unsplash.com/photo-1565958011703-44f9829ba187?auto=format&fit=crop&w=700&q=80";
                    }

                    // Đảm bảo thông số kích thước và màu nút mặc định hợp lệ
                    if (b.TitleFontSize <= 0) b.TitleFontSize = b.Position == "HOME_HERO" ? 40 : 28;
                    if (b.SubtitleFontSize <= 0) b.SubtitleFontSize = 14;
                    if (b.DescriptionFontSize <= 0) b.DescriptionFontSize = 14;
                    if (b.BannerHeight <= 0) b.BannerHeight = b.Position == "HOME_HERO" ? 400 : 280;
                    if (string.IsNullOrWhiteSpace(b.BannerWidth)) b.BannerWidth = "100%";
                    if (b.ImageWidth <= 0) b.ImageWidth = 100;
                    if (string.IsNullOrWhiteSpace(b.ImageShape)) b.ImageShape = b.Position == "HOME_HERO" ? "arch" : "rounded";
                    if (string.IsNullOrWhiteSpace(b.TextAlign)) b.TextAlign = "left";
                    if (b.BorderRadius < 0) b.BorderRadius = 22;
                    if (string.IsNullOrWhiteSpace(b.BorderStyle)) b.BorderStyle = "solid";
                    if (string.IsNullOrWhiteSpace(b.BorderColor)) b.BorderColor = "#F4E3DF";
                    if (string.IsNullOrWhiteSpace(b.ButtonBgColor)) b.ButtonBgColor = "#E87A90";
                    if (string.IsNullOrWhiteSpace(b.ButtonTextColor)) b.ButtonTextColor = "#FFFFFF";
                }

                context.AuditLogs.Add(new AuditLog
                {
                    TableName = "banners",
                    RecordId = bannerStudioV3Key,
                    Action = bannerStudioV3Key,
                    ChangedAt = DateTimeOffset.UtcNow,
                    NewValues = "Chuẩn hóa banner sang Tiệm Bánh Hương Cake & khởi tạo thông số thiết kế."
                });
                await context.SaveChangesAsync();
            }

            // Đồng bộ bảng màu Hồng Phấn & Trắng cho các banner mặc định cũ (chỉ chạy một lần)
            const string bannerPinkV4Key = "SEED_BANNER_BAKERY_PINK_V4";
            if (!await context.AuditLogs.AnyAsync(a => a.Action == bannerPinkV4Key))
            {
                var banners = await context.Banners.OrderBy(b => b.DisplayOrder).ToListAsync();
                foreach (var b in banners)
                {
                    var img = (b.ImageUrl ?? string.Empty).ToLower();
                    var titleLower = (b.Title ?? string.Empty).ToLower();

                    // Thay các ảnh mẫu nhà thuốc cũ (Omni Pharmacy phone, vỉ thuốc...) sang ảnh bánh ngọt
                    if (img.Contains("banner_mychau") || img.Contains("banner1") || img.Contains("banner2") || img.Contains("banner3")
                        || img.Contains("179379") || img.Contains("179386"))
                    {
                        b.ImageUrl = b.Position == "HOME_HERO"
                            ? "https://images.unsplash.com/photo-1563729784474-d77dbb933a9e?auto=format&fit=crop&w=800&q=80"
                            : b.Position == "HOME_PROMO"
                                ? "https://images.unsplash.com/photo-1565958011703-44f9829ba187?auto=format&fit=crop&w=700&q=80"
                                : "https://images.unsplash.com/photo-1555507036-ab1f4038808a?auto=format&fit=crop&w=700&q=80";
                    }

                    // Đổi bảng màu xanh mint/emerald/ocean mặc định cũ sang Hồng Phấn & Trắng
                    if (b.BgColor is "gradient-mint" or "gradient-emerald" or "gradient-ocean" or "dark-luxury" || string.IsNullOrWhiteSpace(b.BgColor))
                    {
                        b.BgColor = b.DisplayOrder % 2 == 1 ? "pastel-blush" : "pastel-pink";
                        b.BorderColor = "#F4C4D0";
                        b.TextColor = "#3B2D2C";
                        b.SubtitleColor = "#E87A90";
                        b.DescriptionColor = "#7A6967";
                        b.ButtonBgColor = "#E87A90";
                        b.ButtonTextColor = "#FFFFFF";
                    }

                    if (titleLower.Contains("hương vị ngọt ngào") && b.Position == "HOME_HERO")
                    {
                        b.BgColor = "pastel-blush";
                        b.ButtonBgColor = "#E87A90";
                        b.ButtonTextColor = "#FFFFFF";
                    }
                }

                context.AuditLogs.Add(new AuditLog
                {
                    TableName = "banners",
                    RecordId = bannerPinkV4Key,
                    Action = bannerPinkV4Key,
                    ChangedAt = DateTimeOffset.UtcNow,
                    NewValues = "Chuẩn hóa giao diện banner mặc định sang tông Hồng Phấn & Trắng."
                });
                await context.SaveChangesAsync();
            }

            // Bước 4: Khởi tạo một lần đầy đủ 100% Banner giao diện (Bento 4 thẻ, Câu Chuyện Thương Hiệu, Ưu Đãi Cuối Trang)
            const string allSectionsV4Key = "SEED_BANNER_ALL_SECTIONS_V4";
            if (!await context.AuditLogs.AnyAsync(a => a.Action == allSectionsV4Key))
            {
                var existingBanners = await context.Banners.ToListAsync();

                // Chuẩn hóa TargetUrl cũ sang route thực tế
                foreach (var b in existingBanners)
                {
                    var url = (b.TargetUrl ?? string.Empty).Trim();
                    if (string.IsNullOrWhiteSpace(url) || url == "#")
                    {
                        b.TargetUrl = "/Home/Search";
                    }
                    else if (url.Equals("#rxUploadModal", StringComparison.OrdinalIgnoreCase))
                    {
                        b.TargetUrl = "/Home/CustomOrder";
                    }
                    else if (url.Equals("/About", StringComparison.OrdinalIgnoreCase))
                    {
                        b.TargetUrl = "/trang/gioi-thieu-huong-cake";
                    }
                    else if (url.StartsWith("/Category/", StringComparison.OrdinalIgnoreCase))
                    {
                        b.TargetUrl = "/danh-muc/" + url["/Category/".Length..];
                    }
                }

                if (!existingBanners.Any(b => string.Equals(b.Position, "HOME_BENTO", StringComparison.OrdinalIgnoreCase)))
                {
                    await context.Banners.AddRangeAsync(
                        new Banner
                        {
                            Title = "Start Your Day the Sweet Way ♡",
                            Subtitle = "MORNING PASTRY",
                            Description = "Bánh sừng bò croissant bơ Pháp giòn rụm, bánh mì brioche mềm mịn thơm lừng đánh thức năng lượng buổi sáng.",
                            ImageUrl = "https://images.unsplash.com/photo-1555507036-ab1f4038808a?auto=format&fit=crop&w=700&q=80",
                            TargetUrl = "/Home/Search?q=croissant",
                            ButtonText = "Explore Breakfast",
                            BadgeText = "MORNING PASTRY",
                            Position = "HOME_BENTO",
                            DisplayOrder = 1,
                            IsActive = true,
                            FontFamily = "Playfair Display",
                            TitleFontSize = 32,
                            SubtitleFontSize = 12,
                            DescriptionFontSize = 14,
                            TextAlign = "left",
                            FrameStyle = "modern-rounded",
                            BorderRadius = 24,
                            BorderWidth = 1,
                            BorderStyle = "solid",
                            BorderColor = "#F4DCE2",
                            BgColor = "pastel-pink",
                            BannerHeight = 420,
                            BannerWidth = "100%",
                            ImageHeight = 240,
                            ImageWidth = 100,
                            ImageFit = "cover",
                            ImageShape = "rounded",
                            ImagePosition = "side",
                            LayoutType = "split_modern",
                            TextColor = "#3B2D2C",
                            SubtitleColor = "#C4536C",
                            DescriptionColor = "#7E6E6C",
                            ButtonBgColor = "#E87A90",
                            ButtonTextColor = "#FFFFFF"
                        },
                        new Banner
                        {
                            Title = "Bánh Kem Thiết Kế Theo Mẫu Riêng",
                            Subtitle = "BESPOKE DESIGN",
                            Description = "Sinh nhật, kỷ niệm hay tiệc cưới — gửi ảnh mẫu bạn thích, nghệ nhân Hương Cake sẽ hiện thực hóa trọn vẹn.",
                            ImageUrl = "https://images.unsplash.com/photo-1565958011703-44f9829ba187?auto=format&fit=crop&w=600&q=80",
                            TargetUrl = "/Home/CustomOrder",
                            ButtonText = "Gửi Mẫu Bánh",
                            BadgeText = "BESPOKE DESIGN",
                            Position = "HOME_BENTO",
                            DisplayOrder = 2,
                            IsActive = true,
                            FontFamily = "Playfair Display",
                            TitleFontSize = 26,
                            SubtitleFontSize = 12,
                            DescriptionFontSize = 14,
                            TextAlign = "left",
                            FrameStyle = "modern-rounded",
                            BorderRadius = 24,
                            BorderWidth = 1,
                            BorderStyle = "solid",
                            BorderColor = "#F4DCE2",
                            BgColor = "clean-white",
                            BannerHeight = 230,
                            BannerWidth = "100%",
                            ImageHeight = 195,
                            ImageWidth = 100,
                            ImageFit = "cover",
                            ImageShape = "rounded",
                            ImagePosition = "side",
                            LayoutType = "split_modern",
                            TextColor = "#3B2D2C",
                            SubtitleColor = "#C4536C",
                            DescriptionColor = "#7E6E6C",
                            ButtonBgColor = "#E87A90",
                            ButtonTextColor = "#FFFFFF"
                        },
                        new Banner
                        {
                            Title = "Cupcakes Tươi Ngọt Ngào",
                            Subtitle = "HƯƠNG VỊ NHẸ NHÀNG",
                            Description = "Cupcake kem bơ tươi trang trí thủ công tinh tế cho tiệc trà chiều.",
                            ImageUrl = "https://images.unsplash.com/photo-1576618148400-f54bed99fcfd?auto=format&fit=crop&w=240&q=80",
                            TargetUrl = "/Home/Search?q=cupcake",
                            ButtonText = "Xem Cupcakes",
                            BadgeText = "Cupcakes",
                            Position = "HOME_BENTO",
                            DisplayOrder = 3,
                            IsActive = true,
                            FontFamily = "Plus Jakarta Sans",
                            TitleFontSize = 18,
                            SubtitleFontSize = 11,
                            DescriptionFontSize = 13,
                            TextAlign = "left",
                            FrameStyle = "modern-rounded",
                            BorderRadius = 20,
                            BorderWidth = 1,
                            BorderStyle = "solid",
                            BorderColor = "#F4DCE2",
                            BgColor = "cream-vanilla",
                            BannerHeight = 180,
                            BannerWidth = "100%",
                            ImageHeight = 120,
                            ImageWidth = 100,
                            ImageFit = "cover",
                            ImageShape = "circle",
                            ImagePosition = "side",
                            LayoutType = "split_modern",
                            TextColor = "#3B2D2C",
                            SubtitleColor = "#C4536C",
                            DescriptionColor = "#7E6E6C",
                            ButtonBgColor = "#E87A90",
                            ButtonTextColor = "#FFFFFF"
                        },
                        new Banner
                        {
                            Title = "Macaron & Hộp Quà Tặng",
                            Subtitle = "QUÀ TẶNG TINH TẾ",
                            Description = "Set hộp quà Macaron Pháp đa hương vị ngọt thanh sang trọng.",
                            ImageUrl = "https://images.unsplash.com/photo-1569864358642-9d1684040f43?auto=format&fit=crop&w=240&q=80",
                            TargetUrl = "/Home/Search?q=macaron",
                            ButtonText = "Xem Quà Tặng",
                            BadgeText = "Gift Box",
                            Position = "HOME_BENTO",
                            DisplayOrder = 4,
                            IsActive = true,
                            FontFamily = "Plus Jakarta Sans",
                            TitleFontSize = 18,
                            SubtitleFontSize = 11,
                            DescriptionFontSize = 13,
                            TextAlign = "left",
                            FrameStyle = "modern-rounded",
                            BorderRadius = 20,
                            BorderWidth = 1,
                            BorderStyle = "solid",
                            BorderColor = "#F4DCE2",
                            BgColor = "pastel-blush",
                            BannerHeight = 180,
                            BannerWidth = "100%",
                            ImageHeight = 120,
                            ImageWidth = 100,
                            ImageFit = "cover",
                            ImageShape = "circle",
                            ImagePosition = "side",
                            LayoutType = "split_modern",
                            TextColor = "#3B2D2C",
                            SubtitleColor = "#C4536C",
                            DescriptionColor = "#7E6E6C",
                            ButtonBgColor = "#E87A90",
                            ButtonTextColor = "#FFFFFF"
                        }
                    );
                }

                if (!existingBanners.Any(b => string.Equals(b.Position, "HOME_STORY", StringComparison.OrdinalIgnoreCase)))
                {
                    await context.Banners.AddAsync(new Banner
                    {
                        Title = "Nơi Hương Vị Ngọt Ngào Gắn Kết Yêu Thương",
                        Subtitle = "OUR STORY",
                        Description = "Mỗi chiếc bánh tại Hương Cake đều được nhào nặn từ 100% bơ lạt nhập khẩu Pháp, kem sữa tươi thanh trùng và trái cây hái trong ngày — giữ trọn độ mềm ẩm, ít ngọt tinh tế cho sức khỏe gia đình bạn.",
                        ImageUrl = "https://images.unsplash.com/photo-1578985545062-69928b1d9587?auto=format&fit=crop&w=700&q=80",
                        TargetUrl = "/trang/gioi-thieu-huong-cake",
                        ButtonText = "Tìm Hiểu Câu Chuyện",
                        BadgeText = "Nghệ nhân thủ công từ 2016",
                        Position = "HOME_STORY",
                        DisplayOrder = 1,
                        IsActive = true,
                        FontFamily = "Playfair Display",
                        TitleFontSize = 32,
                        SubtitleFontSize = 13,
                        DescriptionFontSize = 14,
                        TextAlign = "left",
                        FrameStyle = "modern-rounded",
                        BorderRadius = 24,
                        BorderWidth = 1,
                        BorderStyle = "solid",
                        BorderColor = "#F4DCE2",
                        BgColor = "cream-vanilla",
                        BannerHeight = 360,
                        BannerWidth = "100%",
                        ImageHeight = 320,
                        ImageWidth = 100,
                        ImageFit = "cover",
                        ImageShape = "rounded",
                        ImagePosition = "left",
                        LayoutType = "split_modern",
                        TextColor = "#3B2D2C",
                        SubtitleColor = "#E87A90",
                        DescriptionColor = "#7E6E6C",
                        ButtonBgColor = "#E87A90",
                        ButtonTextColor = "#FFFFFF"
                    });
                }

                if (!existingBanners.Any(b => string.Equals(b.Position, "HOME_NEWSLETTER", StringComparison.OrdinalIgnoreCase)))
                {
                    await context.Banners.AddAsync(new Banner
                    {
                        Title = "Nhận Ưu Đãi 10% Cho Đơn Đầu Tiên!",
                        Subtitle = "ƯU ĐÃI THÀNH VIÊN HƯƠNG CAKE",
                        Description = "Đăng ký nhận bản tin để nhận mã ưu đãi độc quyền, cập nhật mẫu bánh mới ra lò và những bất ngờ ngọt ngào.",
                        ImageUrl = "https://images.unsplash.com/photo-1587668178277-295251f900ce?auto=format&fit=crop&w=500&q=80",
                        TargetUrl = "/Home/Search",
                        ButtonText = "Đăng ký",
                        BadgeText = "SWEET10",
                        Position = "HOME_NEWSLETTER",
                        DisplayOrder = 1,
                        IsActive = true,
                        FontFamily = "Playfair Display",
                        TitleFontSize = 28,
                        SubtitleFontSize = 12,
                        DescriptionFontSize = 14,
                        TextAlign = "left",
                        FrameStyle = "modern-rounded",
                        BorderRadius = 26,
                        BorderWidth = 1,
                        BorderStyle = "solid",
                        BorderColor = "#F4D0DA",
                        BgColor = "pastel-pink",
                        BannerHeight = 250,
                        BannerWidth = "100%",
                        ImageHeight = 205,
                        ImageWidth = 100,
                        ImageFit = "cover",
                        ImageShape = "rounded",
                        ImagePosition = "side",
                        LayoutType = "split_modern",
                        TextColor = "#3B2D2C",
                        SubtitleColor = "#C4536C",
                        DescriptionColor = "#7E6E6C",
                        ButtonBgColor = "#E87A90",
                        ButtonTextColor = "#FFFFFF"
                    });
                }

                context.AuditLogs.Add(new AuditLog
                {
                    TableName = "banners",
                    RecordId = allSectionsV4Key,
                    Action = allSectionsV4Key,
                    ChangedAt = DateTimeOffset.UtcNow,
                    NewValues = "Khởi tạo đầy đủ banner Bento, Story, Newsletter & chuẩn hóa TargetUrl thực tế."
                });
                await context.SaveChangesAsync();
            }
        }

        private static async Task SeedMenusAsync(ApplicationDbContext context)
        {
            if (await context.Menus.AnyAsync(m => m.Code == "MAIN_MENU"))
            {
                return;
            }

            var mainMenu = new Menu
            {
                Code = "MAIN_MENU",
                Name = "Menu Chính Hệ Thống",
                IsActive = true
            };

            await context.Menus.AddAsync(mainMenu);
            await context.SaveChangesAsync();

            var items = new List<MenuItem>
            {
                new MenuItem { MenuId = mainMenu.Id, Title = "Trang chủ", Url = "/", SortOrder = 1, IsActive = true, Icon = "bi-house" },
                new MenuItem { MenuId = mainMenu.Id, Title = "Danh mục bánh", Url = "/Medicine", SortOrder = 2, IsActive = true, Icon = "bi-cake2" },
                new MenuItem { MenuId = mainMenu.Id, Title = "Nhập nguyên liệu", Url = "/Warehouse", SortOrder = 3, IsActive = true, Icon = "bi-box-seam" },
                new MenuItem { MenuId = mainMenu.Id, Title = "Bán hàng POS", Url = "/POS", SortOrder = 4, IsActive = true, Icon = "bi-cart-check" },
                new MenuItem { MenuId = mainMenu.Id, Title = "Quản trị", Url = "/Admin", SortOrder = 5, IsActive = true, Icon = "bi-speedometer2" }
            };

            await context.MenuItems.AddRangeAsync(items);
            await context.SaveChangesAsync();
        }

        private static async Task SeedPrescriptionSubmissionsAsync(ApplicationDbContext context)
        {
            if (await context.PrescriptionSubmissions.AnyAsync())
            {
                return;
            }

            var pharmacist = await context.Users.FirstOrDefaultAsync(u => u.Username == "duocsi");
            var customer = await context.Users.FirstOrDefaultAsync(u => u.Username == "khachhang");
            var medAmox = await context.Medicines.Include(m => m.Units).FirstOrDefaultAsync(m => m.Code == "MED-AMOX");
            var medOmep = await context.Medicines.Include(m => m.Units).FirstOrDefaultAsync(m => m.Code == "MED-OMEP");
            var medPara = await context.Medicines.Include(m => m.Units).FirstOrDefaultAsync(m => m.Code == "MED-PARA");

            // Đơn 1: Mới gửi, chờ Thợ bánh tiếp nhận
            var sub1 = new PrescriptionSubmission
            {
                SubmissionCode = "RX-20261104-1001",
                CustomerId = customer?.Id,
                PatientName = "Nguyễn Văn An",
                PatientPhone = "0901234567",
                DoctorDiagnosis = "Bánh Sinh Nhật 2 Tầng Phong Cách Hàn Quốc Tone Hồng Pastel",
                HealthNotes = "Khách yêu cầu viết chữ 'Happy Birthday Bé Bông', ít ngọt, cốt chiffon vani kèm sốt dâu tây tươi.",
                PrescriptionImageUrl = "/images/prescriptions/sample-rx.svg",
                Status = "SUBMITTED",
                CreatedAt = DateTimeOffset.UtcNow.AddHours(-1)
            };

            // Đơn 2: Đang làm bánh theo mẫu
            var sub2 = new PrescriptionSubmission
            {
                SubmissionCode = "RX-20261104-1002",
                CustomerId = null,
                PatientName = "Trần Thị Mai",
                PatientPhone = "0918765432",
                DoctorDiagnosis = "Set Bánh Mousse Phúc Bồn Tử Tiệc Cưới 50 Khách",
                HealthNotes = "Khách chọn khuôn trái tim, trang trí hoa tươi ăn được và thắt nơ lụa hồng pastel.",
                PrescriptionImageUrl = "/images/prescriptions/sample-rx.svg",
                Status = "UNDER_REVIEW",
                AssignedPharmacistId = pharmacist?.Id,
                CreatedAt = DateTimeOffset.UtcNow.AddHours(-3)
            };

            // Đơn 3: Đã lên đơn đặt bánh thành công
            var sub3 = new PrescriptionSubmission
            {
                SubmissionCode = "RX-20261104-1003",
                CustomerId = customer?.Id,
                PatientName = customer?.FullName ?? "Phạm Người Mua Hàng",
                PatientPhone = customer?.PhoneNumber ?? "0904567890",
                DoctorDiagnosis = "Bánh Sinh Nhật Bắp Hoàng Gia & Croissant Bơ Pháp",
                HealthNotes = "Bánh bắp 18cm kèm hộp 4 sừng bò bơ Pháp, giao trước 17h00 kèm dao nến.",
                PrescriptionImageUrl = "/images/prescriptions/sample-rx.svg",
                Status = "ORDER_CREATED",
                AssignedPharmacistId = pharmacist?.Id,
                PharmacistNotes = "Thợ bánh đã tiếp nhận mẫu: cốt chiffon bắp ngọt dịu, nướng mới giao ngay trong ngày.",
                ReviewedAt = DateTimeOffset.UtcNow.AddMinutes(-30),
                CreatedAt = DateTimeOffset.UtcNow.AddHours(-5)
            };

            await context.PrescriptionSubmissions.AddRangeAsync(sub1, sub2, sub3);
            await context.SaveChangesAsync();

            // Nếu có bánh, tạo đơn hàng Order thật cho Đơn 3 để khách xem được ngay tại MyOrders
            if (medAmox != null && medOmep != null)
            {
                var unitAmox = medAmox.Units.FirstOrDefault(u => u.IsBaseUnit) ?? medAmox.Units.First();
                var unitOmep = medOmep.Units.FirstOrDefault(u => u.IsBaseUnit) ?? medOmep.Units.First();

                var item1 = new PrescriptionItem
                {
                    PrescriptionSubmissionId = sub3.Id,
                    MedicineId = medAmox.Id,
                    UnitId = unitAmox.Id,
                    Quantity = 2,
                    UnitPrice = unitAmox.SalePrice,
                    LineTotal = 2 * unitAmox.SalePrice,
                    DosageInstruction = "Bảo quản ngăn mát 2-6°C, dùng ngon nhất trong 48 giờ"
                };

                var item2 = new PrescriptionItem
                {
                    PrescriptionSubmissionId = sub3.Id,
                    MedicineId = medOmep.Id,
                    UnitId = unitOmep.Id,
                    Quantity = 1,
                    UnitPrice = unitOmep.SalePrice,
                    LineTotal = 1 * unitOmep.SalePrice,
                    DosageInstruction = "Bánh nướng mới giòn rụm mỗi ngày, thưởng thức cùng trà hoặc sữa ấm"
                };

                await context.PrescriptionItems.AddRangeAsync(item1, item2);

                var order = new Order
                {
                    OrderCode = "RX-ORD-20261104-8899",
                    Channel = "PRESCRIPTION",
                    CustomerId = customer?.Id,
                    CreatorId = pharmacist?.Id,
                    OrderDate = DateTimeOffset.UtcNow.AddMinutes(-30),
                    TotalMerchandiseAmount = item1.LineTotal + item2.LineTotal,
                    DiscountAmount = 0m,
                    ShippingFee = 0m,
                    FinalAmount = item1.LineTotal + item2.LineTotal,
                    PaymentStatus = "UNPAID",
                    OrderStatus = "CONFIRMED",
                    ShippingAddress = "Số 25 Lạc Trung, Hai Bà Trưng, Hà Nội",
                    Note = $"[Đơn đặt bánh riêng: {sub3.SubmissionCode}] {sub3.PharmacistNotes}"
                };

                await context.Orders.AddAsync(order);
                await context.SaveChangesAsync();

                sub3.OrderId = order.Id;
                await context.SaveChangesAsync();
            }
        }


        private static async Task SeedDrugInteractionsAsync(ApplicationDbContext context)
        {
            var catKeDon = await context.Categories.FirstOrDefaultAsync(c => c.Slug == "banh-sinh-nhat-kem-tiec" || c.Slug == "thuoc-ke-don") 
                           ?? await context.Categories.FirstAsync();
            var catKhongKeDon = await context.Categories.FirstOrDefaultAsync(c => c.Slug == "banh-mi-chau-au" || c.Slug == "thuoc-khong-ke-don") 
                              ?? await context.Categories.FirstAsync();

            // Đảm bảo có các sản phẩm bánh demo tương tác/dị ứng: Croissant, Sourdough, Tart Trái Cây, Bánh Mousse
            var medIbu = await context.Medicines.FirstOrDefaultAsync(m => m.Code == "MED-IBUP");
            if (medIbu == null)
            {
                medIbu = new Medicine
                {
                    CategoryId = catKhongKeDon.Id,
                    Code = "MED-IBUP",
                    Name = "Bánh Mì Sừng Bò Croissant Bơ Pháp Elle & Vire",
                    RegistrationNo = "CAKE-HN-013",
                    ActiveIngredient = "100% bơ lạt nguyên chất Elle & Vire Pháp, bột mì T55 thượng hạng, men tươi tự nhiên",
                    DosageForm = "Chiếc bánh sừng bò ngàn lớp",
                    PackagingSpec = "Túi giấy kraft thoáng khí giữ độ giòn",
                    Manufacturer = "Bếp Bánh Tươi Hương Cake Patisserie",
                    OriginCountry = "Việt Nam",
                    IsPrescription = false,
                    ImageUrl = "https://images.unsplash.com/photo-1555507036-ab1f4038808a?auto=format&fit=crop&w=600&q=80",
                    IsActive = true
                };
                await context.Medicines.AddAsync(medIbu);
                await context.SaveChangesAsync();

                await context.MedicineUnits.AddAsync(new MedicineUnit
                {
                    MedicineId = medIbu.Id,
                    UnitName = "Chiếc",
                    ConversionRate = 1m,
                    IsBaseUnit = true,
                    CostPrice = 18000m,
                    SalePrice = 28000m,
                    Barcode = "8934567890201"
                });

                await context.MedicineBatches.AddAsync(new MedicineBatch
                {
                    MedicineId = medIbu.Id,
                    BatchNumber = "LOT-CRO-2026",
                    MfgDate = DateTime.UtcNow.AddDays(-1),
                    ExpDate = DateTime.UtcNow.AddDays(2),
                    InitialQuantity = 100m,
                    RemainingQuantity = 85m,
                    PurchasePrice = 18000m,
                    Status = "ACTIVE"
                });
                await context.SaveChangesAsync();
            }

            var medAspi = await context.Medicines.FirstOrDefaultAsync(m => m.Code == "MED-ASPI");
            if (medAspi == null)
            {
                medAspi = new Medicine
                {
                    CategoryId = catKhongKeDon.Id,
                    Code = "MED-ASPI",
                    Name = "Bánh Mì Đen Sourdough Nguyên Cám Men Tự Nhiên",
                    RegistrationNo = "CAKE-HN-014",
                    ActiveIngredient = "Bột lúa mạch đen nguyên cám Đức, men nuôi tự nhiên 7 ngày, muối hồng Himalaya",
                    DosageForm = "Ổ tròn 450g",
                    PackagingSpec = "Túi giấy kraft bảo vệ môi trường",
                    Manufacturer = "Bếp Bánh Tươi Hương Cake Patisserie",
                    OriginCountry = "Việt Nam",
                    IsPrescription = false,
                    ImageUrl = "https://images.unsplash.com/photo-1509440159596-0249088772ff?auto=format&fit=crop&w=600&q=80",
                    IsActive = true
                };
                await context.Medicines.AddAsync(medAspi);
                await context.SaveChangesAsync();

                await context.MedicineUnits.AddAsync(new MedicineUnit
                {
                    MedicineId = medAspi.Id,
                    UnitName = "Ổ Bánh",
                    ConversionRate = 1m,
                    IsBaseUnit = true,
                    CostPrice = 35000m,
                    SalePrice = 55000m,
                    Barcode = "8934567890211"
                });

                await context.MedicineBatches.AddAsync(new MedicineBatch
                {
                    MedicineId = medAspi.Id,
                    BatchNumber = "LOT-SOU-2026",
                    MfgDate = DateTime.UtcNow.AddDays(-1),
                    ExpDate = DateTime.UtcNow.AddDays(4),
                    InitialQuantity = 80m,
                    RemainingQuantity = 60m,
                    PurchasePrice = 35000m,
                    Status = "ACTIVE"
                });
                await context.SaveChangesAsync();
            }

            var medCipro = await context.Medicines.FirstOrDefaultAsync(m => m.Code == "MED-CIPRO");
            if (medCipro == null)
            {
                medCipro = new Medicine
                {
                    CategoryId = catKeDon.Id,
                    Code = "MED-CIPRO",
                    Name = "Bánh Tart Trái Cây Kem Tươi Động Vật",
                    RegistrationNo = "CAKE-HN-015",
                    ActiveIngredient = "Đế tart bơ giòn xốp, kem sữa tươi whipping cream Elle & Vire, dâu tây và kiwi tươi",
                    DosageForm = "Hộp 4 chiếc tart xinh xắn",
                    PackagingSpec = "Hộp mica trong suốt thắt nơ ruy băng",
                    Manufacturer = "Bếp Bánh Tươi Hương Cake Patisserie",
                    OriginCountry = "Việt Nam",
                    IsPrescription = false,
                    ImageUrl = "https://images.unsplash.com/photo-1519869325930-281384150729?auto=format&fit=crop&w=600&q=80",
                    IsActive = true
                };
                await context.Medicines.AddAsync(medCipro);
                await context.SaveChangesAsync();

                await context.MedicineUnits.AddAsync(new MedicineUnit
                {
                    MedicineId = medCipro.Id,
                    UnitName = "Hộp (4 cái)",
                    ConversionRate = 1m,
                    IsBaseUnit = true,
                    CostPrice = 60000m,
                    SalePrice = 95000m,
                    Barcode = "8934567890221"
                });

                await context.MedicineBatches.AddAsync(new MedicineBatch
                {
                    MedicineId = medCipro.Id,
                    BatchNumber = "LOT-TAR-2026",
                    MfgDate = DateTime.UtcNow.AddDays(-1),
                    ExpDate = DateTime.UtcNow.AddDays(2),
                    InitialQuantity = 50m,
                    RemainingQuantity = 42m,
                    PurchasePrice = 60000m,
                    Status = "ACTIVE"
                });
                await context.SaveChangesAsync();
            }

            var medMaal = await context.Medicines.FirstOrDefaultAsync(m => m.Code == "MED-MAAL");
            if (medMaal == null)
            {
                medMaal = new Medicine
                {
                    CategoryId = catKeDon.Id,
                    Code = "MED-MAAL",
                    Name = "Bánh Sinh Nhật Mousse Phúc Bồn Tử & Dâu Tây",
                    RegistrationNo = "CAKE-HN-016",
                    ActiveIngredient = "Cốt bông lan mềm mịn, mousse quả mọng rừng chua ngọt tự nhiên, tráng gương bóng bẩy",
                    DosageForm = "Ổ tròn đường kính 18cm",
                    PackagingSpec = "Hộp bánh cao cấp kèm bộ nến sinh nhật",
                    Manufacturer = "Bếp Bánh Tươi Hương Cake Patisserie",
                    OriginCountry = "Việt Nam",
                    IsPrescription = false,
                    ImageUrl = "https://images.unsplash.com/photo-1578985545062-69928b1d9587?auto=format&fit=crop&w=600&q=80",
                    IsActive = true
                };
                await context.Medicines.AddAsync(medMaal);
                await context.SaveChangesAsync();

                await context.MedicineUnits.AddAsync(new MedicineUnit
                {
                    MedicineId = medMaal.Id,
                    UnitName = "Ổ Bánh",
                    ConversionRate = 1m,
                    IsBaseUnit = true,
                    CostPrice = 180000m,
                    SalePrice = 280000m,
                    Barcode = "8934567890231"
                });

                await context.MedicineBatches.AddAsync(new MedicineBatch
                {
                    MedicineId = medMaal.Id,
                    BatchNumber = "LOT-MOU-2026",
                    MfgDate = DateTime.UtcNow.AddDays(-1),
                    ExpDate = DateTime.UtcNow.AddDays(3),
                    InitialQuantity = 40m,
                    RemainingQuantity = 35m,
                    PurchasePrice = 180000m,
                    Status = "ACTIVE"
                });
                await context.SaveChangesAsync();
            }

            if (await context.DrugInteractions.AnyAsync())
            {
                return;
            }

            var medPara = await context.Medicines.FirstOrDefaultAsync(m => m.Code == "MED-PARA");
            var medOmep = await context.Medicines.FirstOrDefaultAsync(m => m.Code == "MED-OMEP");
            var medBber = await context.Medicines.FirstOrDefaultAsync(m => m.Code == "MED-BBER");

            var interactions = new List<DrugInteraction>();

            // 1. Cảnh báo bảo quản lạnh: Bánh Tart Trái Cây + Bánh Mousse Phúc Bồn Tử
            interactions.Add(new DrugInteraction
            {
                DrugAId = medCipro.Id,
                DrugBId = medMaal.Id,
                SeverityLevel = Domain.Enums.InteractionSeverity.MAJOR,
                WarningTitle = "LƯU Ý BẢO QUẢN: Dòng bánh kem tươi nhạy cảm nhiệt độ cao",
                WarningMessage = "Bánh Tart trái cây tươi và Bánh Mousse phúc bồn tử dùng 100% kem sữa béo động vật, dễ tan chảy nếu để nhiệt độ phòng quá 45 phút. Cần bảo quản ngăn mát tủ lạnh 2-6°C.",
                MechanismDescription = "Kem whipping động vật có cấu trúc bọt khí nhạy cảm với nhiệt độ > 20°C, dễ bị mất form dáng bánh nếu không duy trì nhiệt độ bảo quản chuẩn.",
                ClinicalManagement = "Luôn vận chuyển bánh trong túi giữ nhiệt có đá gel hoặc thưởng thức ngay tại tiệm cùng thức uống mát lạnh.",
                IsActive = true
            });

            // 2. Cảnh báo dị ứng thành phần: Bánh Mì Đen Sourdough + Bánh Mì Sừng Bò Croissant
            interactions.Add(new DrugInteraction
            {
                DrugAId = medAspi.Id,
                DrugBId = medIbu.Id,
                SeverityLevel = Domain.Enums.InteractionSeverity.CONTRAINDICATED,
                WarningTitle = "CẢNH BÁO DỊ ỨNG: Chứa bột mì Gluten & Men tươi tự nhiên",
                WarningMessage = "Cả 2 loại bánh đều chứa gluten từ lúa mạch nguyên cám và bơ sữa động vật Pháp. Khách hàng có tiền sử dị ứng gluten hoặc bất dung nạp đường lactose cần lưu ý.",
                MechanismDescription = "Protein gluten trong bột mì tạo liên kết mạng lưới giúp bánh dai giòn, nhưng có thể gây phản ứng dị ứng ở người nhạy cảm gluten.",
                ClinicalManagement = "Tư vấn khách hàng lựa chọn các dòng bánh hạt dinh dưỡng không chứa gluten hoặc bánh bắp tươi ngọt thanh.",
                IsActive = true
            });

            // 3. Tư vấn kết hợp hoàn hảo: Bánh Bắp Kem Sữa + Bánh Sừng Bò Croissant
            if (medPara != null)
            {
                interactions.Add(new DrugInteraction
                {
                    DrugAId = medPara.Id,
                    DrugBId = medIbu.Id,
                    SeverityLevel = Domain.Enums.InteractionSeverity.MODERATE,
                    WarningTitle = "TƯ VẤN THƯỞNG THỨC: Set trà chiều thơm bùi chuẩn vị Pháp",
                    WarningMessage = "Sự kết hợp giữa Bánh Sừng Bò Croissant giòn xốp ngàn lớp và Bánh Bắp Ngọt dịu mát mang đến trải nghiệm tiệc trà chiều hoàn mỹ.",
                    MechanismDescription = "Vị bơ thơm ngậy của croissant hòa quyện cùng vị ngọt thanh tự nhiên của bắp ngô tạo cảm giác cân bằng, không ngấy.",
                    ClinicalManagement = "Thưởng thức cùng một ấm trà đen Earl Grey hoặc trà lài sen ấm để hương vị bánh thăng hoa.",
                    IsActive = true
                });
            }

            // 4. Tư vấn thưởng thức: Bánh Red Velvet + Tart Trái Cây
            if (medOmep != null)
            {
                interactions.Add(new DrugInteraction
                {
                    DrugAId = medOmep.Id,
                    DrugBId = medCipro.Id,
                    SeverityLevel = Domain.Enums.InteractionSeverity.MODERATE,
                    WarningTitle = "TƯ VẤN THƯỞNG THỨC: Bánh tiệc sinh nhật & kỷ niệm sang trọng",
                    WarningMessage = "Sự kết hợp giữa Bánh Red Velvet nồng nàn và Bánh Tart trái cây tươi chua ngọt thanh mát là set tiệc sinh nhật hoàn hảo.",
                    MechanismDescription = "Vị chua thanh mát của dâu tây và kiwi giúp cân bằng hoàn hảo độ béo ngậy của kem cheese trên cốt bánh red velvet.",
                    ClinicalManagement = "Đặt trước 2-4 tiếng để bếp bánh hoàn thiện khâu trang trí hoa tươi và thắt nơ sang trọng.",
                    IsActive = true
                });
            }

            await context.DrugInteractions.AddRangeAsync(interactions);
            await context.SaveChangesAsync();
        }

    }
}
