using System;
using System.Security.Claims;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging;
using OmniPharmacy.Application.DTOs;
using OmniPharmacy.Application.Interfaces;
using OmniPharmacy.Web.Authorization;

namespace OmniPharmacy.Web.Controllers
{
    [Authorize]
    [HasPermission("batch:view")]
    public class BatchAdminController : Controller
    {
        private readonly IFefoAllocationService _fefoService;
        private readonly ILogger<BatchAdminController> _logger;

        public BatchAdminController(
            IFefoAllocationService fefoService,
            ILogger<BatchAdminController> logger)
        {
            _fefoService = fefoService;
            _logger = logger;
        }

        private Guid GetCurrentUserId()
        {
            var userIdStr = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
            return Guid.TryParse(userIdStr, out var id) ? id : Guid.Empty;
        }

        // =========================================================================
        // 1. MÀN HÌNH GIÁM SÁT MA TRẬN FEFO & HẠN DÙNG (GPP DASHBOARD)
        // =========================================================================
        [HttpGet]
        public async Task<IActionResult> Index(string? searchTerm, string? status, string? severity)
        {
            ViewBag.SearchTerm = searchTerm;
            ViewBag.CurrentStatus = status;
            ViewBag.CurrentSeverity = severity;

            var matrixSummary = await _fefoService.GetFefoMatrixAsync(searchTerm, status, severity);
            return View(matrixSummary);
        }

        // =========================================================================
        // 2. API LẤY DỮ LIỆU MA TRẬN CHO JAVASCRIPT / AJAX
        // =========================================================================
        [HttpGet]
        public async Task<IActionResult> GetMatrixData(string? searchTerm, string? status, string? severity)
        {
            var data = await _fefoService.GetFefoMatrixAsync(searchTerm, status, severity);
            return Json(data);
        }

        // =========================================================================
        // 3. KHÓA LÔ CÁCH LY KHẨN CẤP (QUARANTINE): POST /BatchAdmin/Quarantine
        // =========================================================================
        [HttpPost]
        [HasPermission("batch:edit")]
        public async Task<IActionResult> Quarantine(Guid id, string? reason)
        {
            var success = await _fefoService.QuarantineBatchAsync(id, reason, GetCurrentUserId());
            if (Request.Headers["X-Requested-With"] == "XMLHttpRequest")
            {
                return Json(new { success, message = success ? "Đã chuyển lô vào diện Cách Ly (Quarantine) thành công!" : "Không tìm thấy lô dược phẩm." });
            }

            if (success)
            {
                TempData["SuccessMessage"] = "Đã chuyển lô vào diện Cách Ly (Quarantine) thành công!";
            }
            else
            {
                TempData["ErrorMessage"] = "Không tìm thấy lô dược phẩm cần cách ly.";
            }

            return RedirectToAction(nameof(Index));
        }

        // =========================================================================
        // 4. KÍCH HOẠT LẠI LÔ (ACTIVATE): POST /BatchAdmin/Activate
        // =========================================================================
        [HttpPost]
        [HasPermission("batch:edit")]
        public async Task<IActionResult> Activate(Guid id)
        {
            var success = await _fefoService.ActivateBatchAsync(id, GetCurrentUserId());
            if (Request.Headers["X-Requested-With"] == "XMLHttpRequest")
            {
                return Json(new { success, message = success ? "Đã khôi phục trạng thái hoạt động (ACTIVE) cho lô!" : "Không tìm thấy lô dược phẩm." });
            }

            if (success)
            {
                TempData["SuccessMessage"] = "Đã khôi phục trạng thái hoạt động (ACTIVE) cho lô!";
            }
            else
            {
                TempData["ErrorMessage"] = "Không tìm thấy lô dược phẩm.";
            }

            return RedirectToAction(nameof(Index));
        }

        // =========================================================================
        // 5. XUẤT HỦY LÔ HẾT HẠN (DISPOSE GPP): POST /BatchAdmin/Dispose
        // =========================================================================
        [HttpPost]
        [HasPermission("batch:delete")]
        public async Task<IActionResult> Dispose(Guid id, string reason)
        {
            if (string.IsNullOrWhiteSpace(reason))
            {
                reason = "Xuất hủy dược phẩm hết hạn / biến chất theo chuẩn GPP Bộ Y Tế";
            }

            var success = await _fefoService.DisposeExpiredBatchAsync(id, reason, GetCurrentUserId());
            if (Request.Headers["X-Requested-With"] == "XMLHttpRequest")
            {
                return Json(new { success, message = success ? "Đã lập biên bản xuất hủy GPP và trừ toàn bộ tồn kho thành công!" : "Không tìm thấy lô dược phẩm." });
            }

            if (success)
            {
                TempData["SuccessMessage"] = "Đã lập biên bản xuất hủy GPP và trừ toàn bộ tồn kho thành công!";
            }
            else
            {
                TempData["ErrorMessage"] = "Không tìm thấy lô dược phẩm.";
            }

            return RedirectToAction(nameof(Index));
        }

        // =========================================================================
        // 6. GIẢM GIÁ LÔ CẬN HẠN: POST /BatchAdmin/Discount
        // =========================================================================
        [HttpPost]
        [HasPermission("batch:edit")]
        public async Task<IActionResult> Discount(Guid id, decimal discountPercent)
        {
            if (discountPercent <= 0 || discountPercent > 90)
            {
                return BadRequest("Tỷ lệ giảm giá không hợp lệ (1% - 90%).");
            }

            var success = await _fefoService.ApplyNearExpiryDiscountAsync(id, discountPercent, GetCurrentUserId());
            if (Request.Headers["X-Requested-With"] == "XMLHttpRequest")
            {
                return Json(new { success, message = success ? $"Đã áp dụng giảm giá {discountPercent}% cho lô thành công!" : "Không tìm thấy lô." });
            }

            TempData["SuccessMessage"] = $"Đã áp dụng giảm giá {discountPercent}% cho lô thành công!";
            return RedirectToAction(nameof(Index));
        }

        // =========================================================================
        // 7. API PHÂN BỔ FEFO PROGRAMMATIC CHO POS & ONLINE CHECKOUT
        // =========================================================================
        public class AllocateRequest
        {
            public Guid MedicineId { get; set; }
            public int RequestedQuantity { get; set; }
        }

        [HttpPost]
        [HasPermission("batch:edit")]
        public async Task<IActionResult> AllocateApi([FromBody] AllocateRequest req)
        {
            try
            {
                var allocations = await _fefoService.AllocateStockAsync(req.MedicineId, req.RequestedQuantity);
                return Json(new { success = true, allocations });
            }
            catch (Exception ex)
            {
                return BadRequest(new { success = false, message = ex.Message });
            }
        }

        [HttpPost]
        [HasPermission("batch:edit")]
        public async Task<IActionResult> ReleaseApi([FromBody] System.Collections.Generic.List<AllocatedBatchResultDto> allocations)
        {
            try
            {
                await _fefoService.ReleaseReservationAsync(allocations);
                return Json(new { success = true, message = "Đã hoàn trả reserved stock thành công." });
            }
            catch (Exception ex)
            {
                return BadRequest(new { success = false, message = ex.Message });
            }
        }
    }
}
