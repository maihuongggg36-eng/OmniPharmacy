using System;
using System.Collections.Generic;

namespace OmniPharmacy.Application.DTOs
{
    /// <summary>
    /// Kết quả chuẩn của các nghiệp vụ quản trị (tạo/sửa/xóa user, menu...).
    /// </summary>
    public class AdminOperationResult
    {
        public bool Success { get; set; }
        public string Message { get; set; } = string.Empty;
        public Guid? EntityId { get; set; }

        public static AdminOperationResult Ok(string message, Guid? entityId = null) =>
            new() { Success = true, Message = message, EntityId = entityId };

        public static AdminOperationResult Fail(string message) =>
            new() { Success = false, Message = message };
    }

    public class PagedResult<T>
    {
        public List<T> Items { get; set; } = new();
        public int Page { get; set; } = 1;
        public int PageSize { get; set; } = 15;
        public int TotalItems { get; set; }
        public int TotalPages => PageSize <= 0 ? 0 : (int)Math.Ceiling(TotalItems / (double)PageSize);
        public bool HasPreviousPage => Page > 1;
        public bool HasNextPage => Page < TotalPages;
    }

    // =========================================================================
    // QUẢN LÝ TÀI KHOẢN NGƯỜI DÙNG
    // =========================================================================
    public class UserListItemDto
    {
        public Guid Id { get; set; }
        public string Username { get; set; } = string.Empty;
        public string FullName { get; set; } = string.Empty;
        public string? Email { get; set; }
        public string PhoneNumber { get; set; } = string.Empty;
        public string? PharmacistLicenseNo { get; set; }
        public bool IsActive { get; set; }
        public DateTimeOffset CreatedAt { get; set; }
        public List<Guid> RoleIds { get; set; } = new();
        public List<string> RoleCodes { get; set; } = new();
        public List<string> RoleNames { get; set; } = new();
    }

    public class CreateUserRequest
    {
        public string Username { get; set; } = string.Empty;
        public string Password { get; set; } = string.Empty;
        public string FullName { get; set; } = string.Empty;
        public string PhoneNumber { get; set; } = string.Empty;
        public string? Email { get; set; }
        public string? PharmacistLicenseNo { get; set; }
        public List<Guid> RoleIds { get; set; } = new();
        public List<string>? AssignedModules { get; set; }
        public List<Guid>? AssignedMenuItemIds { get; set; }
    }

    public class UpdateUserRequest
    {
        public Guid Id { get; set; }
        public string? Username { get; set; }
        public string FullName { get; set; } = string.Empty;
        public string PhoneNumber { get; set; } = string.Empty;
        public string? Email { get; set; }
        public string? PharmacistLicenseNo { get; set; }
        public List<Guid> RoleIds { get; set; } = new();
        public List<Guid>? AssignedMenuItemIds { get; set; }
    }

    public class ResetPasswordRequest
    {
        public Guid UserId { get; set; }
        public string NewPassword { get; set; } = string.Empty;
    }

    public class SetUserStatusRequest
    {
        public Guid UserId { get; set; }
        public bool IsActive { get; set; }
    }

    public class DeleteUserRequest
    {
        public Guid UserId { get; set; }
    }

    public class UserRoleDetailItemDto
    {
        public Guid RoleId { get; set; }
        public string Code { get; set; } = string.Empty;
        public string Name { get; set; } = string.Empty;
        public string? Description { get; set; }
    }

    public class UserPermissionOverrideItemDto
    {
        public string Code { get; set; } = string.Empty;
        public string Name { get; set; } = string.Empty;
        public string ModuleGroup { get; set; } = string.Empty;
        public bool IsGranted { get; set; }
        public DateTimeOffset AssignedAt { get; set; }
    }

    /// <summary>
    /// Hồ sơ thông tin chi tiết của từng cá nhân người dùng.
    /// </summary>
    public class UserDetailDto
    {
        public Guid Id { get; set; }
        public string Username { get; set; } = string.Empty;
        public string FullName { get; set; } = string.Empty;
        public string? Email { get; set; }
        public string PhoneNumber { get; set; } = string.Empty;
        public string? PharmacistLicenseNo { get; set; }
        public DateTime? DateOfBirth { get; set; }
        public int? BirthdayRewardClaimedYear { get; set; }
        public DateTimeOffset? BirthdayRewardClaimedAt { get; set; }
        public string? LoyaltyTierOverride { get; set; }
        public bool IsActive { get; set; }
        public DateTimeOffset CreatedAt { get; set; }
        public DateTimeOffset? UpdatedAt { get; set; }

        public List<UserRoleDetailItemDto> Roles { get; set; } = new();
        public List<UserPermissionOverrideItemDto> Overrides { get; set; } = new();
        public List<string> EffectivePermissions { get; set; } = new();
        public int EffectivePermissionCount { get; set; }

        public int CustomerOrderCount { get; set; }
        public int CreatedOrderCount { get; set; }
        public int WarehouseReceiptCount { get; set; }
        public List<SystemAuditEntryDto> RecentAudits { get; set; } = new();
    }

    public class SelfUpdateProfileRequest
    {
        public string FullName { get; set; } = string.Empty;
        public string PhoneNumber { get; set; } = string.Empty;
        public string? Email { get; set; }
        public DateTime? DateOfBirth { get; set; }
    }

