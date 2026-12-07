using OmniPharmacy.Web.Authorization;
using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using OmniPharmacy.Application.DTOs;

namespace OmniPharmacy.Web.Controllers
{
    [Authorize]
    [HasPermission("REVIEW:VIEW")]
    public class ReviewAdminController : Controller
    {
        private static readonly List<CustomerReviewDto> _reviews = new()
        {
            new()
            {
                Id = Guid.Parse("77777777-7777-7777-7777-777777777701"),
                CustomerName = "Nguyễn Thị Mến",
                PhoneNumber = "0912 345 678",
                MedicineName = "Bánh Red Velvet Kem Cheese Cao Cấp",
                Rating = 5,
                Comment = "Giao hàng bánh rất nhanh, đóng hộp thắt nơ cẩn thận tuyệt đẹp. Bánh mềm ẩm mượt, kem cheese thơm ngậy chua thanh cực ngon!",
                PharmacistReply = "Bếp Bánh Hương Cake cảm ơn chị Mến đã tin tưởng! Chị nhớ bảo quản bánh trong ngăn mát tủ lạnh 2-6°C nhé.",
                RepliedBy = "Bếp Trưởng Hoàng Mai Hương",
                IsApproved = true,
                CreatedAt = DateTimeOffset.UtcNow.AddDays(-1)
            },
            new()
            {
                Id = Guid.Parse("77777777-7777-7777-7777-777777777702"),
                CustomerName = "Trần Văn Hùng",
                PhoneNumber = "0988 123 456",
                MedicineName = "Bánh Sinh Nhật Bắp Hoàng Gia",
                Rating = 5,
                Comment = "Bánh bắp ngọt thanh, cốt chiffon tơi xốp kèm hạt bắp giòn ngọt sần sật. Cả gia đình ai ăn cũng tấm tắc khen ngon.",
                PharmacistReply = "Hương Cake rất vui vì gia đình anh Hùng đã có bữa tiệc sinh nhật ấm cúng và trọn vẹn!",
                RepliedBy = "Bếp Trưởng Hoàng Mai Hương",
                IsApproved = true,
                CreatedAt = DateTimeOffset.UtcNow.AddDays(-3)
            },
            new()
            {
                Id = Guid.Parse("77777777-7777-7777-7777-777777777703"),
                CustomerName = "Lê Hoàng Yến",
                PhoneNumber = "0903 888 999",
                MedicineName = "Hộp Bánh Macaron 12 Vị Cao Cấp Pháp",
                Rating = 5,
                Comment = "Hộp bánh sang trọng, vỏ macaron giòn rụm viền chân váy chuẩn Pháp, nhân kem hạt dẻ và quả mọng cực phẩm.",
                PharmacistReply = null,
                IsApproved = true,
                CreatedAt = DateTimeOffset.UtcNow.AddDays(-4)
            },
            new()
            {
                Id = Guid.Parse("77777777-7777-7777-7777-777777777704"),
                CustomerName = "Phạm Quốc Dũng",
                PhoneNumber = "0977 555 444",
                MedicineName = "Bánh Mì Sừng Bò Croissant Bơ Pháp Elle & Vire",
                Rating = 5,
                Comment = "Bánh nướng mới nóng hổi mỗi sáng, ngàn lớp nở phồng đều xốp mịn, nức mùi bơ ngoại nhập. Sẽ ủng hộ quán dài lâu!",
                PharmacistReply = "Cảm ơn anh Dũng! Bánh Croissant nướng mẻ đầu tiên mỗi ngày vào 7h sáng, mời anh ghé tiệm thưởng thức kèm cafe nhé.",
                RepliedBy = "Quản lý tiệm bánh",
                IsApproved = true,
                CreatedAt = DateTimeOffset.UtcNow.AddDays(-6)
            }
        };

        public IActionResult Index(int? ratingFilter)
        {
            ViewData["Title"] = "Đánh Giá Khách Hàng";
            var query = _reviews.AsQueryable();
            if (ratingFilter.HasValue && ratingFilter.Value > 0)
            {
                query = query.Where(r => r.Rating == ratingFilter.Value);
            }
            ViewBag.CurrentRating = ratingFilter ?? 0;
            return View(query.OrderByDescending(r => r.CreatedAt).ToList());
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public IActionResult ToggleApprove(Guid id)
        {
            var review = _reviews.FirstOrDefault(r => r.Id == id);
            if (review != null)
            {
                review.IsApproved = !review.IsApproved;
                TempData["SuccessMessage"] = $"Đã cập nhật trạng thái duyệt đánh giá: {(review.IsApproved ? "Hiển thị" : "Tạm ẩn")}!";
            }
            return RedirectToAction(nameof(Index));
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public IActionResult Reply(Guid id, string reply)
        {
            var review = _reviews.FirstOrDefault(r => r.Id == id);
            if (review != null)
            {
                review.PharmacistReply = reply;
                review.RepliedBy = User.FindFirst("FullName")?.Value ?? User.Identity?.Name ?? "Dược sĩ chuyên môn";
                TempData["SuccessMessage"] = "Đã gửi phản hồi chuyên môn của Dược sĩ thành công!";
            }
            return RedirectToAction(nameof(Index));
        }
    }
}
