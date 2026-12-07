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
    [HasPermission("MEDIA:VIEW")]
    public class MediaAdminController : Controller
    {
        private static readonly List<MediaAssetDto> _assets = new()
        {
            new() { FileName = "banh_kem_bap_hoanggia.webp", Folder = "Bánh tươi", FileUrl = "/images/products/banh_kem_bap.webp", FileSize = "48 KB", Dimensions = "800x600", FileType = "image/webp", UploadedAt = DateTimeOffset.UtcNow.AddDays(-2) },
            new() { FileName = "tiramisu_mascarpone_cacao.png", Folder = "Bánh tươi", FileUrl = "/images/products/tiramisu.png", FileSize = "112 KB", Dimensions = "800x600", FileType = "image/png", UploadedAt = DateTimeOffset.UtcNow.AddDays(-5) },
            new() { FileName = "red_velvet_creamcheese.webp", Folder = "Bánh tươi", FileUrl = "/images/products/red_velvet.webp", FileSize = "64 KB", Dimensions = "800x600", FileType = "image/webp", UploadedAt = DateTimeOffset.UtcNow.AddDays(-8) },
            new() { FileName = "mau_banh_sinh_nhat_elsa.svg", Folder = "Mẫu đặt riêng", FileUrl = "/images/prescriptions/mau_banh_elsa.svg", FileSize = "18 KB", Dimensions = "Vector SVG", FileType = "image/svg+xml", UploadedAt = DateTimeOffset.UtcNow.AddHours(-12) },
            new() { FileName = "mau_banh_cuoi_3tang.jpg", Folder = "Mẫu đặt riêng", FileUrl = "/images/prescriptions/mau_banh_cuoi.jpg", FileSize = "340 KB", Dimensions = "1200x1600", FileType = "image/jpeg", UploadedAt = DateTimeOffset.UtcNow.AddDays(-1) },
            new() { FileName = "hero_banner_huongcake.webp", Folder = "Banners", FileUrl = "/images/banners/hero_summer.webp", FileSize = "210 KB", Dimensions = "1920x600", FileType = "image/webp", UploadedAt = DateTimeOffset.UtcNow.AddDays(-14) },
            new() { FileName = "chung_chi_atvstp_huongcake.jpg", Folder = "Chứng chỉ ATVSTP", FileUrl = "/images/legal/gpp_cert.jpg", FileSize = "185 KB", Dimensions = "1024x768", FileType = "image/jpeg", UploadedAt = DateTimeOffset.UtcNow.AddMonths(-2) }
        };

        public IActionResult Index(string? folder)
        {
            ViewData["Title"] = "Thư Viện Media Ảnh Bánh";
            var query = _assets.AsQueryable();
            if (!string.IsNullOrWhiteSpace(folder) && folder != "ALL")
            {
                query = query.Where(a => a.Folder.Equals(folder, StringComparison.OrdinalIgnoreCase));
            }
            ViewBag.CurrentFolder = folder ?? "ALL";
            return View(query.OrderByDescending(a => a.UploadedAt).ToList());
        }
    }
}
