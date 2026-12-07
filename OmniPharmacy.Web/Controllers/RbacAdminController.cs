using System;
using System.Collections.Generic;
using System.Security.Claims;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging;
using OmniPharmacy.Application.DTOs;
using OmniPharmacy.Application.Interfaces;
using OmniPharmacy.Web.Authorization;

namespace OmniPharmacy.Web.Controllers
{
    [Authorize]
    [HasPermission("RBAC:MANAGE")]
    public class RbacAdminController : Controller
    {
        private readonly IPermissionService _permissionService;
        private readonly ILogger<RbacAdminController> _logger;

        public RbacAdminController(
            IPermissionService permissionService,
            ILogger<RbacAdminController> logger)
        {
            _permissionService = permissionService;
            _logger = logger;
        }

        // =========================================================================
        // 1. MÀN HÌNH CHÍNH QUẢN TRỊ MA TRẬN PHÂN QUYỀN: GET /RbacAdmin
        // =========================================================================
        [HttpGet]
        [HasPermission("RBAC:VIEW")]
        public async Task<IActionResult> Index(Guid? userId = null, Guid? roleId = null)
        {
            await _permissionService.SeedMissingStandardPermissionsAsync();

            var roles = await _permissionService.GetAllRolesAsync();
            var staffUsers = await _permissionService.GetStaffUsersAsync();
            var canEdit = await _permissionService.HasPermissionAsync(GetCurrentUserId(), "USER:EDIT");

            ViewBag.Roles = roles;
            ViewBag.StaffUsers = staffUsers;
            ViewBag.SelectedUserId = userId;
            ViewBag.SelectedRoleId = roleId;
            ViewBag.CanEdit = canEdit;

            return View();
        }

        // =========================================================================
        // 2. LẤY MA TRẬN PHÂN QUYỀN THEO ROLE (AJAX): GET /RbacAdmin/GetRoleMatrix
        // =========================================================================
        [HttpGet]
        [HasPermission("RBAC:VIEW")]
        public async Task<IActionResult> GetRoleMatrix(Guid roleId)
        {
            if (roleId == Guid.Empty)
            {
                return BadRequest(new { success = false, message = "RoleId không hợp lệ." });
            }

            try
            {
                var matrix = await _permissionService.GetRoleMatrixAsync(roleId);
                return Json(new { success = true, data = matrix });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Lỗi khi lấy ma trận quyền cho Role {RoleId}", roleId);
                return BadRequest(new { success = false, message = ex.Message });
            }
        }

        // =========================================================================
        // 3. LƯU MA TRẬN PHÂN QUYỀN CHO ROLE (AJAX): POST /RbacAdmin/SaveRoleMatrix
        // =========================================================================
        [HttpPost]
        [ValidateAntiForgeryToken]
        [HasPermission("USER:EDIT")]
        public async Task<IActionResult> SaveRoleMatrix([FromBody] UpdateRolePermissionsRequest request)
        {
            if (request == null || request.RoleId == Guid.Empty)
            {
                return BadRequest(new { success = false, message = "Dữ liệu yêu cầu không hợp lệ." });
            }

            var currentUserId = GetCurrentUserId();

            try
            {
                await _permissionService.UpdateRolePermissionsAsync(request.RoleId, request.PermissionIds, currentUserId);
                return Json(new { success = true, message = "Cập nhật ma trận phân quyền theo vai trò thành công!" });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Lỗi khi cập nhật quyền cho Role {RoleId}", request.RoleId);
                return BadRequest(new { success = false, message = ex.Message });
            }
        }

        // =========================================================================
        // 4. LẤY MA TRẬN GHI ĐÈ THEO USER (AJAX): GET /RbacAdmin/GetUserOverrideMatrix
        // =========================================================================
        [HttpGet]
        [HasPermission("RBAC:VIEW")]
        public async Task<IActionResult> GetUserOverrideMatrix(Guid userId)
        {
            if (userId == Guid.Empty)
            {
                return BadRequest(new { success = false, message = "UserId không hợp lệ." });
            }

            try
            {
                var matrix = await _permissionService.GetUserOverrideMatrixAsync(userId);
                return Json(new { success = true, data = matrix });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Lỗi khi lấy ma trận ghi đè cho User {UserId}", userId);
                return BadRequest(new { success = false, message = ex.Message });
            }
        }

        // =========================================================================
        // 5. LƯU GHI ĐÈ QUYỀN CHO USER (AJAX): POST /RbacAdmin/SaveUserOverride
        // =========================================================================
        [HttpPost]
        [ValidateAntiForgeryToken]
        [HasPermission("USER:EDIT")]
        public async Task<IActionResult> SaveUserOverride([FromBody] BatchSetUserOverridesRequest request)
        {
            if (request == null || request.UserId == Guid.Empty)
            {
                return BadRequest(new { success = false, message = "Dữ liệu yêu cầu không hợp lệ." });
            }

            var currentUserId = GetCurrentUserId();

            try
            {
                await _permissionService.BatchSetUserPermissionOverridesAsync(request.UserId, request.Overrides, currentUserId);
                return Json(new { success = true, message = "Cập nhật ghi đè quyền cá nhân thành công!" });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Lỗi khi cập nhật ghi đè quyền cho User {UserId}", request.UserId);
                return BadRequest(new { success = false, message = ex.Message });
            }
        }

