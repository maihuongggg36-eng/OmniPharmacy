using OmniPharmacy.Web.Authorization;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using OmniPharmacy.Application.DTOs;

namespace OmniPharmacy.Web.Controllers
{
    [Authorize]
    [HasPermission("SETTINGS:VIEW")]
    public class SettingsAdminController : Controller
    {
        private static GppSettingsDto _settings = new();

        public IActionResult Index()
        {
            ViewData["Title"] = "Cài Đặt Hệ Thống Tiệm Bánh Hương Cake";
            return View(_settings);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public IActionResult Save(GppSettingsDto model)
        {
            _settings = model;
            TempData["SuccessMessage"] = "Đã lưu thành công cấu hình thương hiệu Tiệm Bánh Hương Cake và Cổng VietQR!";
            return RedirectToAction(nameof(Index));
        }
    }
}
