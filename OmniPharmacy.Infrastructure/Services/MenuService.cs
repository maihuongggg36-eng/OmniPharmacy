using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using OmniPharmacy.Application.DTOs;
using OmniPharmacy.Application.Interfaces;
using OmniPharmacy.Application.Security;
using OmniPharmacy.Domain.Entities;
using OmniPharmacy.Infrastructure.Data;

namespace OmniPharmacy.Infrastructure.Services
{
    public class MenuService : IMenuService
    {
        private readonly ApplicationDbContext _context;
        private readonly ILogger<MenuService> _logger;
        private readonly IPermissionService _permissionService;

        public MenuService(ApplicationDbContext context, ILogger<MenuService> logger, IPermissionService permissionService)
        {
            _context = context;
            _logger = logger;
            _permissionService = permissionService;
        }


        public async Task<List<MenuItemDto>> GetVisibleMenuTreeAsync(string menuCode, Guid? userId)
        {
            var tree = await GetMenuTreeAsync(menuCode);

            if (userId.HasValue && userId.Value != Guid.Empty)
            {
                var isSuperAdmin = await _permissionService.IsSuperAdminAsync(userId.Value);
                if (isSuperAdmin)
                {
                    // Admin tổng nhìn thấy TOÀN BỘ 100% tất cả các đầu mục menu, không bị ẩn bất kỳ mục nào!
                    return tree;
                }

                // Nếu đây là thanh điều hướng quản trị (ADMIN_SIDEBAR) và user đã được phân quyền chi tiết theo từng đầu mục menu
                if (string.Equals(menuCode, MenuAdminService.AdminSidebarCode, StringComparison.OrdinalIgnoreCase))
                {
                    var userMenuRules = await _context.UserMenuItems
                        .AsNoTracking()
                        .Where(um => um.UserId == userId.Value)
                        .ToListAsync();

                    if (userMenuRules.Count > 0)
                    {
                        var allowedIds = userMenuRules
                            .Where(um => um.IsAllowed)
                            .Select(um => um.MenuItemId)
                            .ToHashSet();

                        return PruneByAllowedMenuIds(tree, allowedIds);
                    }
                }
            }


            HashSet<string> effective = userId.HasValue && userId.Value != Guid.Empty
                ? await _permissionService.GetEffectivePermissionsAsync(userId.Value)
                : new HashSet<string>();

            if (userId.HasValue && userId.Value != Guid.Empty)
            {
                var roleCodes = await _context.UserRoles
                    .AsNoTracking()
                    .Where(ur => ur.UserId == userId.Value)
                    .Select(ur => ur.Role.Code)
                    .ToListAsync();

                foreach (var rc in roleCodes)
                {
                    effective.Add("ROLE:" + rc.ToUpperInvariant());
                }
            }

            if (string.Equals(menuCode, "MAIN_NAV", StringComparison.OrdinalIgnoreCase))
            {
                return tree;
            }


            return PruneByPermission(tree, effective, userId.HasValue);
        }


        private static List<MenuItemDto> PruneByAllowedMenuIds(List<MenuItemDto> nodes, HashSet<Guid> allowedIds)
        {
            var result = new List<MenuItemDto>();
            foreach (var node in nodes)
            {
                node.Children = PruneByAllowedMenuIds(node.Children, allowedIds);
                if (node.Url == "#")
                {
                    if (node.Children.Count == 0)
                    {
                        continue;
                    }
                }
                else
                {
                    if (!allowedIds.Contains(node.Id) && node.Children.Count == 0)
                    {
                        continue;
                    }
                }
                result.Add(node);
            }
            return result;
        }


