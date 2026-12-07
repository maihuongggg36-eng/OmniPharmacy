using System;
using System.Linq;
using System.Security.Claims;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using OmniPharmacy.Application.DTOs;
using OmniPharmacy.Application.Interfaces;
using OmniPharmacy.Application.Security;
using OmniPharmacy.Infrastructure.Services;
using OmniPharmacy.Web.Authorization;
using OmniPharmacy.Web.Models;

namespace OmniPharmacy.Web.Controllers
{
    /// <summary>
    /// Quản trị viên hệ thống: cấp tài khoản, đặt mật khẩu, gán vai trò, khóa / xóa tài khoản.
    /// </summary>
    [Authorize]
    [HasPermission("USER:VIEW")]
    public class UserAdminController : Controller
    {
        private const int PageSize = 12;

        private readonly IUserAdminService _userService;
        private readonly IPermissionService _permissionService;
        private readonly IMenuService _menuService;

        public UserAdminController(IUserAdminService userService, IPermissionService permissionService, IMenuService menuService)
        {
            _userService = userService;
            _permissionService = permissionService;
            _menuService = menuService;
        }

        // =========================================================================
        // 1. TRANG 1: QUẢN LÝ QUẢN TRỊ VIÊN & NHÂN SỰ: GET /UserAdmin hoặc /UserAdmin/Admins
        // =========================================================================
        [HttpGet]
        [Route("UserAdmin")]
        [Route("UserAdmin/Index")]
        [Route("UserAdmin/Admins")]
        [HasPermission("USER:VIEW")]
        public async Task<IActionResult> Index(string? q, string? role, string? status, int page = 1)
        {
            bool? isActive = status switch
            {
                "active" => true,
                "locked" => false,
                _ => null
            };

            var currentUserId = GetCurrentUserId();
            var effective = await _permissionService.GetEffectivePermissionsAsync(currentUserId);

            var adminUsers = await _userService.SearchAsync(q, role, isActive, page, PageSize, accountGroup: "ADMIN");
            var allRoles = await _permissionService.GetAllRolesAsync();
            var adminRoles = allRoles.Where(r => r.Code != "CUSTOMER").ToList();

            // Đếm tổng số lượng admin và khách hàng cho 2 tab/đường dẫn
            var allAdminsTotal = (await _userService.SearchAsync(null, null, null, 1, 1, accountGroup: "ADMIN")).TotalItems;
            var allCustomersTotal = (await _userService.SearchAsync(null, null, null, 1, 1, accountGroup: "CUSTOMER")).TotalItems;

            var adminMenuTree = await _menuService.GetMenuTreeAsync(MenuAdminService.AdminSidebarCode);

            var model = new UserAdminIndexViewModel
            {
                Users = adminUsers,
                Roles = adminRoles,
                Query = q,
                Role = role,
                Status = status,
                CurrentUserId = currentUserId,
                CanCreate = PermissionCodes.Contains(effective, "USER:CREATE"),
                CanEdit = PermissionCodes.Contains(effective, "USER:EDIT"),
                CanDelete = PermissionCodes.Contains(effective, "USER:DELETE"),
                AccountGroup = "ADMIN",
                TotalAdminsCount = allAdminsTotal,
                TotalCustomersCount = allCustomersTotal,
                AdminMenuTree = adminMenuTree
            };

            return View("Index", model);
        }

        // =========================================================================
        // 2. TRANG 2: QUẢN LÝ KHÁCH HÀNG & NGƯỜI DÙNG: GET /UserAdmin/Customers hoặc /CustomerAdmin
        // =========================================================================
        [HttpGet]
        [Route("UserAdmin/Customers")]
        [Route("CustomerAdmin")]
        [HasPermission("USER:VIEW")]
        public async Task<IActionResult> Customers(string? q, string? status, int page = 1)
        {
            bool? isActive = status switch
            {
                "active" => true,
                "locked" => false,
                _ => null
            };

            var currentUserId = GetCurrentUserId();
            var effective = await _permissionService.GetEffectivePermissionsAsync(currentUserId);

            var customerUsers = await _userService.SearchAsync(q, "CUSTOMER", isActive, page, PageSize, accountGroup: "CUSTOMER");
            var allRoles = await _permissionService.GetAllRolesAsync();

            var allAdminsTotal = (await _userService.SearchAsync(null, null, null, 1, 1, accountGroup: "ADMIN")).TotalItems;
            var allCustomersTotal = (await _userService.SearchAsync(null, null, null, 1, 1, accountGroup: "CUSTOMER")).TotalItems;

            var adminMenuTree = await _menuService.GetMenuTreeAsync(MenuAdminService.AdminSidebarCode);

            var model = new UserAdminIndexViewModel
            {
                Users = customerUsers,
                Roles = allRoles,
                Query = q,
                Role = "CUSTOMER",
                Status = status,
                CurrentUserId = currentUserId,
                CanCreate = PermissionCodes.Contains(effective, "USER:CREATE"),
                CanEdit = PermissionCodes.Contains(effective, "USER:EDIT"),
                CanDelete = PermissionCodes.Contains(effective, "USER:DELETE"),
                AccountGroup = "CUSTOMER",
                TotalAdminsCount = allAdminsTotal,
                TotalCustomersCount = allCustomersTotal,
                AdminMenuTree = adminMenuTree
            };

            return View("Customers", model);
        }

