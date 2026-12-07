using OmniPharmacy.Web.Authorization;
using System;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using OmniPharmacy.Application.DTOs;
using OmniPharmacy.Application.Interfaces;

namespace OmniPharmacy.Web.Controllers
{
    [Authorize]
    [HasPermission("INTERNAL_MAIL:VIEW")]
    public class InternalMailAdminController : Controller
    {
        private readonly IRetailOpsService _retailOpsService;

        public InternalMailAdminController(IRetailOpsService retailOpsService)
        {
            _retailOpsService = retailOpsService;
        }

        public async Task<IActionResult> Index(string? categoryFilter)
        {
            ViewData["Title"] = "Sổ Giao Ca & Hộp Thư Bếp";
            var messages = await _retailOpsService.GetInternalMessagesAsync(categoryFilter);
            ViewBag.CurrentCategory = categoryFilter;
            return View(messages);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> CreateMessage(InternalMailMessageDto message)
        {
            if (string.IsNullOrWhiteSpace(message.SenderName))
            {
                message.SenderName = User.FindFirst("FullName")?.Value ?? User.Identity?.Name ?? "Bếp trưởng ca trực";
            }
            await _retailOpsService.CreateInternalMessageAsync(message);
            TempData["SuccessMessage"] = "Đã gửi thông điệp giao ca / cảnh báo nội bộ thành công!";
            return RedirectToAction(nameof(Index));
        }
    }
}