    public class SelfChangePasswordRequest
    {
        public string CurrentPassword { get; set; } = string.Empty;
        public string NewPassword { get; set; } = string.Empty;
        public string ConfirmPassword { get; set; } = string.Empty;
    }

    // =========================================================================
    // TỔNG QUAN HỆ THỐNG (DASHBOARD CỦA QUẢN TRỊ VIÊN)
    // =========================================================================
    public class RoleUserCountDto
    {
        public string RoleCode { get; set; } = string.Empty;
        public string RoleName { get; set; } = string.Empty;
        public int UserCount { get; set; }
    }

    public class SystemAuditEntryDto
    {
        public DateTimeOffset ChangedAt { get; set; }
        public string Action { get; set; } = string.Empty;
        public string TableName { get; set; } = string.Empty;
        public string ActorName { get; set; } = "Hệ thống";
    }

    public class SystemDashboardViewModel
    {
        public int TotalUsers { get; set; }
        public int ActiveUsers { get; set; }
        public int LockedUsers { get; set; }
        public int TotalMenuItems { get; set; }
        public List<RoleUserCountDto> UsersByRole { get; set; } = new();
        public List<UserListItemDto> RecentUsers { get; set; } = new();
        public List<SystemAuditEntryDto> RecentAudit { get; set; } = new();
    }

    // =========================================================================
    // QUẢN LÝ MENU
    // =========================================================================
    public class MenuSummaryDto
    {
        public Guid Id { get; set; }
        public string Code { get; set; } = string.Empty;
        public string Name { get; set; } = string.Empty;
        public bool IsActive { get; set; }
        public int ItemCount { get; set; }
    }

    public class MenuAdminItemDto
    {
        public Guid Id { get; set; }
        public Guid MenuId { get; set; }
        public Guid? ParentId { get; set; }
        public string Title { get; set; } = string.Empty;
        public string Url { get; set; } = "#";
        public string? TargetType { get; set; }
        public Guid? TargetId { get; set; }
        public string? CustomUrl { get; set; }
        public string? Icon { get; set; }
        public string? BadgeText { get; set; }
        public int SortOrder { get; set; }
        public int DepthLevel { get; set; } = 1;
        public bool IsActive { get; set; } = true;
        public bool IsTargetReachable { get; set; } = true;
        public string? RequiredPermission { get; set; }
        public List<MenuAdminItemDto> Children { get; set; } = new();
    }

    public class MenuTargetOptionDto
    {
        public Guid Id { get; set; }
        public string Name { get; set; } = string.Empty;
    }

    public class MenuTargetOptionsDto
    {
        public List<MenuTargetOptionDto> Pages { get; set; } = new();
        public List<MenuTargetOptionDto> Categories { get; set; } = new();
        public List<MenuTargetOptionDto> Articles { get; set; } = new();
        public List<string> Permissions { get; set; } = new();
        public List<RoleOptionDto> Roles { get; set; } = new();
    }

    public class UserPermissionSummaryDto
    {
        public Guid UserId { get; set; }
        public string Username { get; set; } = string.Empty;
        public string FullName { get; set; } = string.Empty;
        public bool IsSuperAdmin { get; set; }
        public List<Guid> RoleIds { get; set; } = new();
        public List<string> RoleNames { get; set; } = new();
        public List<string> RoleCodes { get; set; } = new();
        public List<string> AssignedModules { get; set; } = new();
        public List<string> EffectivePermissions { get; set; } = new();
        public List<RoleOptionDto> AllRoles { get; set; } = new();
        public List<PermissionModuleDto> AllModules { get; set; } = new();
        public bool HasCustomMenuAssignments { get; set; }
        public List<Guid> AllowedMenuItemIds { get; set; } = new();
        public List<MenuItemDto> AdminMenuTree { get; set; } = new();
    }

    public class SaveUserPermissionsRequest
    {
        public Guid UserId { get; set; }
        public List<Guid> RoleIds { get; set; } = new();
        public List<string> AssignedModules { get; set; } = new();
        public List<string>? SpecificPermissions { get; set; }
        public List<Guid>? AssignedMenuItemIds { get; set; }
    }

    public class SaveMenuItemRequest
    {
        /// <summary>Null = thêm mới, có giá trị = cập nhật.</summary>
        public Guid? Id { get; set; }
        public Guid MenuId { get; set; }
        public Guid? ParentId { get; set; }
        public string Title { get; set; } = string.Empty;
        /// <summary>CUSTOM_URL | STATIC_PAGE | MEDICINE_CATEGORY | ARTICLE</summary>
        public string? TargetType { get; set; } = "CUSTOM_URL";
        public Guid? TargetId { get; set; }
        public string? CustomUrl { get; set; }
        public string? Icon { get; set; }
        public string? BadgeText { get; set; }
        public int SortOrder { get; set; }
        public bool IsActive { get; set; } = true;
        public string? RequiredPermission { get; set; }
    }

    public class DeleteMenuItemRequest
    {
        public Guid Id { get; set; }
    }

    public class SetMenuItemActiveRequest
    {
        public Guid Id { get; set; }
        public bool IsActive { get; set; }
    }

    public class MoveMenuItemRequest
    {
        public Guid Id { get; set; }
        /// <summary>"up" hoặc "down"</summary>
        public string Direction { get; set; } = "up";
    }
}

