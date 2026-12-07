using System;
using System.IO;
using System.Security.Claims;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc;
using OmniPharmacy.Application.DTOs;
using OmniPharmacy.Application.Interfaces;

namespace OmniPharmacy.Web.Controllers
{
    public class PrescriptionController : Controller
    {
        private readonly IPrescriptionService _prescriptionService;
        private readonly IWebHostEnvironment _environment;

        public PrescriptionController(
            IPrescriptionService prescriptionService,
            IWebHostEnvironment environment)
        {
            _prescriptionService = prescriptionService;
            _environment = environment;
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Upload([FromForm] PrescriptionUploadRequestDto dto)
        {
            if (User.Identity?.IsAuthenticated != true)
            {
                return Unauthorized(new
                {
                    success = false,
                    requireLogin = true,
                    message = "Vui lòng đăng nhập hoặc đăng ký tài khoản để gửi yêu cầu đặt bánh theo mẫu."
                });
            }

            if (string.IsNullOrWhiteSpace(dto.PatientName))
            {
                return Json(new { success = false, message = "Vui lòng nhập họ tên người nhận thuốc." });
            }

            if (string.IsNullOrWhiteSpace(dto.PatientPhone))
            {
                return Json(new { success = false, message = "Vui lòng nhập số điện thoại liên hệ." });
            }

            Guid? customerId = null;
            if (User.Identity?.IsAuthenticated == true &&
                Guid.TryParse(User.FindFirst(ClaimTypes.NameIdentifier)?.Value, out var parsed))
            {
                customerId = parsed;
            }

            try
            {
                var uploadFolder = Path.Combine(_environment.WebRootPath, "uploads", "prescriptions");
                var submission = await _prescriptionService.CreateSubmissionAsync(dto, customerId, uploadFolder);

                return Json(new
                {
                    success = true,
                    submissionCode = submission.SubmissionCode,
                    message = $"Gửi toa thuốc thành công! Mã tiếp nhận: {submission.SubmissionCode}. Dược sĩ chuyên môn sẽ kiểm tra toa và liên hệ bạn trong ít phút."
                });
            }
            catch (Exception ex)
            {
                return Json(new { success = false, message = $"Lỗi xử lý gửi toa thuốc: {ex.Message}" });
            }
        }

        [HttpGet]
        public async Task<IActionResult> MyPrescriptions()
        {
            if (User.Identity?.IsAuthenticated != true)
            {
                return RedirectToAction("Login", "Account");
            }

            if (!Guid.TryParse(User.FindFirst(ClaimTypes.NameIdentifier)?.Value, out var customerId))
            {
                return RedirectToAction("Login", "Account");
            }

            var list = await _prescriptionService.GetCustomerPrescriptionsAsync(customerId);
            return PartialView("_MyPrescriptionsListPartial", list);
        }

        [HttpGet]
        public async Task<IActionResult> Detail(Guid id)
        {
            var detail = await _prescriptionService.GetReviewDetailAsync(id);
            if (detail == null)
            {
                return NotFound();
            }

            return Json(new { success = true, data = detail });
        }
    }
}

