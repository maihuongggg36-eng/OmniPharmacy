using System;
using System.Linq;
using System.Security.Claims;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using OmniPharmacy.Application.DTOs;
using OmniPharmacy.Application.Interfaces;
using OmniPharmacy.Application.Security;
using OmniPharmacy.Web.Authorization;
using OmniPharmacy.Web.Models;

namespace OmniPharmacy.Web.Controllers
{
    /// <summary>
    /// Quản trị viên hệ thống: thêm, sửa, xóa, ẩn/hiện và sắp xếp các đầu mục menu.
    /// </summary>
    [Authorize]
    [HasPermission("MENU:VIEW")]
    public class MenuAdminController : Controller
    {
        private readonly IMenuAdminService _menuAdminService;
        private readonly IPermissionService _permissionService;

        public MenuAdminController(IMenuAdminService menuAdminService, IPermissionService permissionService)
        {
            _menuAdminService = menuAdminService;
            _permissionService = permissionService;
        }

        // GET: /MenuAdmin hoặc /Admin/Menus
        [HttpGet]
        [Route("MenuAdmin")]
        [Route("MenuAdmin/Index")]
        [Route("Admin/Menus")]
        [HasPermission("MENU:VIEW")]
        public async Task<IActionResult> Index(Guid? menuId)
        {
            var menus = await _menuAdminService.GetMenusAsync();
            var selected = menus.FirstOrDefault(m => m.Id == menuId)
                           ?? menus.FirstOrDefault(m => m.Code == "ADMIN_SIDEBAR")
                           ?? menus.FirstOrDefault();
            var currentUserId = GetCurrentUserId();
            var isSuperAdmin = await _permissionService.IsSuperAdminAsync(currentUserId);
            var effective = await _permissionService.GetEffectivePermissionsAsync(currentUserId);

            var model = new MenuAdminIndexViewModel
            {
                Menus = menus,
                SelectedMenu = selected,
                Items = selected == null ? new() : await _menuAdminService.GetItemTreeAsync(selected.Id),
                Options = await _menuAdminService.GetTargetOptionsAsync(),
                CanCreate = isSuperAdmin || PermissionCodes.Contains(effective, "MENU:CREATE"),
                CanEdit = isSuperAdmin || PermissionCodes.Contains(effective, "MENU:EDIT"),
                CanDelete = isSuperAdmin || PermissionCodes.Contains(effective, "MENU:DELETE")
            };

            return View(model);
        }

        // POST: /MenuAdmin/Save hoặc /Admin/Menus/Save (thêm mới khi Id = null, cập nhật khi có Id)
        [HttpPost]
        [Route("MenuAdmin/Save")]
        [Route("Admin/Menus/Save")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Save([FromBody] SaveMenuItemRequest request)
        {
            if (request == null)
            {
                return Json(new { success = false, message = "Dữ liệu không hợp lệ." });
            }

            var requiredPermission = request.Id.HasValue ? "MENU:EDIT" : "MENU:CREATE";
            if (!await _permissionService.HasPermissionAsync(GetCurrentUserId(), requiredPermission))
            {
                return StatusCode(StatusCodes.Status403Forbidden,
                    new { success = false, message = "Bạn không có quyền thực hiện thao tác này." });
            }

            var result = await _menuAdminService.SaveItemAsync(request, GetCurrentUserId());
            return Json(new { success = result.Success, message = result.Message });
        }

        // POST: /MenuAdmin/Delete hoặc /Admin/Menus/Delete
        [HttpPost]
        [Route("MenuAdmin/Delete")]
        [Route("Admin/Menus/Delete")]
        [ValidateAntiForgeryToken]
        [HasPermission("MENU:DELETE")]
        public async Task<IActionResult> Delete([FromBody] DeleteMenuItemRequest request)
        {
            if (request == null || request.Id == Guid.Empty)
            {
                return Json(new { success = false, message = "Thiếu mã đầu mục cần xóa." });
            }

            var result = await _menuAdminService.DeleteItemAsync(request.Id, GetCurrentUserId());
            return Json(new { success = result.Success, message = result.Message });
        }

        // POST: /MenuAdmin/SetActive hoặc /Admin/Menus/SetActive
        [HttpPost]
        [Route("MenuAdmin/SetActive")]
        [Route("Admin/Menus/SetActive")]
        [ValidateAntiForgeryToken]
        [HasPermission("MENU:EDIT")]
        public async Task<IActionResult> SetActive([FromBody] SetMenuItemActiveRequest request)
        {
            var result = await _menuAdminService.SetItemActiveAsync(request.Id, request.IsActive, GetCurrentUserId());
            return Json(new { success = result.Success, message = result.Message });
        }

        // POST: /MenuAdmin/Move hoặc /Admin/Menus/Move
        [HttpPost]
        [Route("MenuAdmin/Move")]
        [Route("Admin/Menus/Move")]
        [ValidateAntiForgeryToken]
        [HasPermission("MENU:EDIT")]
        public async Task<IActionResult> Move([FromBody] MoveMenuItemRequest request)
        {
            var result = await _menuAdminService.MoveItemAsync(request.Id, request.Direction, GetCurrentUserId());
            return Json(new { success = result.Success, message = result.Message });
        }

        private Guid GetCurrentUserId()
        {
            return Guid.TryParse(User.FindFirst(ClaimTypes.NameIdentifier)?.Value, out var id) ? id : Guid.Empty;
        }
    }
}

