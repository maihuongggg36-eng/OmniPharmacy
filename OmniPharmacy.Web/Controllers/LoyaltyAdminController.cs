using OmniPharmacy.Web.Authorization;
using System;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using OmniPharmacy.Application.Interfaces;

namespace OmniPharmacy.Web.Controllers
{
    [Authorize]
    [HasPermission("LOYALTY:VIEW")]
    public class LoyaltyAdminController : Controller
    {
        private readonly IRetailOpsService _retailOpsService;

        public LoyaltyAdminController(IRetailOpsService retailOpsService)
        {
            _retailOpsService = retailOpsService;
        }

        public async Task<IActionResult> Index(string? search, string? tierFilter)
        {
            ViewData["Title"] = "Thành Viên & Loyalty";
            var model = await _retailOpsService.GetLoyaltyDashboardAsync(search, tierFilter);
            ViewBag.CurrentSearch = search;
            ViewBag.CurrentTierFilter = tierFilter;
            return View(model);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> AdjustPoints(Guid memberId, int pointsDelta, string reason)
        {
            await _retailOpsService.AdjustMemberPointsAsync(memberId, pointsDelta, reason);
            TempData["SuccessMessage"] = $"Đã điều chỉnh thành công {pointsDelta:+0;-0;0} điểm thưởng!";
            return RedirectToAction(nameof(Index));
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> UpdateMemberBirthdayAndTier(
            Guid memberId,
            DateTime? dateOfBirth,
            string? tierOverride,
            bool resetBirthdayClaim = false)
        {
            var result = await _retailOpsService.UpdateMemberBirthdayAndTierAsync(memberId, dateOfBirth, tierOverride, resetBirthdayClaim);
            TempData[result.Success ? "SuccessMessage" : "ErrorMessage"] = result.Message;
            return RedirectToAction(nameof(Index));
        }
    }
}