        // =========================================================================
        // 3. API LẤY & LƯU PHÂN QUYỀN TRỰC TIẾP CHO TÀI KHOẢN (ADMIN / USER)
        // =========================================================================
        [HttpGet]
        [HasPermission("USER:VIEW")]
        public async Task<IActionResult> GetUserPermissions(Guid id)
        {
            var summary = await _userService.GetUserPermissionsAsync(id);
            if (summary == null)
            {
                return NotFound(new { success = false, message = "Không tìm thấy người dùng." });
            }

            return Json(new { success = true, data = summary });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        [HasPermission("USER:EDIT")]
        public async Task<IActionResult> SaveUserPermissions([FromBody] SaveUserPermissionsRequest request)
        {
            if (request == null || request.UserId == Guid.Empty)
            {
                return BadRequest(new { success = false, message = "Dữ liệu yêu cầu không hợp lệ." });
            }

            var result = await _userService.SaveUserPermissionsAsync(request, GetCurrentUserId());
            return Json(new { success = result.Success, message = result.Message });
        }

        // GET: /UserAdmin/Detail/{id} (JSON cho modal xem thông tin nhanh)
        [HttpGet]
        [HasPermission("USER:VIEW")]
        public async Task<IActionResult> Detail(Guid id)
        {
            var detail = await _userService.GetDetailAsync(id);
            if (detail == null)
            {
                return NotFound(new { success = false, message = "Không tìm thấy người dùng." });
            }

            return Json(new { success = true, data = detail });
        }

        // GET: /UserAdmin/Profile/{id} (Trang hồ sơ cá nhân chi tiết của từng user)
        [HttpGet]
        [HasPermission("USER:VIEW")]
        public async Task<IActionResult> Profile(Guid id)
        {
            var detail = await _userService.GetDetailAsync(id);
            if (detail == null)
            {
                TempData["ErrorMessage"] = "Không tìm thấy thông tin người dùng.";
                return RedirectToAction(nameof(Index));
            }

            ViewBag.CanEdit = await _permissionService.HasPermissionAsync(GetCurrentUserId(), "USER:EDIT");
            return View(detail);
        }

        // POST: /UserAdmin/Create
        [HttpPost]
        [ValidateAntiForgeryToken]
        [HasPermission("USER:CREATE")]
        public async Task<IActionResult> Create([FromBody] CreateUserRequest request)
        {
            var result = await _userService.CreateAsync(request, GetCurrentUserId());
            return Json(new { success = result.Success, message = result.Message });
        }

        // POST: /UserAdmin/Update
        [HttpPost]
        [ValidateAntiForgeryToken]
        [HasPermission("USER:EDIT")]
        public async Task<IActionResult> Update([FromBody] UpdateUserRequest request)
        {
            var result = await _userService.UpdateAsync(request, GetCurrentUserId());
            return Json(new { success = result.Success, message = result.Message });
        }

        // POST: /UserAdmin/ResetPassword
        [HttpPost]
        [ValidateAntiForgeryToken]
        [HasPermission("USER:EDIT")]
        public async Task<IActionResult> ResetPassword([FromBody] ResetPasswordRequest request)
        {
            var result = await _userService.ResetPasswordAsync(request.UserId, request.NewPassword, GetCurrentUserId());
            return Json(new { success = result.Success, message = result.Message });
        }

        // POST: /UserAdmin/SetActive
        [HttpPost]
        [ValidateAntiForgeryToken]
        [HasPermission("USER:EDIT")]
        public async Task<IActionResult> SetActive([FromBody] SetUserStatusRequest request)
        {
            var result = await _userService.SetActiveAsync(request.UserId, request.IsActive, GetCurrentUserId());
            return Json(new { success = result.Success, message = result.Message });
        }

        // POST: /UserAdmin/Delete
        [HttpPost]
        [ValidateAntiForgeryToken]
        [HasPermission("USER:DELETE")]
        public async Task<IActionResult> Delete([FromBody] DeleteUserRequest request)
        {
            var result = await _userService.DeleteAsync(request.UserId, GetCurrentUserId());
            return Json(new { success = result.Success, message = result.Message });
        }

        // =========================================================================
        // QUẢN LÝ DANH MỤC VAI TRÒ (DÀNH CHO ADMIN)
        // =========================================================================

        // GET: /UserAdmin/GetRoles
        [HttpGet]
        [HasPermission("USER:VIEW")]
        public async Task<IActionResult> GetRoles()
        {
            var roles = await _permissionService.GetAllRolesAsync();
            return Json(new { success = true, data = roles });
        }

        // POST: /UserAdmin/CreateRole
        [HttpPost]
        [ValidateAntiForgeryToken]
        [HasPermission("USER:EDIT")]
        public async Task<IActionResult> CreateRole([FromBody] CreateRoleRequest request)
        {
            var result = await _permissionService.CreateRoleAsync(request, GetCurrentUserId());
            return Json(new { success = result.Success, message = result.Message, entityId = result.EntityId });
        }

        // POST: /UserAdmin/UpdateRole
        [HttpPost]
        [ValidateAntiForgeryToken]
        [HasPermission("USER:EDIT")]
        public async Task<IActionResult> UpdateRole([FromBody] UpdateRoleRequest request)
        {
            var result = await _permissionService.UpdateRoleAsync(request, GetCurrentUserId());
            return Json(new { success = result.Success, message = result.Message, entityId = result.EntityId });
        }

        // POST: /UserAdmin/DeleteRole
        [HttpPost]
        [ValidateAntiForgeryToken]
        [HasPermission("USER:DELETE")]
        public async Task<IActionResult> DeleteRole([FromBody] DeleteRoleRequest request)
        {
            var result = await _permissionService.DeleteRoleAsync(request.RoleId, GetCurrentUserId(), request.Force);
            return Json(new { success = result.Success, message = result.Message });
        }

        private Guid GetCurrentUserId()
        {
            return Guid.TryParse(User.FindFirst(ClaimTypes.NameIdentifier)?.Value, out var id) ? id : Guid.Empty;
        }
    }
}

