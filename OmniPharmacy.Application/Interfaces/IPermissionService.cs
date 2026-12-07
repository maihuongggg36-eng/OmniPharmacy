using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using OmniPharmacy.Application.DTOs;

namespace OmniPharmacy.Application.Interfaces
{
    public interface IPermissionService
    {
        /// <summary>
        /// Kiểm tra xem một người dùng có phải là Admin Tổng (Hoàng Mai Hương / admin / SUPER_ADMIN) hay không.
        /// Admin Tổng có toàn quyền trên toàn bộ hệ thống và nhìn thấy 100% tất cả các đầu mục menu.
        /// </summary>
        Task<bool> IsSuperAdminAsync(Guid userId);

        /// <summary>
        /// Thuật toán cốt lõi 2 bước phân giải quyền (Precedence Resolution Engine):
        /// - BƯỚC 1 (User Override): Tra cứu user_permissions. Nếu is_granted == false -> CHẶN NGAY (false). Nếu is_granted == true -> CHO PHÉP NGAY (true).
        /// - BƯỚC 2 (Role Permissions): Nếu không có override -> Kiểm tra quyền trong tất cả Roles của User.
        /// </summary>
        Task<bool> HasPermissionAsync(Guid userId, string permissionCode);

        /// <summary>
        /// Tập quyền hiệu lực của người dùng (đã áp dụng Role + User Override), dạng khóa chuẩn hóa "MODULE:ACTION".
        /// Dùng với <see cref="OmniPharmacy.Application.Security.PermissionCodes.Contains"/>.
        /// </summary>
        Task<HashSet<string>> GetEffectivePermissionsAsync(Guid userId);

        /// <summary>
        /// Lấy ma trận phân quyền chi tiết của một Role (gồm 8 module x 6 action)
        /// </summary>
        Task<RolePermissionMatrixDto> GetRoleMatrixAsync(Guid roleId);

        /// <summary>
        /// Lấy ma trận quyền và trạng thái Override của một User
        /// </summary>
        Task<UserOverrideMatrixDto> GetUserOverrideMatrixAsync(Guid userId);

        /// <summary>
        /// Cập nhật danh sách quyền cho một Role
        /// </summary>
        Task UpdateRolePermissionsAsync(Guid roleId, List<Guid> permissionIds, Guid updatedBy);

        /// <summary>
        /// Thiết lập ghi đè quyền cho một User đối với 1 Permission cụ thể
        /// </summary>
        Task SetUserPermissionOverrideAsync(Guid userId, Guid permissionId, bool isGranted, Guid grantedBy);

        /// <summary>
        /// Xóa bản ghi ghi đè quyền của User để trả về trạng thái kế thừa từ Role (Inherited)
        /// </summary>
        Task ResetUserPermissionOverrideAsync(Guid userId, Guid permissionId);

        /// <summary>
        /// Cập nhật hàng loạt trạng thái ghi đè quyền của User (Batch update)
        /// </summary>
        Task BatchSetUserPermissionOverridesAsync(Guid userId, List<UserOverrideItemRequest> overrides, Guid grantedBy);

        /// <summary>
        /// Lấy danh sách tất cả các Role trong hệ thống
        /// </summary>
        Task<List<RoleOptionDto>> GetAllRolesAsync();

        /// <summary>
        /// Tạo mới một vai trò người dùng trong hệ thống
        /// </summary>
        Task<AdminOperationResult> CreateRoleAsync(CreateRoleRequest request, Guid actorId);

        /// <summary>
        /// Cập nhật tên và mô tả của vai trò
        /// </summary>
        Task<AdminOperationResult> UpdateRoleAsync(UpdateRoleRequest request, Guid actorId);

        /// <summary>
        /// Xóa vai trò tùy biến không còn sử dụng
        /// </summary>
        Task<AdminOperationResult> DeleteRoleAsync(Guid roleId, Guid actorId, bool force = false);

        /// <summary>Danh mục các phân hệ quyền và từng quyền (để Admin thêm/sửa/xóa nội dung quyền).</summary>
        Task<List<PermissionModuleDto>> GetPermissionCatalogAsync();

        /// <summary>Thêm phân hệ quyền mới (tự sinh đủ 6 hành động chuẩn).</summary>
        Task<AdminOperationResult> CreatePermissionModuleAsync(SavePermissionModuleRequest request, Guid actorId);

        /// <summary>Đổi tên hiển thị của phân hệ quyền.</summary>
        Task<AdminOperationResult> RenamePermissionModuleAsync(SavePermissionModuleRequest request, Guid actorId);

        /// <summary>Xóa phân hệ quyền tùy biến cùng toàn bộ quyền bên trong.</summary>
        Task<AdminOperationResult> DeletePermissionModuleAsync(string moduleGroup, Guid actorId);

        /// <summary>Thêm một hành động quyền vào phân hệ.</summary>
        Task<AdminOperationResult> AddPermissionActionAsync(AddPermissionActionRequest request, Guid actorId);

        /// <summary>Sửa mô tả của một quyền.</summary>
        Task<AdminOperationResult> UpdatePermissionAsync(UpdatePermissionRequest request, Guid actorId);

        /// <summary>Xóa một quyền (gỡ khỏi mọi vai trò và ghi đè cá nhân).</summary>
        Task<AdminOperationResult> DeletePermissionAsync(Guid permissionId, Guid actorId);

        /// <summary>
        /// Lấy danh sách nhân sự / người dùng nội bộ (Staff)
        /// </summary>
        Task<List<UserOptionDto>> GetStaffUsersAsync();

        /// <summary>
        /// Khởi tạo / bổ sung đầy đủ các quyền chuẩn cho 8 Module x 6 Action nếu chưa có
        /// </summary>
        Task SeedMissingStandardPermissionsAsync();
    }
}
