using System;
using System.Collections.Generic;
using System.Linq;
using System.Security.Claims;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Mvc;
using OmniPharmacy.Application.DTOs;
using OmniPharmacy.Application.Interfaces;
using OmniPharmacy.Infrastructure.Services;
using OmniPharmacy.Web.Models;

namespace OmniPharmacy.Web.ViewComponents
{
    public class AdminSidebarViewComponent : ViewComponent
    {
        private readonly IMenuService _menuService;
        private readonly IPermissionService _permissionService;

        public AdminSidebarViewComponent(IMenuService menuService, IPermissionService permissionService)
        {
            _menuService = menuService;
            _permissionService = permissionService;
        }

        public async Task<IViewComponentResult> InvokeAsync()
        {
            Guid? userId = null;
            if (HttpContext.User?.Identity?.IsAuthenticated == true &&
                Guid.TryParse(HttpContext.User.FindFirst(ClaimTypes.NameIdentifier)?.Value, out var parsed))
            {
                userId = parsed;
            }

            var items = await _menuService.GetVisibleMenuTreeAsync(MenuAdminService.AdminSidebarCode, userId);
            var isSuperAdmin = userId.HasValue && await _permissionService.IsSuperAdminAsync(userId.Value);
            var canManageMenu = isSuperAdmin || (userId.HasValue && await _permissionService.HasPermissionAsync(userId.Value, "MENU:VIEW"));
            Guid? sidebarMenuId = items.FirstOrDefault()?.MenuId;
            if (!sidebarMenuId.HasValue && isSuperAdmin)
            {
                sidebarMenuId = (await _menuService.GetMenuByCodeAsync(MenuAdminService.AdminSidebarCode))?.Id;
            }

            var currentPath = (HttpContext.Request.Path.Value ?? "/").TrimEnd('/');
            if (currentPath.Length == 0) currentPath = "/";

            var model = new AdminSidebarViewModel
            {
                Items = items,
                ActiveItemId = ResolveActiveItemId(items, currentPath),
                CanManageMenu = canManageMenu,
                IsSuperAdmin = isSuperAdmin,
                SidebarMenuId = sidebarMenuId
            };

            return View(model);
        }

        private static Guid? ResolveActiveItemId(List<MenuItemDto> roots, string currentPath)
        {
            var flat = new List<MenuItemDto>();
            Flatten(roots, flat);

            var candidates = flat
                .Where(i => !string.IsNullOrWhiteSpace(i.Url) && i.Url != "#" && i.Url != "/")
                .Select(i => new { Item = i, CleanUrl = NormalizePath(i.Url) })
                .Where(x => x.CleanUrl.Length > 1)
                .ToList();

            // 1. Khớp chính xác hoặc khớp theo phân đoạn đường dẫn dài nhất
            var direct = candidates
                .Where(x => string.Equals(currentPath, x.CleanUrl, StringComparison.OrdinalIgnoreCase) ||
                            currentPath.StartsWith(x.CleanUrl + "/", StringComparison.OrdinalIgnoreCase))
                .OrderByDescending(x => x.CleanUrl.Length)
                .FirstOrDefault();

            if (direct != null)
            {
                return direct.Item.Id;
            }

            // 2. Fallback cho các action con cùng phân hệ Kho (CreateReceipt / ReceiptDetails -> Receipts)
            if (currentPath.StartsWith("/Warehouse/", StringComparison.OrdinalIgnoreCase))
            {
                var receiptItem = candidates.FirstOrDefault(x =>
                    x.CleanUrl.Equals("/Warehouse/Receipts", StringComparison.OrdinalIgnoreCase));
                if (receiptItem != null) return receiptItem.Item.Id;
            }

            return null;
        }

        private static string NormalizePath(string url)
        {
            var qIdx = url.IndexOf('?');
            var clean = qIdx >= 0 ? url.Substring(0, qIdx) : url;
            clean = clean.TrimEnd('/');
            return clean.Length == 0 ? "/" : clean;
        }

        private static void Flatten(IEnumerable<MenuItemDto> nodes, List<MenuItemDto> output)
        {
            foreach (var n in nodes)
            {
                output.Add(n);
                if (n.Children.Count > 0)
                {
                    Flatten(n.Children, output);
                }
            }
        }
    }
}

