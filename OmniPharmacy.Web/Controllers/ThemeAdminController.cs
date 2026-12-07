using OmniPharmacy.Web.Authorization;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace OmniPharmacy.Web.Controllers
{
    [Authorize]
    [HasPermission("THEME:VIEW")]
    public class ThemeAdminController : Controller
    {
        public IActionResult Index()
        {
            ViewData["Title"] = "Tùy Biến Theme & Màu Sắc";
            return View();
        }
    }
}
