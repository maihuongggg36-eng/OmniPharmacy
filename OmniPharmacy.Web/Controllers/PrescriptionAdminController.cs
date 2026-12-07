using OmniPharmacy.Web.Authorization;
using System;
using System.Security.Claims;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using OmniPharmacy.Application.DTOs;
using OmniPharmacy.Application.Interfaces;

namespace OmniPharmacy.Web.Controllers
{
    [Authorize]
    [HasPermission("PRESCRIPTION:VIEW")]
    public class PrescriptionAdminController : Controller
    {
        private readonly IPrescriptionService _prescriptionService;

        public PrescriptionAdminController(IPrescriptionService prescriptionService)
        {
            _prescriptionService = prescriptionService;
        }

        [HttpGet]
        public async Task<IActionResult> Index(string? status, string? search)
        {
            var submissions = await _prescriptionService.GetSubmissionsAsync(status, search);

            // Thống kê KPI tổng quan
            var allSubmissions = await _prescriptionService.GetSubmissionsAsync();
            ViewBag.CountTotal = allSubmissions.Count;
            ViewBag.CountSubmitted = allSubmissions.FindAll(s => s.Status == "SUBMITTED").Count;
            ViewBag.CountUnderReview = allSubmissions.FindAll(s => s.Status == "UNDER_REVIEW").Count;
            ViewBag.CountOrderCreated = allSubmissions.FindAll(s => s.Status == "ORDER_CREATED").Count;
            ViewBag.CountRejected = allSubmissions.FindAll(s => s.Status == "REJECTED").Count;

            ViewBag.CurrentStatus = status ?? "ALL";
            ViewBag.CurrentSearch = search ?? string.Empty;

            return View(submissions);
        }

        [HttpGet]
        public async Task<IActionResult> Review(Guid id)
        {
            var detail = await _prescriptionService.GetReviewDetailAsync(id);
            if (detail == null)
            {
                TempData["AdminErrorMessage"] = "Không tìm thấy hồ sơ toa thuốc yêu cầu.";
                return RedirectToAction(nameof(Index));
            }

            // Tự động nhận ca nếu đơn chưa có Dược sĩ phụ trách
            if (detail.AssignedPharmacistId == null && Guid.TryParse(User.FindFirst(ClaimTypes.NameIdentifier)?.Value, out var pharmacistId))
            {
                await _prescriptionService.AssignPharmacistAsync(id, pharmacistId);
                detail.AssignedPharmacistId = pharmacistId;
                detail.AssignedPharmacistName = User.FindFirst("FullName")?.Value ?? User.Identity?.Name;
                if (detail.Status == "SUBMITTED") detail.Status = "UNDER_REVIEW";
            }

            return View(detail);
        }

        [HttpGet]
        public async Task<IActionResult> SearchMedicines(string term)
        {
            var medicines = await _prescriptionService.SearchMedicinesForPrescriptionAsync(term);
            return Json(medicines);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> AssignToMe(Guid id)
        {
            if (!Guid.TryParse(User.FindFirst(ClaimTypes.NameIdentifier)?.Value, out var pharmacistId))
            {
                return Unauthorized();
            }

            var success = await _prescriptionService.AssignPharmacistAsync(id, pharmacistId);
            return Json(new { success });
        }

        [HttpPost]
        public async Task<IActionResult> ConvertToOrder([FromBody] PrescriptionConvertToOrderRequestDto request)
        {
            if (request == null || request.SubmissionId == Guid.Empty)
            {
                return BadRequest(new { success = false, message = "Dữ liệu yêu cầu tạo đơn không hợp lệ." });
            }

            if (!Guid.TryParse(User.FindFirst(ClaimTypes.NameIdentifier)?.Value, out var pharmacistId))
            {
                return Unauthorized(new { success = false, message = "Phiên làm việc hết hạn." });
            }

            try
            {
                var order = await _prescriptionService.ConvertToOrderAsync(request, pharmacistId);
                return Json(new
                {
                    success = true,
                    orderId = order.Id,
                    orderCode = order.OrderCode,
                    finalAmount = order.FinalAmount,
                    message = $"Đã thẩm định và tạo đơn thuốc #{order.OrderCode} thành công! Khách hàng có thể thanh toán trực tuyến ngay."
                });
            }
            catch (Exception ex)
            {
                return BadRequest(new { success = false, message = ex.Message });
            }
        }

        [HttpPost]
        public async Task<IActionResult> Reject([FromBody] PrescriptionRejectRequestDto request)
        {
            if (request == null || request.SubmissionId == Guid.Empty || string.IsNullOrWhiteSpace(request.Reason))
            {
                return BadRequest(new { success = false, message = "Vui lòng nhập lý do từ chối toa thuốc." });
            }

            if (!Guid.TryParse(User.FindFirst(ClaimTypes.NameIdentifier)?.Value, out var pharmacistId))
            {
                return Unauthorized(new { success = false, message = "Phiên làm việc hết hạn." });
            }

            try
            {
                var success = await _prescriptionService.RejectSubmissionAsync(request, pharmacistId);
                return Json(new { success, message = "Đã cập nhật trạng thái từ chối toa thuốc." });
            }
            catch (Exception ex)
            {
                return BadRequest(new { success = false, message = ex.Message });
            }
        }
    }
}

