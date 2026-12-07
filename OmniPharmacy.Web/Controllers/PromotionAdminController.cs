using OmniPharmacy.Web.Authorization;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Security.Claims;
using System.Text.Json;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using OmniPharmacy.Domain.Entities;
using OmniPharmacy.Infrastructure.Data;

namespace OmniPharmacy.Web.Controllers
{
    [Authorize]
    [HasPermission("PROMOTION:VIEW")]
    public class PromotionAdminController : Controller
    {
        private readonly ApplicationDbContext _context;
        private readonly ILogger<PromotionAdminController> _logger;

        public PromotionAdminController(
            ApplicationDbContext context,
            ILogger<PromotionAdminController> logger)
        {
            _context = context;
            _logger = logger;
        }

        private bool IsSellerAuthorized()
        {
            return User.IsInRole("ADMIN") ||
                   User.IsInRole("PHARMACIST") ||
                   User.IsInRole("STORE_MANAGER") ||
                   User.HasClaim("Permission", "MEDICINE:VIEW") ||
                   User.HasClaim("Permission", "ORDER:VIEW");
        }

        // =========================================================================
        // 1. TRANG QUẢN LÝ ƯU ĐÃI & NÚT GIẢM GIÁ 1-100%: GET /PromotionAdmin
        // =========================================================================
        [HttpGet]
        public async Task<IActionResult> Index()
        {
            if (!IsSellerAuthorized())
            {
                return Forbid();
            }

            // Tự động kiểm tra và chuyển đổi danh mục & sản phẩm cũ sang Bánh Hương Cake nếu còn sót
            var oldCats = await _context.Categories
                .Include(c => c.Medicines)
                .Where(c => c.Name.Contains("Thuốc") || c.Slug.Contains("thuoc") || c.Name.Contains("Tim Mạch") || c.Name.Contains("Kháng Sinh"))
                .ToListAsync();

            if (oldCats.Any())
            {
                foreach (var c in oldCats)
                {
                    if (c.Slug.Contains("khang-sinh") || c.Name.Contains("Kháng Sinh"))
                    {
                        c.Name = "Bánh Sinh Nhật & Bánh Kem Tiệc";
                        c.Slug = "banh-sinh-nhat-kem-tiec";
                        c.NodePath = "/banh-sinh-nhat-kem-tiec";
                    }
                    else if (c.Slug.Contains("tim-mach") || c.Name.Contains("Tim Mạch"))
                    {
                        c.Name = "Bánh Mì Châu Âu & Sourdough";
                        c.Slug = "banh-mi-chau-au";
                        c.NodePath = "/banh-mi-chau-au";
                    }
                    else
                    {
                        c.Name = "Bánh Mousse & Cheesecake";
                        c.Slug = "banh-mousse-cheesecake";
                        c.NodePath = "/banh-mousse-cheesecake";
                    }

                    foreach (var med in c.Medicines)
                    {
                        if (med.Name.Contains("Augmentin") || med.Code.Contains("AUG"))
                        {
                            med.Name = "Bánh New York Cheesecake Dâu Tây Đà Lạt";
                            med.ActiveIngredient = "Kem phô mai Philadelphia nướng nhiệt thấp, mứt dâu tây tươi Đà Lạt thủ công";
                        }
                        else if (med.Name.Contains("Amlodipin") || med.Code.Contains("AMLO"))
                        {
                            med.Name = "Bánh Sừng Bò Croissant Bơ Pháp Elle & Vire";
                            med.ActiveIngredient = "Bột mì hữu cơ Pháp hảo hạng, bơ tảng Elle & Vire 84% béo, ủ men tự nhiên chậm 48 giờ";
                        }
                    }
                }
                await _context.SaveChangesAsync();
            }

            var categories = await _context.Categories
                .AsNoTracking()
                .Include(c => c.Medicines)
                .OrderBy(c => c.Slug == "banh-sinh-nhat-kem-tiec" ? 0 : 1) // Đưa Bánh sinh nhật lên đầu
                .ThenBy(c => c.Name)
                .ToListAsync();

            var viewModels = categories.Select(c => new CategoryPromotionItemDto
            {
                Id = c.Id,
                Name = c.Name,
                Slug = c.Slug,
                DiscountPercent = c.DiscountPercent,
                IsActive = c.IsActive,
                MedicineCount = c.Medicines.Count(m => m.IsActive),
                SampleMedicineNames = c.Medicines
                    .Where(m => m.IsActive)
                    .Take(3)
                    .Select(m => m.Name)
                    .ToList()
            }).ToList();

            var today = DateTime.Now.Date;
            var customerBirthdays = await _context.Users
                .AsNoTracking()
                .Where(u => u.UserRoles.Any(ur => ur.Role.Code == "CUSTOMER"))
                .Select(u => new { u.DateOfBirth, u.BirthdayRewardClaimedYear })
                .ToListAsync();

            ViewBag.BirthdayTodayCount = customerBirthdays.Count(u =>
                OmniPharmacy.Infrastructure.Services.BirthdayLoyaltyService.IsBirthdayOnDate(u.DateOfBirth, today));
            ViewBag.BirthdayClaimedCount = customerBirthdays.Count(u => u.BirthdayRewardClaimedYear == today.Year);

            ViewBag.ActivePromotionsCount = viewModels.Count(v => v.DiscountPercent > 0);
            return View(viewModels);
        }

