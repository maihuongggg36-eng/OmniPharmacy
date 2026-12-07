using System.Threading.Tasks;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using OmniPharmacy.Application.Interfaces;
using OmniPharmacy.Web.Authorization;

namespace OmniPharmacy.Web.Controllers
{
    /// <summary>
    /// Trang tổng quan của Quản trị viên hệ thống: tài khoản, vai trò, menu và nhật ký thay đổi.
    /// Quản trị viên chỉ quản trị hệ thống, không xử lý nghiệp vụ bán bánh lẻ tại quầy.
    /// </summary>
    [Authorize]
    [HasPermission("SYSTEM:VIEW")]
    public class AdminController : Controller
    {
        private readonly IUserAdminService _userAdminService;

        public AdminController(IUserAdminService userAdminService)
        {
            _userAdminService = userAdminService;
        }

        // GET: /Admin/Dashboard
        public async Task<IActionResult> Dashboard()
        {
            var model = await _userAdminService.GetSystemOverviewAsync();
            return View(model);
        }
    }
}
