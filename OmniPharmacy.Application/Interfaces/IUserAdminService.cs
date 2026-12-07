using System;
using System.Threading.Tasks;
using OmniPharmacy.Application.DTOs;

namespace OmniPharmacy.Application.Interfaces
{
    /// <summary>
    /// Nghiệp vụ dành riêng cho Quản trị viên hệ thống: cấp tài khoản, đặt mật khẩu,
    /// gán vai trò, khóa/mở khóa và xóa tài khoản người dùng.
    /// </summary>
    public interface IUserAdminService
    {
        Task<PagedResult<UserListItemDto>> SearchAsync(string? keyword, string? roleCode, bool? isActive, int page, int pageSize, string? accountGroup = null);
        Task<UserDetailDto?> GetDetailAsync(Guid userId);
        Task<UserPermissionSummaryDto?> GetUserPermissionsAsync(Guid userId);
        Task<AdminOperationResult> SaveUserPermissionsAsync(SaveUserPermissionsRequest request, Guid actorId);
        Task<AdminOperationResult> CreateAsync(CreateUserRequest request, Guid actorId);
        Task<AdminOperationResult> UpdateAsync(UpdateUserRequest request, Guid actorId);
        Task<AdminOperationResult> ResetPasswordAsync(Guid userId, string newPassword, Guid actorId);
        Task<AdminOperationResult> SetActiveAsync(Guid userId, bool isActive, Guid actorId);
        Task<AdminOperationResult> DeleteAsync(Guid userId, Guid actorId);
        Task<AdminOperationResult> UpdateOwnProfileAsync(Guid userId, SelfUpdateProfileRequest request);
        Task<AdminOperationResult> ChangeOwnPasswordAsync(Guid userId, SelfChangePasswordRequest request);
        Task<SystemDashboardViewModel> GetSystemOverviewAsync();
    }
}

