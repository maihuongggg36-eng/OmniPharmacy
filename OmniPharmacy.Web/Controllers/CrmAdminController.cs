using OmniPharmacy.Web.Authorization;
using System;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using OmniPharmacy.Application.Interfaces;

namespace OmniPharmacy.Web.Controllers
{
    [Authorize]
    [HasPermission("CRM:VIEW")]
    public class CrmAdminController : Controller
    {
        private readonly IRetailOpsService _retailOpsService;

        public CrmAdminController(IRetailOpsService retailOpsService)
        {
            _retailOpsService = retailOpsService;
        }

        public async Task<IActionResult> Index(string? search, string? allergyFilter)
        {
            ViewData["Title"] = "Khách Hàng (CRM Tiệm Bánh)";
            var model = await _retailOpsService.GetCrmDashboardAsync(search, allergyFilter);
            ViewBag.CurrentSearch = search;
            ViewBag.CurrentAllergyFilter = allergyFilter;
            return View(model);
        }

        [HttpGet]
        public async Task<IActionResult> PatientDetail(Guid id)
        {
            var patient = await _retailOpsService.GetPatientDetailAsync(id);
            if (patient == null) return NotFound();
            return Json(patient);
        }
    }
}