        // =========================================================================
        // 2. CẬP NHẬT MỨC GIẢM GIÁ (POST FORM HOẶC AJAX)
        // =========================================================================
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> UpdateDiscount(Guid categoryId, int discountPercent)
        {
            if (!IsSellerAuthorized())
            {
                return Forbid();
            }

            var category = await _context.Categories.FirstOrDefaultAsync(c => c.Id == categoryId);
            if (category == null)
            {
                if (Request.Headers["X-Requested-With"] == "XMLHttpRequest")
                    return Json(new { success = false, message = "Không tìm thấy danh mục yêu cầu." });

                TempData["ErrorMessage"] = "Không tìm thấy danh mục yêu cầu.";
                return RedirectToAction(nameof(Index));
            }

            discountPercent = Math.Clamp(discountPercent, 0, 100);
            var oldPercent = category.DiscountPercent;
            category.DiscountPercent = discountPercent;
            category.UpdatedAt = DateTimeOffset.UtcNow;

            var userIdStr = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
            Guid.TryParse(userIdStr, out var currentUserId);

            var auditLog = new AuditLog
            {
                TableName = "categories",
                RecordId = category.Id.ToString(),
                Action = "UPDATE_CATEGORY_DISCOUNT",
                ChangedBy = currentUserId == Guid.Empty ? null : currentUserId,
                ChangedAt = DateTimeOffset.UtcNow,
                NewValues = JsonSerializer.Serialize(new
                {
                    CategoryName = category.Name,
                    OldDiscountPercent = oldPercent,
                    NewDiscountPercent = discountPercent,
                    UpdatedBy = User.Identity?.Name
                }),
                IpAddress = HttpContext.Connection.RemoteIpAddress?.ToString()
            };

            await _context.AuditLogs.AddAsync(auditLog);
            await _context.SaveChangesAsync();

            _logger.LogInformation("Người bán {User} đã cập nhật giảm giá danh mục {Category} từ {Old}% lên {New}%",
                User.Identity?.Name, category.Name, oldPercent, discountPercent);

            var message = discountPercent > 0
                ? $"Đã kích hoạt nút giảm {discountPercent}% cho danh mục \"{category.Name}\"! Khi khách hàng mua sản phẩm trong nhóm này, hệ thống sẽ tự động trừ {discountPercent}% trên bill."
                : $"Đã tắt ưu đãi giảm giá cho danh mục \"{category.Name}\" (trở về giá gốc).";

            if (Request.Headers["X-Requested-With"] == "XMLHttpRequest")
            {
                return Json(new
                {
                    success = true,
                    categoryId = category.Id,
                    categoryName = category.Name,
                    discountPercent = category.DiscountPercent,
                    message = message
                });
            }

            TempData["SuccessMessage"] = message;
            return RedirectToAction(nameof(Index));
        }

        // =========================================================================
        // 3. API CẬP NHẬT NHANH AJAX TỪ NÚT BẤM (QUICK CLICK)
        // =========================================================================
        public class QuickDiscountRequest
        {
            public Guid CategoryId { get; set; }
            public int DiscountPercent { get; set; }
        }

        [HttpPost]
        public async Task<IActionResult> QuickUpdateDiscount([FromBody] QuickDiscountRequest req)
        {
            if (!IsSellerAuthorized())
            {
                return Unauthorized(new { success = false, message = "Bạn không có quyền thực hiện thao tác này." });
            }

            var category = await _context.Categories.FirstOrDefaultAsync(c => c.Id == req.CategoryId);
            if (category == null)
            {
                return NotFound(new { success = false, message = "Không tìm thấy danh mục." });
            }

            var percent = Math.Clamp(req.DiscountPercent, 0, 100);
            var oldPercent = category.DiscountPercent;
            category.DiscountPercent = percent;
            category.UpdatedAt = DateTimeOffset.UtcNow;

            await _context.SaveChangesAsync();

            var message = percent > 0
                ? $"Đã áp dụng giảm {percent}% cho \"{category.Name}\"! Bill khách hàng mua nhóm này sẽ tự động được trừ {percent}%."
                : $"Đã tắt giảm giá cho \"{category.Name}\".";

            return Json(new
            {
                success = true,
                categoryId = category.Id,
                categoryName = category.Name,
                discountPercent = category.DiscountPercent,
                message = message
            });
        }
    }

    public class CategoryPromotionItemDto
    {
        public Guid Id { get; set; }
        public string Name { get; set; } = string.Empty;
        public string Slug { get; set; } = string.Empty;
        public int DiscountPercent { get; set; }
        public bool IsActive { get; set; }
        public int MedicineCount { get; set; }
        public List<string> SampleMedicineNames { get; set; } = new();
    }
}

