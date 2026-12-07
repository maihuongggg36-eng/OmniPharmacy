using OmniPharmacy.Web.Authorization;
using System;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using OmniPharmacy.Application.Interfaces;

namespace OmniPharmacy.Web.Controllers
{
    [Authorize]
    [HasPermission("NOTIFICATION:VIEW")]
    public class NotificationAdminController : Controller
    {
        private readonly IRetailOpsService _retailOpsService;

        public NotificationAdminController(IRetailOpsService retailOpsService)
        {
            _retailOpsService = retailOpsService;
        }

        public async Task<IActionResult> Index(string? typeFilter)
        {
            ViewData["Title"] = "Trung Tâm Thông Báo [Live]";
            var notifications = await _retailOpsService.GetLiveNotificationsAsync(typeFilter);
            ViewBag.CurrentType = typeFilter;
            return View(notifications);
        }

        [HttpPost]
        public async Task<IActionResult> MarkAsRead(Guid id)
        {
            await _retailOpsService.MarkNotificationAsReadAsync(id);
            return Json(new { success = true });
        }
    }
}
