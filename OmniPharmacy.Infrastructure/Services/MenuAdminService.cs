using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Text.RegularExpressions;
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
    public class MenuAdminService : IMenuAdminService
    {
        public const string AdminSidebarCode = "ADMIN_SIDEBAR";
        private const string LegacyMenuCode = "MAIN_MENU";
        private const string MenuAdminUrl = "/MenuAdmin";
        private const int MaxDepth = 3;

        private static readonly string[] AllowedTargetTypes = { "CUSTOM_URL", "STATIC_PAGE", "MEDICINE_CATEGORY", "ARTICLE" };
        private static readonly Regex IconRegex = new(@"^[A-Za-z0-9_\- ]{0,100}$", RegexOptions.Compiled);
        private static readonly Regex PermissionRegex = new(@"^[A-Za-z0-9_.:, \-]{1,200}$", RegexOptions.Compiled);

        private readonly ApplicationDbContext _context;
        private readonly ILogger<MenuAdminService> _logger;

        public MenuAdminService(ApplicationDbContext context, ILogger<MenuAdminService> logger)
        {
            _context = context;
            _logger = logger;
        }

        // =========================================================================
        // 1. ĐỌC DỮ LIỆU
        // =========================================================================
        public async Task<List<MenuSummaryDto>> GetMenusAsync()
        {
            var menus = await _context.Menus
                .AsNoTracking()
                .Where(m => m.Code != LegacyMenuCode) // MAIN_MENU là menu cũ, không còn được hiển thị ở đâu
                .Select(m => new MenuSummaryDto
                {
                    Id = m.Id,
                    Code = m.Code,
                    Name = m.Name,
                    IsActive = m.IsActive,
                    ItemCount = m.Items.Count
                })
                .ToListAsync();

            return menus
                .OrderBy(m => m.Code == AdminSidebarCode ? 0 : m.Code == "MAIN_NAV" ? 1 : 2)
                .ThenBy(m => m.Name)
                .ToList();
        }

        public async Task<List<MenuAdminItemDto>> GetItemTreeAsync(Guid menuId)
        {
            var items = await _context.MenuItems
                .AsNoTracking()
                .Where(mi => mi.MenuId == menuId)
                .ToListAsync();

            var dtos = items.ToDictionary(i => i.Id, i => new MenuAdminItemDto
            {
                Id = i.Id,
                MenuId = i.MenuId,
                ParentId = i.ParentId,
                Title = i.Title,
                Url = i.Url,
                TargetType = i.TargetType,
                TargetId = i.TargetId,
                CustomUrl = i.CustomUrl,
                Icon = i.Icon,
                BadgeText = i.BadgeText,
                SortOrder = i.SortOrder,
                DepthLevel = i.DepthLevel,
                IsActive = i.IsActive,
                IsTargetReachable = i.IsTargetReachable,
                RequiredPermission = i.RequiredPermission
            });

            var roots = new List<MenuAdminItemDto>();
            foreach (var dto in dtos.Values)
            {
                if (dto.ParentId.HasValue && dtos.TryGetValue(dto.ParentId.Value, out var parent))
                    parent.Children.Add(dto);
                else
                    roots.Add(dto);
            }

            SortRecursive(roots);
            return roots;
        }

        public async Task<MenuTargetOptionsDto> GetTargetOptionsAsync()
        {
            var options = new MenuTargetOptionsDto
            {
                Pages = await _context.Pages.AsNoTracking().Where(p => p.IsPublished)
                    .OrderBy(p => p.Title).Select(p => new MenuTargetOptionDto { Id = p.Id, Name = p.Title }).ToListAsync(),
                Categories = await _context.Categories.AsNoTracking().Where(c => c.IsActive)
                    .OrderBy(c => c.Name).Select(c => new MenuTargetOptionDto { Id = c.Id, Name = c.Name }).ToListAsync(),
                Articles = await _context.Articles.AsNoTracking().Where(a => a.IsPublished)
                    .OrderBy(a => a.Title).Select(a => new MenuTargetOptionDto { Id = a.Id, Name = a.Title }).ToListAsync()
            };

            var codes = new SortedSet<string>(StringComparer.Ordinal);
            var dbPermissions = await _context.Permissions.AsNoTracking()
                .Select(p => new { p.ModuleGroup, p.Action }).ToListAsync();
            foreach (var p in dbPermissions)
            {
                codes.Add(CanonicalPermission(PermissionCodes.Build(p.ModuleGroup, p.Action)));
            }

            foreach (var module in PermissionService.StandardModules)
            {
                foreach (var action in new[] { "VIEW", "CREATE", "EDIT", "DELETE", "APPROVE", "EXPORT" })
                {
                    codes.Add($"{module}:{action}");
                }
            }

            options.Permissions = codes.ToList();
            options.Roles = await _context.Roles.AsNoTracking()
                .OrderBy(r => r.Code == "SUPER_ADMIN" ? 0 : r.Code == "ADMIN" ? 1 : 2)
                .Select(r => new RoleOptionDto
                {
                    Id = r.Id,
                    Code = r.Code,
                    Name = r.Name,
                    Description = r.Description,
                    IsSystem = r.IsSystem
                })
                .ToListAsync();

            return options;
        }

        // =========================================================================
        // 2. THÊM / SỬA ĐẦU MỤC
        // =========================================================================
        public async Task<AdminOperationResult> SaveItemAsync(SaveMenuItemRequest request, Guid actorId)
        {
            if (request == null) return AdminOperationResult.Fail("Dữ liệu không hợp lệ.");

            var title = (request.Title ?? string.Empty).Trim();
            if (title.Length == 0 || title.Length > 150)
                return AdminOperationResult.Fail("Tên đầu mục là bắt buộc và tối đa 150 ký tự.");

            var icon = string.IsNullOrWhiteSpace(request.Icon) ? null : request.Icon.Trim();
            if (icon != null && !IconRegex.IsMatch(icon))
                return AdminOperationResult.Fail("Biểu tượng chỉ được gồm chữ cái, số, dấu gạch và khoảng trắng (vd: bi-cake2 text-primary).");

            var badge = string.IsNullOrWhiteSpace(request.BadgeText) ? null : request.BadgeText.Trim();
            if (badge != null && badge.Length > 50)
                return AdminOperationResult.Fail("Nhãn (badge) tối đa 50 ký tự.");

            string? requiredPermission = null;
            if (!string.IsNullOrWhiteSpace(request.RequiredPermission))
            {
                var raw = request.RequiredPermission.Trim();
                if (!PermissionRegex.IsMatch(raw))
                    return AdminOperationResult.Fail("Mã quyền hoặc vai trò yêu cầu không hợp lệ (vd: MEDICINE:VIEW hoặc ROLE:ADMIN).");

                var tokens = raw.Split(new[] { ',', ';' }, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
                var processed = tokens.Select(t =>
                {
                    if (t.StartsWith("ROLE:", StringComparison.OrdinalIgnoreCase))
                        return "ROLE:" + t.Substring(5).Trim().ToUpperInvariant();
                    return CanonicalPermission(PermissionCodes.Normalize(t));
                });
                requiredPermission = string.Join(",", processed);
            }

            var menu = await _context.Menus.FirstOrDefaultAsync(m => m.Id == request.MenuId);
            if (menu == null) return AdminOperationResult.Fail("Không tìm thấy menu.");

            var items = await _context.MenuItems.Where(mi => mi.MenuId == menu.Id).ToListAsync();

            MenuItem? item = null;
            if (request.Id.HasValue)
            {
                item = items.FirstOrDefault(i => i.Id == request.Id.Value);
                if (item == null) return AdminOperationResult.Fail("Không tìm thấy đầu mục cần sửa.");
            }

            // ----- Kiểm tra đầu mục cha & độ sâu -----
            MenuItem? parent = null;
            if (request.ParentId.HasValue)
            {
                parent = items.FirstOrDefault(i => i.Id == request.ParentId.Value);
                if (parent == null) return AdminOperationResult.Fail("Đầu mục cha không tồn tại trong menu này.");

                if (item != null && (parent.Id == item.Id || GetDescendants(items, item.Id).Any(d => d.Id == parent.Id)))
                    return AdminOperationResult.Fail("Không thể đặt đầu mục làm con của chính nó hoặc của mục con của nó.");
            }

            var newDepth = (parent?.DepthLevel ?? 0) + 1;
            var subtreeHeight = item == null ? 1 : GetSubtreeHeight(items, item.Id);
            if (newDepth + subtreeHeight - 1 > MaxDepth)
                return AdminOperationResult.Fail($"Menu chỉ hỗ trợ tối đa {MaxDepth} cấp.");

            // ----- Phân giải đích đến -----
            var targetType = string.IsNullOrWhiteSpace(request.TargetType) ? "CUSTOM_URL" : request.TargetType.Trim().ToUpperInvariant();
            if (!AllowedTargetTypes.Contains(targetType))
                return AdminOperationResult.Fail("Loại liên kết không hợp lệ.");

            string resolvedUrl;
            string? customUrl = null;
            Guid? targetId = null;

            if (targetType == "CUSTOM_URL")
            {
                customUrl = (request.CustomUrl ?? string.Empty).Trim();
                var urlError = ValidateUrl(customUrl);
                if (urlError != null) return AdminOperationResult.Fail(urlError);
                resolvedUrl = customUrl;
            }
            else
            {
                if (!request.TargetId.HasValue || request.TargetId.Value == Guid.Empty)
                    return AdminOperationResult.Fail("Vui lòng chọn đối tượng liên kết.");

                targetId = request.TargetId.Value;
                var resolved = await ResolveTargetUrlAsync(targetType, targetId.Value);
                if (resolved == null) return AdminOperationResult.Fail("Đối tượng liên kết không tồn tại hoặc đã bị ẩn.");
                resolvedUrl = resolved;
            }

            // ----- Ghi dữ liệu -----
            var isNew = item == null;
            if (item == null)
            {
                item = new MenuItem { MenuId = menu.Id };
                _context.MenuItems.Add(item);
                items.Add(item);
            }

            var siblings = items.Where(i => i.Id != item.Id && i.ParentId == request.ParentId).ToList();
            var sortOrder = request.SortOrder > 0
                ? request.SortOrder
                : (isNew ? (siblings.Count == 0 ? 1 : siblings.Max(s => s.SortOrder) + 1) : item.SortOrder);

            var oldSnapshot = isNew ? null : new { item.Title, item.Url, item.ParentId, item.IsActive, item.RequiredPermission };

            item.ParentId = request.ParentId;
            item.Title = title;
            item.Url = resolvedUrl;
            item.TargetType = targetType;
            item.TargetId = targetId;
            item.CustomUrl = customUrl;
            item.Icon = icon;
            item.BadgeText = badge;
            item.SortOrder = sortOrder;
            item.IsActive = request.IsActive;
            item.RequiredPermission = requiredPermission;
            item.IsTargetReachable = true;
            item.DepthLevel = newDepth;
            item.NodePath = $"{parent?.NodePath ?? string.Empty}/{item.Id}";

            // Cập nhật lại độ sâu / đường dẫn nút của toàn bộ cây con (khi đổi cha)
            RecomputeSubtree(items, item);

            AddAudit(isNew ? "MENU_ITEM_CREATE" : "MENU_ITEM_UPDATE", item.Id, actorId, oldSnapshot,
                new { item.Title, item.Url, item.ParentId, item.IsActive, item.RequiredPermission, Menu = menu.Code });

            return await SaveAsync(AdminOperationResult.Ok(
                isNew ? $"Đã thêm đầu mục '{title}'." : $"Đã cập nhật đầu mục '{title}'.", item.Id));
        }

        // =========================================================================
        // 3. XÓA ĐẦU MỤC (KÈM TOÀN BỘ MỤC CON)
        // =========================================================================
        public async Task<AdminOperationResult> DeleteItemAsync(Guid itemId, Guid actorId)
        {
            var target = await _context.MenuItems.Include(mi => mi.Menu).FirstOrDefaultAsync(mi => mi.Id == itemId);
            if (target == null) return AdminOperationResult.Fail("Không tìm thấy đầu mục.");

            var items = await _context.MenuItems.Where(mi => mi.MenuId == target.MenuId).ToListAsync();
            var subtree = GetDescendants(items, target.Id).Append(target).ToList();
            var subtreeIds = subtree.Select(s => s.Id).ToHashSet();

            if (WouldRemoveLastProtectedMenuManager(target.Menu.Code, items, subtreeIds))
                return AdminOperationResult.Fail("Không thể xóa mục quản lý Menu cuối cùng khỏi thanh quản trị để tránh tự khóa quyền cấu hình menu.");

            await using var tx = await _context.Database.BeginTransactionAsync();
            try
            {
                var userLinks = await _context.UserMenuItems
                    .Where(um => subtreeIds.Contains(um.MenuItemId))
                    .ToListAsync();
                if (userLinks.Count > 0)
                {
                    _context.UserMenuItems.RemoveRange(userLinks);
                }

                // Tách quan hệ cha-con trước khi xóa vì FK_menu_items_parent dùng NO_ACTION
                var hasParent = false;
                foreach (var node in subtree)
                {
                    if (node.ParentId.HasValue)
                    {
                        node.ParentId = null;
                        hasParent = true;
                    }
                }
                if (hasParent || userLinks.Count > 0)
                {
                    await _context.SaveChangesAsync();
                }

                _context.MenuItems.RemoveRange(subtree);
                AddAudit("MENU_ITEM_DELETE", target.Id, actorId,
                    new { target.Title, target.Url, Menu = target.Menu.Code, DeletedCount = subtree.Count }, null);

                await _context.SaveChangesAsync();
                await tx.CommitAsync();

                var childCount = subtree.Count - 1;
                return AdminOperationResult.Ok(childCount > 0
                    ? $"Đã xóa đầu mục '{target.Title}' và {childCount} mục con."
                    : $"Đã xóa đầu mục '{target.Title}'.");
            }
            catch (Exception ex)
            {
                await tx.RollbackAsync();
                _logger.LogError(ex, "Lỗi khi xóa đầu mục menu {ItemId}.", itemId);
                return AdminOperationResult.Fail("Không thể xóa đầu mục menu.");
            }
        }

        // =========================================================================
        // 4. BẬT / TẮT HIỂN THỊ
        // =========================================================================
        public async Task<AdminOperationResult> SetItemActiveAsync(Guid itemId, bool isActive, Guid actorId)
        {
            var target = await _context.MenuItems.Include(mi => mi.Menu).FirstOrDefaultAsync(mi => mi.Id == itemId);
            if (target == null) return AdminOperationResult.Fail("Không tìm thấy đầu mục.");

            if (!isActive)
            {
                var items = await _context.MenuItems.Where(mi => mi.MenuId == target.MenuId).ToListAsync();
                var subtree = GetDescendants(items, target.Id).Append(target).ToList();
                if (ContainsProtectedItem(target.Menu.Code, subtree))
                    return AdminOperationResult.Fail("Không thể ẩn mục 'Quản lý Menu' khỏi thanh quản trị để tránh tự khóa quyền cấu hình menu.");
            }

            target.IsActive = isActive;
            AddAudit("MENU_ITEM_TOGGLE", target.Id, actorId, null, new { target.Title, IsActive = isActive });

            return await SaveAsync(AdminOperationResult.Ok(
                isActive ? $"Đã hiện đầu mục '{target.Title}'." : $"Đã ẩn đầu mục '{target.Title}'.", target.Id));
        }

        // =========================================================================
        // 5. ĐỔI THỨ TỰ (LÊN / XUỐNG TRONG CÙNG CẤP)
        // =========================================================================
        public async Task<AdminOperationResult> MoveItemAsync(Guid itemId, string direction, Guid actorId)
        {
            var target = await _context.MenuItems.FirstOrDefaultAsync(mi => mi.Id == itemId);
            if (target == null) return AdminOperationResult.Fail("Không tìm thấy đầu mục.");

            var siblings = await _context.MenuItems
                .Where(mi => mi.MenuId == target.MenuId && mi.ParentId == target.ParentId)
                .ToListAsync();

            siblings = siblings.OrderBy(s => s.SortOrder).ThenBy(s => s.Title, StringComparer.CurrentCultureIgnoreCase).ToList();

            // Chuẩn hóa lại thứ tự 1..n để tránh trùng số thứ tự
            for (var i = 0; i < siblings.Count; i++) siblings[i].SortOrder = i + 1;

            var index = siblings.FindIndex(s => s.Id == target.Id);
            var swapWith = string.Equals(direction, "down", StringComparison.OrdinalIgnoreCase) ? index + 1 : index - 1;

            if (swapWith < 0 || swapWith >= siblings.Count)
            {
                await _context.SaveChangesAsync();
                return AdminOperationResult.Ok("Đầu mục đã ở vị trí ngoài cùng.", target.Id);
            }

            (siblings[index].SortOrder, siblings[swapWith].SortOrder) = (siblings[swapWith].SortOrder, siblings[index].SortOrder);

            AddAudit("MENU_ITEM_MOVE", target.Id, actorId, null, new { target.Title, Direction = direction });
            return await SaveAsync(AdminOperationResult.Ok("Đã thay đổi thứ tự hiển thị.", target.Id));
        }

        // =========================================================================
        // HÀM HỖ TRỢ
        // =========================================================================
        private static void SortRecursive(List<MenuAdminItemDto> nodes)
        {
            nodes.Sort((a, b) =>
            {
                var c = a.SortOrder.CompareTo(b.SortOrder);
                return c != 0 ? c : string.Compare(a.Title, b.Title, StringComparison.CurrentCultureIgnoreCase);
            });
            foreach (var n in nodes) SortRecursive(n.Children);
        }

        private static List<MenuItem> GetDescendants(List<MenuItem> all, Guid rootId)
        {
            var result = new List<MenuItem>();
            var queue = new Queue<Guid>();
            queue.Enqueue(rootId);
            while (queue.Count > 0)
            {
                var id = queue.Dequeue();
                foreach (var child in all.Where(i => i.ParentId == id))
                {
                    result.Add(child);
                    queue.Enqueue(child.Id);
                }
            }
            return result;
        }

        private static int GetSubtreeHeight(List<MenuItem> all, Guid rootId)
        {
            var children = all.Where(i => i.ParentId == rootId).ToList();
            return children.Count == 0 ? 1 : 1 + children.Max(c => GetSubtreeHeight(all, c.Id));
        }

        private static void RecomputeSubtree(List<MenuItem> all, MenuItem root)
        {
            foreach (var child in all.Where(i => i.ParentId == root.Id))
            {
                child.DepthLevel = root.DepthLevel + 1;
                child.NodePath = $"{root.NodePath}/{child.Id}";
                RecomputeSubtree(all, child);
            }
        }

        private static bool ContainsProtectedItem(string menuCode, IEnumerable<MenuItem> subtree)
        {
            return menuCode == AdminSidebarCode &&
                   subtree.Any(i => string.Equals(i.Url, MenuAdminUrl, StringComparison.OrdinalIgnoreCase) ||
                                    string.Equals(i.Url, "/Admin/Menus", StringComparison.OrdinalIgnoreCase));
        }

        private static bool WouldRemoveLastProtectedMenuManager(string menuCode, List<MenuItem> allMenuItems, HashSet<Guid> subtreeIds)
        {
            if (menuCode != AdminSidebarCode) return false;

            var deletesMenuManager = allMenuItems.Any(i =>
                subtreeIds.Contains(i.Id) &&
                (string.Equals(i.Url, MenuAdminUrl, StringComparison.OrdinalIgnoreCase) ||
                 string.Equals(i.Url, "/Admin/Menus", StringComparison.OrdinalIgnoreCase)));

            if (!deletesMenuManager) return false;

            // Cho phép xóa nếu vẫn còn ít nhất 1 mục active khác trỏ tới trang Quản lý Menu
            return !allMenuItems.Any(i =>
                !subtreeIds.Contains(i.Id) &&
                i.IsActive &&
                (string.Equals(i.Url, MenuAdminUrl, StringComparison.OrdinalIgnoreCase) ||
                 string.Equals(i.Url, "/Admin/Menus", StringComparison.OrdinalIgnoreCase)));
        }

        /// <summary>Đưa mã quyền về dạng hiển thị chuẩn (UPDATE → EDIT).</summary>
        private static string CanonicalPermission(string normalized)
        {
            var parts = normalized.Split(':');
            if (parts.Length == 2 && parts[1] == "UPDATE") return $"{parts[0]}:EDIT";
            return normalized;
        }

        private static string? ValidateUrl(string url)
        {
            if (url.Length == 0) return "Vui lòng nhập đường dẫn (URL) cho đầu mục.";
            if (url.Length > 500) return "Đường dẫn tối đa 500 ký tự.";

            if (url == "#") return null; // Mục nhóm / tiêu đề

            var isRelative = url.StartsWith("/") && !url.StartsWith("//") && !url.StartsWith("/\\");
            var isAbsoluteHttp = Uri.TryCreate(url, UriKind.Absolute, out var uri) &&
                                 (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps);

            if (!isRelative && !isAbsoluteHttp)
                return "Đường dẫn phải bắt đầu bằng '/', 'http://', 'https://' hoặc là '#' (mục nhóm).";

            return null;
        }

        private async Task<string?> ResolveTargetUrlAsync(string targetType, Guid targetId)
        {
            switch (targetType)
            {
                case "STATIC_PAGE":
                    var page = await _context.Pages.AsNoTracking().FirstOrDefaultAsync(p => p.Id == targetId && p.IsPublished);
                    return page == null ? null : $"/trang/{page.Slug}";
                case "MEDICINE_CATEGORY":
                    var cat = await _context.Categories.AsNoTracking().FirstOrDefaultAsync(c => c.Id == targetId && c.IsActive);
                    return cat == null ? null : $"/danh-muc/{cat.Slug}";
                case "ARTICLE":
                    var art = await _context.Articles.AsNoTracking().FirstOrDefaultAsync(a => a.Id == targetId && a.IsPublished);
                    return art == null ? null : $"/suc-khoe/{art.Slug}";
                default:
                    return null;
            }
        }

        private void AddAudit(string action, Guid recordId, Guid actorId, object? oldValues, object? newValues)
        {
            _context.AuditLogs.Add(new AuditLog
            {
                TableName = "menu_items",
                RecordId = recordId.ToString(),
                Action = action,
                ChangedBy = actorId == Guid.Empty ? null : actorId,
                ChangedAt = DateTimeOffset.UtcNow,
                OldValues = oldValues == null ? null : JsonSerializer.Serialize(oldValues),
                NewValues = newValues == null ? null : JsonSerializer.Serialize(newValues)
            });
        }

        private async Task<AdminOperationResult> SaveAsync(AdminOperationResult onSuccess)
        {
            try
            {
                await _context.SaveChangesAsync();
                return onSuccess;
            }
            catch (DbUpdateException ex)
            {
                _logger.LogError(ex, "Lỗi lưu dữ liệu quản trị menu.");
                return AdminOperationResult.Fail("Không thể lưu thay đổi menu.");
            }
        }
    }
}

