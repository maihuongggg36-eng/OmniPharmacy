using OmniPharmacy.Web.Authorization;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using OmniPharmacy.Application.Interfaces;

namespace OmniPharmacy.Web.Controllers
{
    [Authorize]
    [HasPermission("DDI:VIEW")]
    public class DrugAlertAdminController : Controller
    {
        private readonly IRetailOpsService _retailOpsService;

        public DrugAlertAdminController(IRetailOpsService retailOpsService)
        {
            _retailOpsService = retailOpsService;
        }

        public async Task<IActionResult> Index(string? severityFilter)
        {
            ViewData["Title"] = "AI Cảnh Báo [AI DDI Engine]";
            var dashboard = await _retailOpsService.GetDrugAlertDashboardAsync(severityFilter);
            ViewBag.CurrentSeverity = severityFilter;
            return View(dashboard);
        }
    }
}