        // =========================================================================
        // 6. RESET TOÀN BỘ OVERRIDES CỦA USER VỀ KẾ THỪA: POST /RbacAdmin/ResetUserAllOverrides
        // =========================================================================
        [HttpPost]
        [ValidateAntiForgeryToken]
        [HasPermission("USER:EDIT")]
        public async Task<IActionResult> ResetUserAllOverrides([FromQuery] Guid userId)
        {
            if (userId == Guid.Empty)
            {
                return BadRequest(new { success = false, message = "UserId không hợp lệ." });
            }

            var currentUserId = GetCurrentUserId();

            try
            {
                var matrix = await _permissionService.GetUserOverrideMatrixAsync(userId);
                var resetList = new List<UserOverrideItemRequest>();
                foreach (var mod in matrix.Modules)
                {
                    foreach (var kvp in mod.Actions)
                    {
                        if (kvp.Value != null)
                        {
                            resetList.Add(new UserOverrideItemRequest
                            {
                                PermissionId = kvp.Value.PermissionId,
                                State = OverrideState.Inherited
                            });
                        }
                    }
                }

                await _permissionService.BatchSetUserPermissionOverridesAsync(userId, resetList, currentUserId);
                return Json(new { success = true, message = "Đã xóa toàn bộ ghi đè cá nhân. Người dùng trở về trạng thái kế thừa quyền từ Vai trò." });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Lỗi khi đặt lại quyền cho User {UserId}", userId);
                return BadRequest(new { success = false, message = ex.Message });
            }
        }

        // POST: /RbacAdmin/CreateRole
        [HttpPost]
        [ValidateAntiForgeryToken]
        [HasPermission("USER:EDIT")]
        public async Task<IActionResult> CreateRole([FromBody] CreateRoleRequest request)
        {
            var result = await _permissionService.CreateRoleAsync(request, GetCurrentUserId());
            return Json(new { success = result.Success, message = result.Message, entityId = result.EntityId });
        }

        // POST: /RbacAdmin/UpdateRole
        [HttpPost]
        [ValidateAntiForgeryToken]
        [HasPermission("USER:EDIT")]
        public async Task<IActionResult> UpdateRole([FromBody] UpdateRoleRequest request)
        {
            var result = await _permissionService.UpdateRoleAsync(request, GetCurrentUserId());
            return Json(new { success = result.Success, message = result.Message, entityId = result.EntityId });
        }

        // POST: /RbacAdmin/DeleteRole
        [HttpPost]
        [ValidateAntiForgeryToken]
        [HasPermission("USER:DELETE")]
        public async Task<IActionResult> DeleteRole([FromBody] DeleteRoleRequest request)
        {
            var result = await _permissionService.DeleteRoleAsync(request.RoleId, GetCurrentUserId(), request.Force);
            return Json(new { success = result.Success, message = result.Message });
        }

        // =========================================================================
        // QUẢN LÝ DANH MỤC NỘI DUNG QUYỀN (Admin thêm / sửa / xóa)
        // =========================================================================
        [HttpGet]
        [HasPermission("RBAC:VIEW")]
        public async Task<IActionResult> GetPermissionCatalog()
        {
            var data = await _permissionService.GetPermissionCatalogAsync();
            return Json(new { success = true, data });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        [HasPermission("USER:EDIT")]
        public async Task<IActionResult> CreatePermissionModule([FromBody] SavePermissionModuleRequest request)
        {
            var result = await _permissionService.CreatePermissionModuleAsync(request, GetCurrentUserId());
            return Json(new { success = result.Success, message = result.Message });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        [HasPermission("USER:EDIT")]
        public async Task<IActionResult> RenamePermissionModule([FromBody] SavePermissionModuleRequest request)
        {
            var result = await _permissionService.RenamePermissionModuleAsync(request, GetCurrentUserId());
            return Json(new { success = result.Success, message = result.Message });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        [HasPermission("USER:DELETE")]
        public async Task<IActionResult> DeletePermissionModule([FromBody] DeletePermissionModuleRequest request)
        {
            var result = await _permissionService.DeletePermissionModuleAsync(request.ModuleGroup, GetCurrentUserId());
            return Json(new { success = result.Success, message = result.Message });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        [HasPermission("USER:EDIT")]
        public async Task<IActionResult> AddPermissionAction([FromBody] AddPermissionActionRequest request)
        {
            var result = await _permissionService.AddPermissionActionAsync(request, GetCurrentUserId());
            return Json(new { success = result.Success, message = result.Message });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        [HasPermission("USER:EDIT")]
        public async Task<IActionResult> UpdatePermission([FromBody] UpdatePermissionRequest request)
        {
            var result = await _permissionService.UpdatePermissionAsync(request, GetCurrentUserId());
            return Json(new { success = result.Success, message = result.Message });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        [HasPermission("USER:DELETE")]
        public async Task<IActionResult> DeletePermission([FromBody] DeletePermissionRequest request)
        {
            var result = await _permissionService.DeletePermissionAsync(request.PermissionId, GetCurrentUserId());
            return Json(new { success = result.Success, message = result.Message });
        }

        private Guid GetCurrentUserId()
        {
            var userIdStr = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
            if (Guid.TryParse(userIdStr, out var id))
            {
                return id;
            }
            return Guid.Empty;
        }
    }
}
