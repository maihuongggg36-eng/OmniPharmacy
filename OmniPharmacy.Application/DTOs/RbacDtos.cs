using System;
using System.Collections.Generic;

namespace OmniPharmacy.Application.DTOs
{
    /// <summary>
    /// Trạng thái ghi đè quyền cá nhân đối với một hành động
    /// </summary>
    public enum OverrideState
    {
        Inherited = 0, // Kế thừa từ Role (Mặc định)
        Granted = 1,   // Cấp thêm quyền cá nhân (is_granted = true)
        Denied = 2     // Chặn quyền cá nhân tuyệt đối (is_granted = false)
    }

    /// <summary>
    /// Dữ liệu một ô trong ma trận phân quyền
    /// </summary>
    public class PermissionCellDto
    {
        public Guid PermissionId { get; set; }
        public string PermissionCode { get; set; } = string.Empty;
        public string Action { get; set; } = string.Empty; // VIEW, CREATE, EDIT, DELETE, APPROVE, EXPORT
        public string Description { get; set; } = string.Empty;
        public bool IsAssigned { get; set; } // Dùng cho Role Matrix: Role có quyền này hay không
        public bool InheritedFromRole { get; set; } // Dùng cho User Override: Quyền này có được kế thừa từ bất kỳ Role nào của User không
        public OverrideState OverrideState { get; set; } = OverrideState.Inherited; // Inherited, Granted, Denied
        public bool EffectivePermission { get; set; } // Kết quả quyền thực tế sau Precedence Engine
        public bool IsLocked { get; set; }
        public string? LockReason { get; set; }
    }

    /// <summary>
    /// Hàng module trong bảng ma trận
    /// </summary>
    public class ModulePermissionRowDto
    {
        public string ModuleGroup { get; set; } = string.Empty; // MENU, BANNER, ARTICLE, MEDICINE, BATCH, ORDER, USER, REPORT
        public string ModuleDisplayName { get; set; } = string.Empty;
        public Dictionary<string, PermissionCellDto?> Actions { get; set; } = new();
    }

    public class RoleOptionDto
    {
        public Guid Id { get; set; }
        public string Code { get; set; } = string.Empty;
        public string Name { get; set; } = string.Empty;
        public string? Description { get; set; }
        public bool IsSystem { get; set; }
        public int UserCount { get; set; }
        public List<string> AssignedModules { get; set; } = new();
    }

    public class CreateRoleRequest
    {
        public string Code { get; set; } = string.Empty;
        public string Name { get; set; } = string.Empty;
        public string? Description { get; set; }
        public List<string>? AssignedModules { get; set; }
    }

    public class UpdateRoleRequest
    {
        public Guid Id { get; set; }
        public string Code { get; set; } = string.Empty;
        public string Name { get; set; } = string.Empty;
        public string? Description { get; set; }
        public List<string>? AssignedModules { get; set; }
    }

    public class DeleteRoleRequest
    {
        public Guid RoleId { get; set; }
        /// <summary>Admin xác nhận xóa dù vai trò đang có tài khoản được gán (các tài khoản sẽ được gỡ vai trò này).</summary>
        public bool Force { get; set; }
    }

    public class PermissionItemDto
    {
        public Guid Id { get; set; }
        public string Code { get; set; } = string.Empty;
        public string Action { get; set; } = string.Empty;
        public string? Description { get; set; }
        public int RoleCount { get; set; }
    }

    public class PermissionModuleDto
    {
        public string ModuleGroup { get; set; } = string.Empty;
        public string DisplayName { get; set; } = string.Empty;
        public bool IsStandard { get; set; }
        public List<PermissionItemDto> Permissions { get; set; } = new();
    }

    public class SavePermissionModuleRequest
    {
        public string ModuleGroup { get; set; } = string.Empty;
        public string DisplayName { get; set; } = string.Empty;
    }

    public class DeletePermissionModuleRequest
    {
        public string ModuleGroup { get; set; } = string.Empty;
    }

    public class UpdatePermissionRequest
    {
        public Guid PermissionId { get; set; }
        public string? Description { get; set; }
    }

    public class DeletePermissionRequest
    {
        public Guid PermissionId { get; set; }
    }

    public class AddPermissionActionRequest
    {
        public string ModuleGroup { get; set; } = string.Empty;
        public string Action { get; set; } = string.Empty;
        public string? Description { get; set; }
    }

    public class UserOptionDto
    {
        public Guid Id { get; set; }
        public string Username { get; set; } = string.Empty;
        public string FullName { get; set; } = string.Empty;
        public string? Email { get; set; }
        public string PhoneNumber { get; set; } = string.Empty;
        public List<string> Roles { get; set; } = new();
    }

    /// <summary>
    /// Toàn bộ ma trận quyền của một Role
    /// </summary>
    public class RolePermissionMatrixDto
    {
        public Guid RoleId { get; set; }
        public string RoleCode { get; set; } = string.Empty;
        public string RoleName { get; set; } = string.Empty;
        public List<string> StandardActions { get; set; } = new() { "VIEW", "CREATE", "EDIT", "DELETE", "APPROVE", "EXPORT" };
        public List<ModulePermissionRowDto> Modules { get; set; } = new();
    }

    /// <summary>
    /// Toàn bộ ma trận ghi đè quyền của một User
    /// </summary>
    public class UserOverrideMatrixDto
    {
        public Guid UserId { get; set; }
        public string Username { get; set; } = string.Empty;
        public string FullName { get; set; } = string.Empty;
        public List<string> UserRoles { get; set; } = new();
        public List<string> StandardActions { get; set; } = new() { "VIEW", "CREATE", "EDIT", "DELETE", "APPROVE", "EXPORT" };
        public List<ModulePermissionRowDto> Modules { get; set; } = new();
    }

    public class UpdateRolePermissionsRequest
    {
        public Guid RoleId { get; set; }
        public List<Guid> PermissionIds { get; set; } = new();
    }

    public class SetUserPermissionOverrideRequest
    {
        public Guid UserId { get; set; }
        public Guid PermissionId { get; set; }
        public OverrideState State { get; set; }
    }

    public class BatchSetUserOverridesRequest
    {
        public Guid UserId { get; set; }
        public List<UserOverrideItemRequest> Overrides { get; set; } = new();
    }

    public class UserOverrideItemRequest
    {
        public Guid PermissionId { get; set; }
        public OverrideState State { get; set; } // 0: Inherited, 1: Granted, 2: Denied
    }
}
