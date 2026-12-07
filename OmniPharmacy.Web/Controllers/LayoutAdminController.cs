using OmniPharmacy.Web.Authorization;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace OmniPharmacy.Web.Controllers
{
    [Authorize]
    [HasPermission("LAYOUT:VIEW")]
    public class LayoutAdminController : Controller
    {
        public IActionResult Index()
        {
            ViewData["Title"] = "Bố Cục Trang Chủ (Layout Builder)";
            return View();
        }
    }
}
