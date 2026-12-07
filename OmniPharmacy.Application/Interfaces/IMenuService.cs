using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using OmniPharmacy.Application.DTOs;

namespace OmniPharmacy.Application.Interfaces
{
    public interface IMenuService
    {
        Task<List<MenuItemDto>> GetMenuTreeAsync(string menuCode = "MAIN_NAV");

        /// <summary>
        /// Lấy cây menu đã lọc theo quyền của người dùng hiện tại (userId = null: khách chưa đăng nhập).
        /// Mục có RequiredPermission mà người dùng không có sẽ bị ẩn; mục nhóm không còn con hiển thị cũng bị ẩn.
        /// </summary>
        Task<List<MenuItemDto>> GetVisibleMenuTreeAsync(string menuCode, Guid? userId);
        Task<MenuTreeDto?> GetMenuByCodeAsync(string menuCode);
        Task SeedDefaultMainNavAsync();
    }
}
