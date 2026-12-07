using OmniPharmacy.Web.Authorization;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace OmniPharmacy.Web.Controllers
{
    [Authorize]
    [HasPermission("AI_ADVISOR:VIEW")]
    public class AiAdvisorAdminController : Controller
    {
        public IActionResult Index()
        {
            ViewData["Title"] = "Thuộc Tính & AI Advisor";
            return View();
        }
    }
}
