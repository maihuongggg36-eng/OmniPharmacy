using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using OmniPharmacy.Application.DTOs;

namespace OmniPharmacy.Application.Interfaces
{
    /// <summary>
    /// Nghiệp vụ thêm / sửa / xóa / sắp xếp các đầu mục menu (dành cho Quản trị viên hệ thống).
    /// </summary>
    public interface IMenuAdminService
    {
        Task<List<MenuSummaryDto>> GetMenusAsync();
        Task<List<MenuAdminItemDto>> GetItemTreeAsync(Guid menuId);
        Task<MenuTargetOptionsDto> GetTargetOptionsAsync();
        Task<AdminOperationResult> SaveItemAsync(SaveMenuItemRequest request, Guid actorId);
        Task<AdminOperationResult> DeleteItemAsync(Guid itemId, Guid actorId);
        Task<AdminOperationResult> SetItemActiveAsync(Guid itemId, bool isActive, Guid actorId);
        Task<AdminOperationResult> MoveItemAsync(Guid itemId, string direction, Guid actorId);
    }
}