        private static List<MenuItemDto> PruneByPermission(List<MenuItemDto> nodes, HashSet<string> effective, bool isAuthenticated)
        {
            var result = new List<MenuItemDto>();
            foreach (var node in nodes)
            {
                // Nếu mục yêu cầu quyền cụ thể hoặc vai trò mà người dùng không có -> ẨN KHỎI MENU
                var reqPerm = ResolveRequiredPermission(node);
                if (!string.IsNullOrWhiteSpace(reqPerm))
                {
                    if (!isAuthenticated)
                    {
                        continue;
                    }

                    var tokens = reqPerm.Split(new[] { ',', ';' }, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
                    bool isAllowed = false;
                    foreach (var token in tokens)
                    {
                        if (effective.Contains(token) || PermissionCodes.Contains(effective, token))
                        {
                            isAllowed = true;
                            break;
                        }
                    }

                    if (!isAllowed)
                    {
                        continue;
                    }
                }


                var hadChildren = node.Children.Count > 0;
                node.Children = PruneByPermission(node.Children, effective, isAuthenticated);

                // Mục nhóm cha (Url == "#") mà không có mục con nào hợp lệ thì ẩn luôn cả nhóm
                if (node.Url == "#" && node.Children.Count == 0)
                {
                    continue;
                }


                result.Add(node);
            }


            return result;
        }


        private static string? ResolveRequiredPermission(MenuItemDto node)
        {
            return ResolveRequiredPermissionStatic(node.RequiredPermission, node.Url);
        }

        public static string? ResolveRequiredPermissionStatic(string? requiredPermission, string? rawUrl)
        {
            if (!string.IsNullOrWhiteSpace(requiredPermission))
            {
                return requiredPermission.Trim();
            }

            if (string.IsNullOrWhiteSpace(rawUrl) || rawUrl == "#")
            {
                return null;
            }

            var url = rawUrl.Trim().ToLowerInvariant();
            if (url.StartsWith("/admin/menus") || url.StartsWith("/menuadmin")) return "MENU:VIEW";
            if (url.StartsWith("/report")) return "REPORT:VIEW";
            if (url.StartsWith("/pos")) return "POS:VIEW";
            if (url.StartsWith("/order")) return "ORDER:VIEW";
            if (url.StartsWith("/prescriptionadmin")) return "PRESCRIPTION:VIEW";
            if (url.StartsWith("/crmadmin")) return "CRM:VIEW";
            if (url.StartsWith("/loyaltyadmin")) return "LOYALTY:VIEW";
            if (url.StartsWith("/promotionadmin")) return "PROMOTION:VIEW";
            if (url.StartsWith("/batchadmin")) return "BATCH:VIEW";
            if (url.StartsWith("/internalmailadmin")) return "INTERNAL_MAIL:VIEW";
            if (url.StartsWith("/notificationadmin")) return "NOTIFICATION:VIEW";
            if (url.StartsWith("/drugalertadmin")) return "DDI:VIEW";
            if (url.StartsWith("/aiadvisoradmin")) return "AI_ADVISOR:VIEW";
            if (url.StartsWith("/medicine")) return "MEDICINE:VIEW";
            if (url.StartsWith("/warehouse")) return "WAREHOUSE:VIEW";
            if (url.StartsWith("/supplier")) return "SUPPLIER:VIEW";
            if (url.StartsWith("/financeadmin")) return "FINANCE:VIEW";
            if (url.StartsWith("/articleadmin")) return "ARTICLE:VIEW";
            if (url.StartsWith("/banneradmin")) return "BANNER:VIEW";
            if (url.StartsWith("/mediaadmin")) return "MEDIA:VIEW";
            if (url.StartsWith("/themeadmin")) return "THEME:VIEW";
            if (url.StartsWith("/layoutadmin")) return "LAYOUT:VIEW";
            if (url.StartsWith("/reviewadmin")) return "REVIEW:VIEW";
            if (url.StartsWith("/aichatadmin")) return "AI_CHAT:VIEW";
            if (url.StartsWith("/admin/dashboard")) return "SYSTEM:VIEW";
            if (url.StartsWith("/useradmin/customers") || url.StartsWith("/customeradmin")) return "USER:VIEW,CRM:VIEW";
            if (url.StartsWith("/useradmin")) return "USER:VIEW";
            if (url.StartsWith("/settingsadmin")) return "SETTINGS:VIEW";
            if (url.StartsWith("/auditlogadmin")) return "AUDIT:VIEW";
            if (url.StartsWith("/rbacadmin")) return "RBAC:VIEW";

            return null;
        }

        public async Task<List<MenuItemDto>> GetMenuTreeAsync(string menuCode = "MAIN_NAV")
        {
            var menu = await _context.Menus
                .AsNoTracking()
                .FirstOrDefaultAsync(m => m.Code == menuCode && m.IsActive);

            if (menu == null && menuCode == "MAIN_NAV" && !await _context.Menus.AnyAsync(m => m.Code == menuCode))
            {
                // Lần chạy đầu tiên: tự động seed menu chuẩn MAIN_NAV
                await SeedDefaultMainNavAsync();
                menu = await _context.Menus
                    .AsNoTracking()
                    .FirstOrDefaultAsync(m => m.Code == menuCode && m.IsActive);
            }


            if (menu == null)
            {
                return new List<MenuItemDto>();
            }


            // Tải toàn bộ items của Menu đang hoạt động
            var allItems = await _context.MenuItems
                .AsNoTracking()
                .Where(mi => mi.MenuId == menu.Id && mi.IsActive)
                .OrderBy(mi => mi.SortOrder)
                .ToListAsync();

            // Nạp trước dữ liệu liên kết động đa hình (Polymorphic Targets)
            var pages = await _context.Pages
                .AsNoTracking()
                .Where(p => p.IsPublished)
                .ToDictionaryAsync(p => p.Id, p => p.Slug);

            var categories = await _context.Categories
                .AsNoTracking()
                .Where(c => c.IsActive)
                .ToDictionaryAsync(c => c.Id, c => c.Slug);

            var articles = await _context.Articles
                .AsNoTracking()
                .Where(a => a.IsPublished)
                .ToDictionaryAsync(a => a.Id, a => a.Slug);

            // Phân giải URL động đa hình và áp dụng quy tắc Fallback (bỏ qua target không tồn tại)
            var validItemDtos = new List<MenuItemDto>();

            foreach (var item in allItems)
            {
                string resolvedUrl = "#";
                bool isReachable = true;
                var targetType = item.TargetType?.Trim().ToUpperInvariant() ?? "CUSTOM_URL";

                switch (targetType)
                {
                    case "STATIC_PAGE":
                        if (item.TargetId.HasValue && pages.TryGetValue(item.TargetId.Value, out var pageSlug))
                        {
                            resolvedUrl = $"/trang/{pageSlug}";
                        }

                        else
                        {
                            isReachable = false;
                        }

                        break;

                    case "MEDICINE_CATEGORY":
                        if (item.TargetId.HasValue && categories.TryGetValue(item.TargetId.Value, out var catSlug))
                        {
                            resolvedUrl = $"/danh-muc/{catSlug}";
                        }

                        else
                        {
                            isReachable = false;
                        }

                        break;

                    case "ARTICLE":
                        if (item.TargetId.HasValue && articles.TryGetValue(item.TargetId.Value, out var artSlug))
                        {
                            resolvedUrl = $"/suc-khoe/{artSlug}";
                        }

                        else
                        {
                            isReachable = false;
                        }

                        break;

                    case "CUSTOM_URL":
                    default:
                        resolvedUrl = !string.IsNullOrWhiteSpace(item.CustomUrl) 
                            ? item.CustomUrl 
                            : (!string.IsNullOrWhiteSpace(item.Url) ? item.Url : "#");
                        isReachable = true;
                        break;
                }


                // QUY TẮC BẢO TOÀN FALLBACK:
                // Nếu đích đến bị xóa hoặc ẩn -> Bỏ qua không hiển thị trong menu điều hướng
                if (!isReachable || !item.IsActive || !item.IsTargetReachable)
                {
                    _logger.LogDebug("Menu item {Title} ({Id}) bị bỏ qua do target không khả dụng", item.Title, item.Id);
                    continue;
                }


                validItemDtos.Add(new MenuItemDto
                {
                    Id = item.Id,
                    MenuId = item.MenuId,
                    ParentId = item.ParentId,
                    Title = item.Title,
                    Url = resolvedUrl,
                    TargetType = item.TargetType,
                    TargetId = item.TargetId,
                    CustomUrl = item.CustomUrl,
                    BadgeText = item.BadgeText,
                    Icon = item.Icon,
                    NodePath = item.NodePath,
                    SortOrder = item.SortOrder,
                    DepthLevel = item.DepthLevel > 0 ? item.DepthLevel : 1,
                    IsActive = item.IsActive,
                    IsTargetReachable = item.IsTargetReachable,
                    RequiredPermission = item.RequiredPermission
                }
);
            }


            // Thuật toán dựng cây phân cấp đa tầng (Hierarchical Tree Construction)
            var validIds = new HashSet<Guid>(validItemDtos.Select(i => i.Id));
            var itemLookup = validItemDtos.ToDictionary(i => i.Id);
            var rootNodes = new List<MenuItemDto>();

            foreach (var item in validItemDtos)
            {
                if (item.ParentId.HasValue && validIds.Contains(item.ParentId.Value))
                {
                    var parent = itemLookup[item.ParentId.Value];
                    item.DepthLevel = parent.DepthLevel + 1;
                    parent.Children.Add(item);
                }

                else
                {
                    item.DepthLevel = 1;
                    rootNodes.Add(item);
                }

            }


            // Sắp xếp thứ tự các nhánh con theo SortOrder
            SortChildrenRecursively(rootNodes);

            return rootNodes;
        }


        public async Task<MenuTreeDto?> GetMenuByCodeAsync(string menuCode)
        {
            var menu = await _context.Menus
                .AsNoTracking()
                .FirstOrDefaultAsync(m => m.Code == menuCode);

            if (menu == null) return null;

            var tree = await GetMenuTreeAsync(menuCode);
            return new MenuTreeDto
            {
                Id = menu.Id,
                Code = menu.Code,
                Name = menu.Name,
                IsActive = menu.IsActive,
                RootItems = tree
            }
;
        }


        private void SortChildrenRecursively(List<MenuItemDto> items)
        {
            items.Sort((a, b) => a.SortOrder.CompareTo(b.SortOrder));
            foreach (var item in items)
            {
                if (item.HasChildren)
                {
                    SortChildrenRecursively(item.Children);
                }

            }

        }


        public async Task SeedDefaultMainNavAsync()
        {
            // 1. Kiểm tra hoặc Seed Pages mẫu
            if (!await _context.Pages.AnyAsync())
            {
                var samplePages = new List<Page>
                {
                    new Page
                    {
                        Title = "Chính Sách Đổi Trả & Đảm Bảo Bánh Tươi Trong Ngày",
                        Slug = "chinh-sach-doi-tra",
                        Content = "Hương Cake cam kết 100% bánh nướng tươi mới mỗi sáng từ nguyên liệu bơ sữa nhập khẩu cao cấp. Hỗ trợ đổi mới hoặc hoàn tiền ngay lập tức nếu bánh không đạt độ tươi ngon theo cam kết.",
                        IsPublished = true,
                        PublishedAt = DateTimeOffset.UtcNow
                    },
                    new Page
                    {
                        Title = "Hệ Thống Tiệm Bánh Hương Cake Patisserie Toàn Quốc",
                        Slug = "he-thong-tiem-banh",
                        Content = "Danh sách hệ thống tiệm bánh Hương Cake tại Hà Nội, TP. Hồ Chí Minh, Đà Nẵng, Cần Thơ luôn sẵn sàng phục vụ bánh tươi thơm ngon mỗi ngày cùng đội ngũ thợ làm bánh chuyên nghiệp.",
                        IsPublished = true,
                        PublishedAt = DateTimeOffset.UtcNow
                    },
                    new Page
                    {
                        Title = "Giới Thiệu Hương Cake & Chứng Nhận An Toàn Thực Phẩm",
                        Slug = "gioi-thieu-huong-cake",
                        Content = "Hương Cake tự hào đạt chứng nhận tiêu chuẩn vệ sinh an toàn thực phẩm HACCP & ISO 22000, cam kết sử dụng nguyên liệu hữu cơ, không chất bảo quản công nghiệp.",
                        IsPublished = true,
                        PublishedAt = DateTimeOffset.UtcNow
                    }
                };
                await _context.Pages.AddRangeAsync(samplePages);
                await _context.SaveChangesAsync();
            }

            // 2. Kiểm tra hoặc Seed Articles mẫu
            if (!await _context.Articles.AnyAsync())
            {
                var sampleArticles = new List<Article>
                {
                    new Article
                    {
                        Title = "Bí Quyết Làm Bánh Croissant Bơ Pháp Chuẩn Ngàn Lớp Thơm Ngon Tại Nhà",
                        Slug = "bi-quyet-lam-banh-croissant",
                        Summary = "Khám phá kỹ thuật cán bơ lạnh tảng và ủ men chậm tạo nên thớ bánh tổ ong giòn rụm béo ngậy chuẩn phong cách Pháp.",
                        Content = "Để có mẻ croissant đạt chuẩn, thợ làm bánh cần chú ý nhiệt độ bơ luôn giữ ở mức 16-18°C và thời gian ủ bột lạnh tối thiểu 24 tiếng. Bánh nướng ở 200°C trong 15 phút đầu để tạo lớp vỏ nở xốp hoàn hảo...",
                        ThumbnailUrl = "https://images.unsplash.com/photo-1555507036-ab1f4038808a?auto=format&fit=crop&w=600&q=80",
                        AuthorName = "Bếp Trưởng Hương Cake",
                        IsPublished = true,
                        PublishedAt = DateTimeOffset.UtcNow
                    },
                    new Article
                    {
                        Title = "Nghệ Thuật Kết Hợp Hương Vị: Bánh Ngọt Và Trà Chiều Anh Quốc",
                        Slug = "banh-ngot-va-tra-chieu",
                        Summary = "Gợi ý chọn loại trà đen Earl Grey hay trà hoa cúc thanh nhẹ đi kèm từng dòng bánh Tiramisu, Mousse hoa quả hay Tart trứng.",
                        Content = "Sự kết hợp giữa vị ngọt béo ngậy của kem phô mai và vị chát nhẹ tinh tế của trà tạo nên sự cân bằng hoàn mỹ cho buổi tiệc trà chiều quý phái...",
                        ThumbnailUrl = "https://images.unsplash.com/photo-1517256064527-09c73fc73e38?auto=format&fit=crop&w=600&q=80",
                        AuthorName = "Chuyên Gia Ẩm Thực Hương Cake",
                        IsPublished = true,
                        PublishedAt = DateTimeOffset.UtcNow
                    },
                    new Article
                    {
                        Title = "Dòng Bánh Ăn Kiêng Healthy: Ít Đường, Giàu Chất Xơ Cùng Bột Hạnh Nhân",
                        Slug = "dong-banh-an-kieng-healthy",
                        Summary = "Thưởng thức bánh ngọt không lo tăng cân với công thức bột nguyên cám, đường ăn kiêng Isomalt và trái cây tươi tự nhiên.",
                        Content = "Hương Cake tự hào ra mắt bộ sưu tập bánh Healthy Keto và Eat Clean dành riêng cho người theo lối sống lành mạnh và giữ gìn vóc dáng...",
                        ThumbnailUrl = "https://images.unsplash.com/photo-1509440159596-0249088772ff?auto=format&fit=crop&w=600&q=80",
                        AuthorName = "Bếp Trưởng Hương Cake",
                        IsPublished = true,
                        PublishedAt = DateTimeOffset.UtcNow
                    }
                };
                await _context.Articles.AddRangeAsync(sampleArticles);
                await _context.SaveChangesAsync();
            }

            // Đồng bộ lại các bài viết và trang cũ nếu có
            var oldArticles = await _context.Articles.ToListAsync();
            foreach (var a in oldArticles)
            {
                if (a.Slug == "huong-dan-paracetamol" || a.Title.Contains("Paracetamol"))
                {
                    a.Title = "Bí Quyết Làm Bánh Croissant Bơ Pháp Chuẩn Ngàn Lớp Thơm Ngon Tại Nhà";
                    a.Slug = "bi-quyet-lam-banh-croissant";
                    a.Summary = "Khám phá kỹ thuật cán bơ lạnh tảng và ủ men chậm tạo nên thớ bánh tổ ong giòn rụm béo ngậy.";
                    a.ThumbnailUrl = "https://images.unsplash.com/photo-1555507036-ab1f4038808a?auto=format&fit=crop&w=600&q=80";
                    a.AuthorName = "Bếp Trưởng Hương Cake";
                }
                else if (a.Slug == "tuong-tac-khang-sinh" || a.Title.Contains("Kháng sinh"))
                {
                    a.Title = "Nghệ Thuật Kết Hợp Hương Vị: Bánh Ngọt Và Trà Chiều Anh Quốc";
                    a.Slug = "banh-ngot-va-tra-chieu";
                    a.Summary = "Gợi ý chọn trà hoa cúc và trà thảo mộc đi kèm từng dòng bánh tươi Hương Cake.";
                    a.ThumbnailUrl = "https://images.unsplash.com/photo-1517256064527-09c73fc73e38?auto=format&fit=crop&w=600&q=80";
                    a.AuthorName = "Chuyên Gia Ẩm Thực Hương Cake";
                }
                else if (a.Slug == "phong-ngua-tieu-duong" || a.Title.Contains("Đái tháo đường"))
                {
                    a.Title = "Dòng Bánh Ăn Kiêng Healthy: Ít Đường, Giàu Chất Xơ Cùng Bột Hạnh Nhân";
                    a.Slug = "dong-banh-an-kieng-healthy";
                    a.Summary = "Thưởng thức bánh ngọt không lo tăng cân với công thức bột nguyên cám ít đường.";
                    a.ThumbnailUrl = "https://images.unsplash.com/photo-1509440159596-0249088772ff?auto=format&fit=crop&w=600&q=80";
                    a.AuthorName = "Bếp Trưởng Hương Cake";
                }
            }
            await _context.SaveChangesAsync();

            // Đồng bộ lại các trang tĩnh Pages cũ nếu có
            var oldPages = await _context.Pages.ToListAsync();
            foreach (var p in oldPages)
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
            }
            await _context.SaveChangesAsync();


            // 3. Tra cứu hoặc tạo Cây Menu MAIN_NAV
            var mainNav = await _context.Menus.FirstOrDefaultAsync(m => m.Code == "MAIN_NAV");
            if (mainNav == null)
            {
                mainNav = new Menu
                {
                    Code = "MAIN_NAV",
                    Name = "Menu Điều Hướng Chính (Front-Store)",
                    IsActive = true
                }
;
                await _context.Menus.AddAsync(mainNav);
                await _context.SaveChangesAsync();
            }


            // Đồng bộ hoặc khởi tạo các item của MAIN_NAV theo Tiệm Bánh Hương Cake
            var existingItems = await _context.MenuItems.Where(mi => mi.MenuId == mainNav.Id).ToListAsync();
            if (existingItems.Any())
            {
                foreach (var it in existingItems)
                {
                    if (it.Title == "Thuốc Kê Đơn (Rx)") { it.Title = "Bánh Sinh Nhật & Bánh Kem Tiệc"; it.Icon = "bi-cake2"; }
                    else if (it.Title == "Kháng Sinh & Kháng Viêm") { it.Title = "Bánh Kem Bắp Hoàng Gia"; it.Icon = "bi-star"; }
                    else if (it.Title == "Tim Mạch & Huyết Áp") { it.Title = "Bánh Kem Socola & Trái Cây"; it.Icon = "bi-heart"; }
                    else if (it.Title == "Thuốc Không Kê Đơn (OTC)") { it.Title = "Bánh Mousse & Cheesecake"; it.Icon = "bi-cup-hot"; }
                    else if (it.Title == "Thực Phẩm Chức Năng") { it.Title = "Bánh Mì & Pastry Nướng Nóng"; it.Icon = "bi-basket2"; }
                    else if (it.Title == "Thiết Bị Y Tế" || it.Title == "Dụng Cụ Y Tế") { it.Title = "Bánh Cupcake & Mini Cake"; it.Icon = "bi-flower1"; }
                    else if (it.Title == "Góc Y Khoa") { it.Title = "Cẩm Nang Làm Bánh & Công Thức"; it.Icon = "bi-journal-bookmark"; }
                    else if (it.Title == "Hệ Thống Nhà Thuốc") { it.Title = "Hệ Thống Tiệm Bánh Hương Cake"; it.Icon = "bi-geo-alt"; }
                    else if (it.Title == "Tương Tác Thuốc & Sữa") { it.Title = "Bí Quyết Chọn Bánh Ngon"; it.Icon = "bi-award"; }
                    else if (it.Title == "Augmentin & Amoxicillin") { it.Title = "Bánh New York Cheesecake"; it.Url = "/Home/Search?q=Cheesecake"; it.CustomUrl = "/Home/Search?q=Cheesecake"; }
                    else if (it.Title == "Cefixim 200mg") { it.Title = "Bánh Croissant Bơ Pháp"; it.Url = "/Home/Search?q=Croissant"; it.CustomUrl = "/Home/Search?q=Croissant"; }
                    else if (it.Title == "Panadol Extra Đỏ") { it.Title = "Hộp Bánh Macaron Pháp 6 Vị"; it.Url = "/Home/Search?q=Macaron"; it.CustomUrl = "/Home/Search?q=Macaron"; }
                    else if (it.Title == "Efferalgan Sủi 500mg") { it.Title = "Bánh Mousse Phúc Bồn Tử"; it.Url = "/Home/Search?q=Mousse"; it.CustomUrl = "/Home/Search?q=Mousse"; }
                    else if (it.Title == "Giảm Đau, Hạ Sốt") { it.Title = "Bánh Bông Lan & Bánh Cuộn"; it.Url = "/Home/Search?q=Bong+Lan"; }
                    else if (it.Title == "Hô Hấp & Cảm Cúm") { it.Title = "Bánh Tart Trứng & Mini Cake"; it.Url = "/Home/Search?q=Tart"; }
                    else if (it.Title.Contains("Thuốc")) { it.Title = it.Title.Replace("Thuốc", "Bánh"); }
                    else if (it.Title.Contains("Kháng Sinh")) { it.Title = "Bánh Kem Bắp Hoàng Gia"; }
                    else if (it.Title.Contains("Tim Mạch")) { it.Title = "Bánh Mì Châu Âu"; }

                    if (it.Url != null && (it.Url.Contains("/thuoc-") || it.Url.Contains("/danh-muc/")))
                    {
                        it.Url = it.Url.Replace("/thuoc-khang-sinh", "/banh-sinh-nhat-kem-tiec")
                                       .Replace("/thuoc-tim-mach", "/banh-mi-chau-au")
                                       .Replace("/thuoc-ke-don", "/banh-kem-sinh-nhat")
                                       .Replace("/thuoc-khong-ke-don", "/banh-mousse-cheesecake")
                                       .Replace("/thuc-pham-chuc-nang", "/banh-mi-pastry")
                                       .Replace("/dung-cu-y-te", "/cupcake-mini-cake")
                                       .Replace("/giam-dau-ha-sot", "/banh-bong-lan-cuon");
                    }
                }
                await _context.SaveChangesAsync();
                return;
            }

            // Lấy danh mục để gắn kết Polymorphic TargetId
            var catKeDon = await _context.Categories.FirstOrDefaultAsync(c => c.Slug == "banh-sinh-nhat-kem-tiec" || c.Slug == "banh-kem-sinh-nhat");
            var catKhongKeDon = await _context.Categories.FirstOrDefaultAsync(c => c.Slug == "banh-mousse-cheesecake");
            var catKhangSinh = await _context.Categories.FirstOrDefaultAsync(c => c.Slug == "banh-sinh-nhat-kem-tiec");
            var catTimMach = await _context.Categories.FirstOrDefaultAsync(c => c.Slug == "banh-mi-chau-au");
            var catGiamDau = await _context.Categories.FirstOrDefaultAsync(c => c.Slug == "banh-bong-lan-cuon");
            var catTpcn = await _context.Categories.FirstOrDefaultAsync(c => c.Slug == "banh-mi-pastry");
            var catDcyy = await _context.Categories.FirstOrDefaultAsync(c => c.Slug == "cupcake-mini-cake");
            var pageHeThong = await _context.Pages.FirstOrDefaultAsync(p => p.Slug == "he-thong-tiem-banh");
            var pageDoiTra = await _context.Pages.FirstOrDefaultAsync(p => p.Slug == "chinh-sach-doi-tra");
            var artBanh = await _context.Articles.FirstOrDefaultAsync(a => a.Slug == "bi-quyet-lam-banh-croissant");
            var artTra = await _context.Articles.FirstOrDefaultAsync(a => a.Slug == "banh-ngot-va-tra-chieu");

            // Nốt 1: Trang chủ
            var itemHome = new MenuItem
            {
                MenuId = mainNav.Id,
                Title = "Trang Chủ",
                Url = "/",
                TargetType = "CUSTOM_URL",
                CustomUrl = "/",
                Icon = "bi-house-heart",
                SortOrder = 1,
                DepthLevel = 1,
                IsActive = true,
                IsTargetReachable = true
            };
            await _context.MenuItems.AddAsync(itemHome);

            // Nốt 2: Bánh Sinh Nhật & Bánh Kem Tiệc
            var itemRx = new MenuItem
            {
                MenuId = mainNav.Id,
                Title = "Bánh Sinh Nhật & Bánh Kem Tiệc",
                Url = catKeDon != null ? $"/danh-muc/{catKeDon.Slug}" : "/Home/Search?q=Banh+Kem",
                TargetType = catKeDon != null ? "MEDICINE_CATEGORY" : "CUSTOM_URL",
                TargetId = catKeDon?.Id,
                BadgeText = "Hot",
                Icon = "bi-cake2",
                SortOrder = 2,
                DepthLevel = 1,
                IsActive = true,
                IsTargetReachable = true
            };
            await _context.MenuItems.AddAsync(itemRx);
            await _context.SaveChangesAsync();

            // Nhánh con của Bánh Sinh Nhật
            var itemKhangSinh = new MenuItem
            {
                MenuId = mainNav.Id,
                ParentId = itemRx.Id,
                Title = "Bánh Kem Bắp Hoàng Gia",
                Url = catKhangSinh != null ? $"/danh-muc/{catKhangSinh.Slug}" : "/Home/Search?q=Banh+Bap",
                TargetType = catKhangSinh != null ? "MEDICINE_CATEGORY" : "CUSTOM_URL",
                TargetId = catKhangSinh?.Id,
                BadgeText = "Signature",
                Icon = "bi-star",
                SortOrder = 1,
                DepthLevel = 2,
                IsActive = true,
                IsTargetReachable = true
            };
            var itemTimMach = new MenuItem
            {
                MenuId = mainNav.Id,
                ParentId = itemRx.Id,
                Title = "Bánh Kem Socola & Trái Cây",
                Url = catTimMach != null ? $"/danh-muc/{catTimMach.Slug}" : "/Home/Search?q=Socola",
                TargetType = catTimMach != null ? "MEDICINE_CATEGORY" : "CUSTOM_URL",
                TargetId = catTimMach?.Id,
                Icon = "bi-heart",
                SortOrder = 2,
                DepthLevel = 2,
                IsActive = true,
                IsTargetReachable = true
            };
            await _context.MenuItems.AddRangeAsync(itemKhangSinh, itemTimMach);
            await _context.SaveChangesAsync();

            // Cấp 3 con
            var itemAmox = new MenuItem
            {
                MenuId = mainNav.Id,
                ParentId = itemKhangSinh.Id,
                Title = "Bánh New York Cheesecake",
                Url = "/Home/Search?q=Cheesecake",
                TargetType = "CUSTOM_URL",
                CustomUrl = "/Home/Search?q=Cheesecake",
                SortOrder = 1,
                DepthLevel = 3,
                IsActive = true,
                IsTargetReachable = true
            };
            var itemCefixim = new MenuItem
            {
                MenuId = mainNav.Id,
                ParentId = itemKhangSinh.Id,
                Title = "Bánh Croissant Bơ Pháp",
                Url = "/Home/Search?q=Croissant",
                TargetType = "CUSTOM_URL",
                CustomUrl = "/Home/Search?q=Croissant",
                SortOrder = 2,
                DepthLevel = 3,
                IsActive = true,
                IsTargetReachable = true
            };
            await _context.MenuItems.AddRangeAsync(itemAmox, itemCefixim);

            // Nốt 3: Bánh Mousse & Cheesecake
            var itemOtc = new MenuItem
            {
                MenuId = mainNav.Id,
                Title = "Bánh Mousse & Cheesecake",
                Url = catKhongKeDon != null ? $"/danh-muc/{catKhongKeDon.Slug}" : "/Home/Search?q=Mousse",
                TargetType = catKhongKeDon != null ? "MEDICINE_CATEGORY" : "CUSTOM_URL",
                TargetId = catKhongKeDon?.Id,
                BadgeText = "Bán chạy",
                Icon = "bi-cup-hot",
                SortOrder = 3,
                DepthLevel = 1,
                IsActive = true,
                IsTargetReachable = true
            };
            await _context.MenuItems.AddAsync(itemOtc);
            await _context.SaveChangesAsync();

            // Nhánh con của Mousse
            var itemGiamDau = new MenuItem
            {
                MenuId = mainNav.Id,
                ParentId = itemOtc.Id,
                Title = "Bánh Bông Lan & Bánh Cuộn",
                Url = catGiamDau != null ? $"/danh-muc/{catGiamDau.Slug}" : "/Home/Search?q=Bong+Lan",
                TargetType = catGiamDau != null ? "MEDICINE_CATEGORY" : "CUSTOM_URL",
                TargetId = catGiamDau?.Id,
                Icon = "bi-egg-fried",
                SortOrder = 1,
                DepthLevel = 2,
                IsActive = true,
                IsTargetReachable = true
            };
            var itemHoCam = new MenuItem
            {
                MenuId = mainNav.Id,
                ParentId = itemOtc.Id,
                Title = "Bánh Tart Trứng & Mini Cake",
                Url = "/Home/Search?q=Tart",
                TargetType = "CUSTOM_URL",
                CustomUrl = "/Home/Search?q=Tart",
                Icon = "bi-flower1",
                SortOrder = 2,
                DepthLevel = 2,
                IsActive = true,
                IsTargetReachable = true
            };
            await _context.MenuItems.AddRangeAsync(itemGiamDau, itemHoCam);
            await _context.SaveChangesAsync();

            // Cấp 3
            var itemMacaron = new MenuItem
            {
                MenuId = mainNav.Id,
                ParentId = itemGiamDau.Id,
                Title = "Hộp Bánh Macaron Pháp 6 Vị",
                Url = "/Home/Search?q=Macaron",
                TargetType = "CUSTOM_URL",
                CustomUrl = "/Home/Search?q=Macaron",
                SortOrder = 1,
                DepthLevel = 3,
                IsActive = true,
                IsTargetReachable = true
            };
            var itemEfferalgan = new MenuItem
            {
                MenuId = mainNav.Id,
                ParentId = itemGiamDau.Id,
                Title = "Bánh Mousse Phúc Bồn Tử",
                Url = "/Home/Search?q=Mousse",
                TargetType = "CUSTOM_URL",
                CustomUrl = "/Home/Search?q=Mousse",
                SortOrder = 2,
                DepthLevel = 3,
                IsActive = true,
                IsTargetReachable = true
            };
            await _context.MenuItems.AddRangeAsync(itemMacaron, itemEfferalgan);

            // Nốt 4: Bánh Mì & Pastry Nướng Nóng
            var itemTpcn = new MenuItem
            {
                MenuId = mainNav.Id,
                Title = "Bánh Mì & Pastry Nướng Nóng",
                Url = catTpcn != null ? $"/danh-muc/{catTpcn.Slug}" : "/Home/Search?q=Pastry",
                TargetType = catTpcn != null ? "MEDICINE_CATEGORY" : "CUSTOM_URL",
                TargetId = catTpcn?.Id,
                BadgeText = "Mới ra lò",
                Icon = "bi-basket2",
                SortOrder = 4,
                DepthLevel = 1,
                IsActive = true,
                IsTargetReachable = true
            };
            await _context.MenuItems.AddAsync(itemTpcn);

            // Nốt 5: Bánh Cupcake & Mini Cake
            var itemDcyy = new MenuItem
            {
                MenuId = mainNav.Id,
                Title = "Bánh Cupcake & Mini Cake",
                Url = catDcyy != null ? $"/danh-muc/{catDcyy.Slug}" : "/Home/Search?q=Cupcake",
                TargetType = catDcyy != null ? "MEDICINE_CATEGORY" : "CUSTOM_URL",
                TargetId = catDcyy?.Id,
                Icon = "bi-flower1",
                SortOrder = 5,
                DepthLevel = 1,
                IsActive = true,
                IsTargetReachable = true
            };
            await _context.MenuItems.AddAsync(itemDcyy);

            // Nốt 6: Cẩm Nang Bánh & Công Thức
            var itemHealth = new MenuItem
            {
                MenuId = mainNav.Id,
                Title = "Cẩm Nang Làm Bánh & Công Thức",
                Url = artBanh != null ? $"/suc-khoe/{artBanh.Slug}" : "/suc-khoe",
                TargetType = artBanh != null ? "ARTICLE" : "CUSTOM_URL",
                TargetId = artBanh?.Id,
                BadgeText = "Bí quyết",
                Icon = "bi-journal-bookmark",
                SortOrder = 6,
                DepthLevel = 1,
                IsActive = true,
                IsTargetReachable = true
            };
            await _context.MenuItems.AddAsync(itemHealth);
            await _context.SaveChangesAsync();

            if (artTra != null)
            {
                var itemSubArticle = new MenuItem
                {
                    MenuId = mainNav.Id,
                    ParentId = itemHealth.Id,
                    Title = "Nghệ Thuật Bánh Ngọt & Trà Chiều",
                    Url = $"/suc-khoe/{artTra.Slug}",
                    TargetType = "ARTICLE",
                    TargetId = artTra.Id,
                    Icon = "bi-award",
                    SortOrder = 1,
                    DepthLevel = 2,
                    IsActive = true,
                    IsTargetReachable = true
                };
                await _context.MenuItems.AddAsync(itemSubArticle);
            }

            // Nốt 7: Hệ Thống Tiệm Bánh Hương Cake
            var itemLocations = new MenuItem
            {
                MenuId = mainNav.Id,
                Title = "Hệ Thống Tiệm Bánh Hương Cake",
                Url = pageHeThong != null ? $"/trang/{pageHeThong.Slug}" : "/trang/he-thong-tiem-banh",
                TargetType = pageHeThong != null ? "STATIC_PAGE" : "CUSTOM_URL",
                TargetId = pageHeThong?.Id,
                Icon = "bi-geo-alt",
                SortOrder = 7,
                DepthLevel = 1,
                IsActive = true,
                IsTargetReachable = true
            };
            await _context.MenuItems.AddAsync(itemLocations);

            await _context.SaveChangesAsync();
            _logger.LogInformation("Đã khởi tạo thành công cây phân cấp menu chính MAIN_NAV Tiệm Bánh Hương Cake.");
        }

    }
}
