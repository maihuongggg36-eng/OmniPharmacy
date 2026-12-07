using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Claims;
using System.Text.Json;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using OmniPharmacy.Application.DTOs;
using OmniPharmacy.Application.Interfaces;
using OmniPharmacy.Domain.Entities;
using OmniPharmacy.Infrastructure.Data;
using OmniPharmacy.Web.Authorization;

namespace OmniPharmacy.Web.Controllers
{
    [Authorize]
    [HasPermission("BANNER:VIEW")]
    public class BannerAdminController : Controller
    {
        private static readonly string[] AllowedImageExtensions = { ".jpg", ".jpeg", ".jfif", ".png", ".webp", ".svg", ".gif", ".bmp" };

        private readonly ApplicationDbContext _context;
        private readonly IPermissionService _permissionService;
        private readonly IWebHostEnvironment _webHostEnvironment;
        private readonly ILogger<BannerAdminController> _logger;

        public BannerAdminController(
            ApplicationDbContext context,
            IPermissionService permissionService,
            IWebHostEnvironment webHostEnvironment,
            ILogger<BannerAdminController> logger)
        {
            _context = context;
            _permissionService = permissionService;
            _webHostEnvironment = webHostEnvironment;
            _logger = logger;
        }

        // GET: /BannerAdmin
        [HttpGet]
        [HasPermission("BANNER:VIEW")]
        public async Task<IActionResult> Index()
        {
            await EnsureDefaultBannersAsync();

            var entities = await _context.Banners
                .AsNoTracking()
                .OrderBy(b => b.Position)
                .ThenBy(b => b.DisplayOrder)
                .ToListAsync();

            var banners = entities.Select(MapToDto).ToList();

            var userId = GetCurrentUserId();
            ViewBag.CanEdit = await _permissionService.HasPermissionAsync(userId, "BANNER:EDIT");
            ViewBag.CanCreate = await _permissionService.HasPermissionAsync(userId, "BANNER:CREATE") || ViewBag.CanEdit;
            ViewBag.CanDelete = await _permissionService.HasPermissionAsync(userId, "BANNER:DELETE");
            ViewBag.CanManageRbac = await _permissionService.HasPermissionAsync(userId, "RBAC:VIEW");
            ViewBag.UploadedImages = GetUploadedBannerImageUrls();

            return View(banners);
        }

        // GET: /BannerAdmin/Get/{id}
        [HttpGet]
        [HasPermission("BANNER:VIEW")]
        public async Task<IActionResult> Get(Guid id)
        {
            var b = await _context.Banners.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id);
            if (b == null)
            {
                return NotFound(new { success = false, message = "Không tìm thấy banner." });
            }

            return Json(new { success = true, data = MapToDto(b) });
        }

        // GET: /BannerAdmin/Images
        [HttpGet]
        [HasPermission("BANNER:VIEW")]
        public IActionResult Images()
        {
            return Json(new { success = true, images = GetUploadedBannerImageUrls() });
        }

        // POST: /BannerAdmin/UploadImage
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> UploadImage(IFormFile imageFile)
        {
            var userId = GetCurrentUserId();
            if (!await _permissionService.HasPermissionAsync(userId, "BANNER:EDIT") &&
                !await _permissionService.HasPermissionAsync(userId, "BANNER:CREATE"))
            {
                return StatusCode(403, new { success = false, message = "Bạn không có quyền tải ảnh banner." });
            }

            if (imageFile == null || imageFile.Length == 0)
            {
                return BadRequest(new { success = false, message = "Vui lòng chọn một tập tin ảnh hợp lệ." });
            }

            var extension = Path.GetExtension(imageFile.FileName).ToLowerInvariant();
            if (!AllowedImageExtensions.Contains(extension))
            {
                return BadRequest(new { success = false, message = "Chỉ chấp nhận các định dạng ảnh: PNG, JPG, JPEG, JFIF, WEBP, SVG, GIF, BMP." });
            }

            if (imageFile.Length > 15 * 1024 * 1024)
            {
                return BadRequest(new { success = false, message = "Dung lượng ảnh tối đa cho phép là 15MB." });
            }

            var uploadsFolder = Path.Combine(_webHostEnvironment.WebRootPath, "images", "banners");
            if (!Directory.Exists(uploadsFolder))
            {
                Directory.CreateDirectory(uploadsFolder);
            }

            var uniqueFileName = $"banner_{Guid.NewGuid().ToString("N")[..8]}_{DateTimeOffset.UtcNow.ToUnixTimeSeconds()}{extension}";
            var filePath = Path.Combine(uploadsFolder, uniqueFileName);

            using (var stream = new FileStream(filePath, FileMode.Create))
            {
                await imageFile.CopyToAsync(stream);
            }

            var relativePath = $"/images/banners/{uniqueFileName}";
            return Json(new { success = true, imageUrl = relativePath, message = "Tải ảnh lên thành công!" });
        }

        // POST: /BannerAdmin/DeleteImage
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> DeleteImage([FromBody] string imageUrl)
        {
            var userId = GetCurrentUserId();
            if (!await _permissionService.HasPermissionAsync(userId, "BANNER:EDIT") &&
                !await _permissionService.HasPermissionAsync(userId, "BANNER:DELETE"))
            {
                return StatusCode(403, new { success = false, message = "Bạn không có quyền xóa ảnh banner." });
            }

            var cleanUrl = (imageUrl ?? string.Empty).Trim();
            if (!cleanUrl.StartsWith("/images/banners/", StringComparison.OrdinalIgnoreCase))
            {
                return BadRequest(new { success = false, message = "Chỉ có thể xóa file ảnh đã tải lên trong thư mục /images/banners/." });
            }

            var fileName = Path.GetFileName(cleanUrl);
            if (string.IsNullOrWhiteSpace(fileName) || fileName.Contains(".."))
            {
                return BadRequest(new { success = false, message = "Đường dẫn ảnh không hợp lệ." });
            }

            var uploadsFolder = Path.Combine(_webHostEnvironment.WebRootPath, "images", "banners");
            var fullPath = Path.Combine(uploadsFolder, fileName);

            if (System.IO.File.Exists(fullPath))
            {
                System.IO.File.Delete(fullPath);
            }

            var affectedBanners = await _context.Banners
                .Where(b => b.ImageUrl == cleanUrl)
                .ToListAsync();
            foreach (var b in affectedBanners)
            {
                b.ImageUrl = string.Empty;
                b.UpdatedAt = DateTimeOffset.UtcNow;
            }

            _context.AuditLogs.Add(new AuditLog
            {
                TableName = "banners",
                RecordId = fileName,
                Action = "BANNER_IMAGE_DELETE",
                ChangedBy = userId,
                ChangedAt = DateTimeOffset.UtcNow,
                OldValues = JsonSerializer.Serialize(new { ImageUrl = cleanUrl })
            });

            await _context.SaveChangesAsync();
            return Json(new { success = true, message = $"Đã xóa vĩnh viễn ảnh '{fileName}' khỏi thư viện!" });
        }

        // POST: /BannerAdmin/Save
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Save([FromBody] BannerDto dto)
        {
            if (dto == null) return BadRequest(new { success = false, message = "Dữ liệu không hợp lệ." });

            var actorId = GetCurrentUserId();
            var isNew = dto.Id == Guid.Empty;
            var canSave = isNew
                ? (await _permissionService.HasPermissionAsync(actorId, "BANNER:CREATE") || await _permissionService.HasPermissionAsync(actorId, "BANNER:EDIT"))
                : await _permissionService.HasPermissionAsync(actorId, "BANNER:EDIT");

            if (!canSave)
            {
                return StatusCode(403, new { success = false, message = "Bạn không có quyền thêm hoặc chỉnh sửa banner." });
            }

            var title = (dto.Title ?? string.Empty).Trim();
            if (string.IsNullOrWhiteSpace(title))
            {
                return BadRequest(new { success = false, message = "Tiêu đề banner không được để trống." });
            }

            var fontFamily = string.IsNullOrWhiteSpace(dto.FontFamily) ? "Playfair Display" : dto.FontFamily.Trim();
            var frameStyle = string.IsNullOrWhiteSpace(dto.FrameStyle) ? "modern-rounded" : dto.FrameStyle.Trim();
            var bgColor = string.IsNullOrWhiteSpace(dto.BgColor) ? "pastel-pink" : dto.BgColor.Trim();
            var finalImageUrl = dto.RemoveImage ? string.Empty : (dto.ImageUrl ?? string.Empty).Trim();

            var titleSize = Math.Clamp(dto.TitleFontSize <= 0 ? 36 : dto.TitleFontSize, 16, 72);
            var subSize = Math.Clamp(dto.SubtitleFontSize <= 0 ? 15 : dto.SubtitleFontSize, 10, 36);
            var descSize = Math.Clamp(dto.DescriptionFontSize <= 0 ? 14 : dto.DescriptionFontSize, 10, 28);
            var borderRadius = Math.Clamp(dto.BorderRadius < 0 ? 22 : dto.BorderRadius, 0, 60);
            var borderWidth = Math.Clamp(dto.BorderWidth < 0 ? 1 : dto.BorderWidth, 0, 12);
            var bannerHeight = Math.Clamp(dto.BannerHeight <= 0 ? 360 : dto.BannerHeight, 180, 700);
            var imgHeight = Math.Clamp(dto.ImageHeight <= 0 ? 220 : dto.ImageHeight, 80, 500);
            var imgWidth = Math.Clamp(dto.ImageWidth <= 0 ? 100 : dto.ImageWidth, 30, 100);
            var hasImgUrl = !string.IsNullOrEmpty(finalImageUrl);
            var imgZoom = hasImgUrl ? Math.Clamp(dto.ImageZoom <= 0 ? 100 : dto.ImageZoom, 40, 350) : 100;
            var imgOffsetX = hasImgUrl ? Math.Clamp(double.IsFinite(dto.ImageOffsetX) ? Math.Round(dto.ImageOffsetX, 2) : 0, -100, 100) : 0;
            var imgOffsetY = hasImgUrl ? Math.Clamp(double.IsFinite(dto.ImageOffsetY) ? Math.Round(dto.ImageOffsetY, 2) : 0, -100, 100) : 0;

            if (isNew)
            {
                var newBanner = new Banner
                {
                    Title = title,
                    Subtitle = string.IsNullOrWhiteSpace(dto.Subtitle) ? null : dto.Subtitle.Trim(),
                    Description = string.IsNullOrWhiteSpace(dto.Description) ? null : dto.Description.Trim(),
                    ButtonText = string.IsNullOrWhiteSpace(dto.ButtonText) ? null : dto.ButtonText.Trim(),
                    BadgeText = string.IsNullOrWhiteSpace(dto.BadgeText) ? null : dto.BadgeText.Trim(),
                    ImageUrl = finalImageUrl,
                    TargetUrl = NormalizeTargetUrl(dto.TargetUrl),
                    Position = string.IsNullOrWhiteSpace(dto.Position) ? "HOME_HERO" : dto.Position.Trim(),
                    DisplayOrder = dto.DisplayOrder <= 0 ? 1 : dto.DisplayOrder,
                    IsActive = dto.IsActive,
                    FontFamily = fontFamily,
                    TitleFontSize = titleSize,
                    SubtitleFontSize = subSize,
                    DescriptionFontSize = descSize,
                    TextAlign = string.IsNullOrWhiteSpace(dto.TextAlign) ? "left" : dto.TextAlign.Trim(),
                    FrameStyle = frameStyle,
                    BorderRadius = borderRadius,
                    BorderWidth = borderWidth,
                    BorderStyle = string.IsNullOrWhiteSpace(dto.BorderStyle) ? "solid" : dto.BorderStyle.Trim(),
                    BorderColor = string.IsNullOrWhiteSpace(dto.BorderColor) ? "#F4E3DF" : dto.BorderColor.Trim(),
                    BgColor = bgColor,
                    BannerHeight = bannerHeight,
                    BannerWidth = string.IsNullOrWhiteSpace(dto.BannerWidth) ? "100%" : dto.BannerWidth.Trim(),
                    ImageFit = string.IsNullOrWhiteSpace(dto.ImageFit) ? "cover" : dto.ImageFit.Trim(),
                    ImageHeight = imgHeight,
                    ImageWidth = imgWidth,
                    ImageShape = string.IsNullOrWhiteSpace(dto.ImageShape) ? "rounded" : dto.ImageShape.Trim(),
                    ImageZoom = imgZoom,
                    ImageOffsetX = imgOffsetX,
                    ImageOffsetY = imgOffsetY,
                    ImagePosition = string.IsNullOrWhiteSpace(dto.ImagePosition) ? "side" : dto.ImagePosition.Trim(),
                    LayoutType = string.IsNullOrWhiteSpace(dto.LayoutType) ? "split_modern" : dto.LayoutType.Trim(),
                    TextColor = string.IsNullOrWhiteSpace(dto.TextColor) ? "#3B2D2C" : dto.TextColor.Trim(),
                    SubtitleColor = string.IsNullOrWhiteSpace(dto.SubtitleColor) ? "#E87A90" : dto.SubtitleColor.Trim(),
                    DescriptionColor = string.IsNullOrWhiteSpace(dto.DescriptionColor) ? "#7A6967" : dto.DescriptionColor.Trim(),
                    ButtonBgColor = string.IsNullOrWhiteSpace(dto.ButtonBgColor) ? "#E87A90" : dto.ButtonBgColor.Trim(),
                    ButtonTextColor = string.IsNullOrWhiteSpace(dto.ButtonTextColor) ? "#FFFFFF" : dto.ButtonTextColor.Trim()
                };

                await _context.Banners.AddAsync(newBanner);

                _context.AuditLogs.Add(new AuditLog
                {
                    TableName = "banners",
                    RecordId = newBanner.Id.ToString(),
                    Action = "BANNER_CREATE",
                    ChangedBy = actorId,
                    ChangedAt = DateTimeOffset.UtcNow,
                    NewValues = JsonSerializer.Serialize(new { newBanner.Title, newBanner.Position, newBanner.FontFamily, newBanner.TitleFontSize, newBanner.BgColor, newBanner.FrameStyle })
                });

                await _context.SaveChangesAsync();
                return Json(new { success = true, message = "Đã thêm banner mới và xuất bản thành công!" });
            }
            else
            {
                var existing = await _context.Banners.FirstOrDefaultAsync(x => x.Id == dto.Id);
                if (existing == null)
                {
                    return NotFound(new { success = false, message = "Không tìm thấy banner cần cập nhật." });
                }

                var oldValues = JsonSerializer.Serialize(new { existing.Title, existing.Position, existing.FontFamily, existing.TitleFontSize, existing.BgColor, existing.FrameStyle, existing.ImageUrl });

                existing.Title = title;
                existing.Subtitle = string.IsNullOrWhiteSpace(dto.Subtitle) ? null : dto.Subtitle.Trim();
                existing.Description = string.IsNullOrWhiteSpace(dto.Description) ? null : dto.Description.Trim();
                existing.ButtonText = string.IsNullOrWhiteSpace(dto.ButtonText) ? null : dto.ButtonText.Trim();
                existing.BadgeText = string.IsNullOrWhiteSpace(dto.BadgeText) ? null : dto.BadgeText.Trim();
                existing.ImageUrl = finalImageUrl;
                existing.TargetUrl = NormalizeTargetUrl(dto.TargetUrl);
                existing.Position = string.IsNullOrWhiteSpace(dto.Position) ? existing.Position : dto.Position.Trim();
                existing.DisplayOrder = dto.DisplayOrder <= 0 ? 1 : dto.DisplayOrder;
                existing.IsActive = dto.IsActive;
                existing.FontFamily = fontFamily;
                existing.TitleFontSize = titleSize;
                existing.SubtitleFontSize = subSize;
                existing.DescriptionFontSize = descSize;
                existing.TextAlign = string.IsNullOrWhiteSpace(dto.TextAlign) ? "left" : dto.TextAlign.Trim();
                existing.FrameStyle = frameStyle;
                existing.BorderRadius = borderRadius;
                existing.BorderWidth = borderWidth;
                existing.BorderStyle = string.IsNullOrWhiteSpace(dto.BorderStyle) ? "solid" : dto.BorderStyle.Trim();
                existing.BorderColor = string.IsNullOrWhiteSpace(dto.BorderColor) ? "#F4E3DF" : dto.BorderColor.Trim();
                existing.BgColor = bgColor;
                existing.BannerHeight = bannerHeight;
                existing.BannerWidth = string.IsNullOrWhiteSpace(dto.BannerWidth) ? "100%" : dto.BannerWidth.Trim();
                existing.ImageFit = string.IsNullOrWhiteSpace(dto.ImageFit) ? "cover" : dto.ImageFit.Trim();
                existing.ImageHeight = imgHeight;
                existing.ImageWidth = imgWidth;
                existing.ImageShape = string.IsNullOrWhiteSpace(dto.ImageShape) ? "rounded" : dto.ImageShape.Trim();
                existing.ImageZoom = imgZoom;
                existing.ImageOffsetX = imgOffsetX;
                existing.ImageOffsetY = imgOffsetY;
                existing.ImagePosition = string.IsNullOrWhiteSpace(dto.ImagePosition) ? "side" : dto.ImagePosition.Trim();
                existing.LayoutType = string.IsNullOrWhiteSpace(dto.LayoutType) ? "split_modern" : dto.LayoutType.Trim();
                existing.TextColor = string.IsNullOrWhiteSpace(dto.TextColor) ? "#3B2D2C" : dto.TextColor.Trim();
                existing.SubtitleColor = string.IsNullOrWhiteSpace(dto.SubtitleColor) ? "#E87A90" : dto.SubtitleColor.Trim();
                existing.DescriptionColor = string.IsNullOrWhiteSpace(dto.DescriptionColor) ? "#7A6967" : dto.DescriptionColor.Trim();
                existing.ButtonBgColor = string.IsNullOrWhiteSpace(dto.ButtonBgColor) ? "#E87A90" : dto.ButtonBgColor.Trim();
                existing.ButtonTextColor = string.IsNullOrWhiteSpace(dto.ButtonTextColor) ? "#FFFFFF" : dto.ButtonTextColor.Trim();
                existing.UpdatedAt = DateTimeOffset.UtcNow;

                _context.AuditLogs.Add(new AuditLog
                {
                    TableName = "banners",
                    RecordId = existing.Id.ToString(),
                    Action = "BANNER_UPDATE",
                    ChangedBy = actorId,
                    ChangedAt = DateTimeOffset.UtcNow,
                    OldValues = oldValues,
                    NewValues = JsonSerializer.Serialize(new { existing.Title, existing.Position, existing.FontFamily, existing.TitleFontSize, existing.BgColor, existing.FrameStyle, existing.ImageUrl })
                });

                await _context.SaveChangesAsync();
                return Json(new { success = true, message = "Đã lưu toàn bộ thiết kế banner (hình ảnh, font, cỡ chữ, khung, màu nền)!" });
            }
        }

        // POST: /BannerAdmin/ToggleStatus
        [HttpPost]
        [ValidateAntiForgeryToken]
        [HasPermission("BANNER:EDIT")]
        public async Task<IActionResult> ToggleStatus([FromBody] Guid id)
        {
            var b = await _context.Banners.FirstOrDefaultAsync(x => x.Id == id);
            if (b == null) return NotFound(new { success = false, message = "Không tìm thấy banner." });

            b.IsActive = !b.IsActive;
            b.UpdatedAt = DateTimeOffset.UtcNow;
            await _context.SaveChangesAsync();

            return Json(new { success = true, isActive = b.IsActive, message = b.IsActive ? "Đã bật hiển thị banner trên trang chủ." : "Đã tạm ẩn banner khỏi trang chủ." });
        }

        // POST: /BannerAdmin/Delete
        [HttpPost]
        [ValidateAntiForgeryToken]
        [HasPermission("BANNER:DELETE")]
        public async Task<IActionResult> Delete([FromBody] Guid id)
        {
            var b = await _context.Banners.FirstOrDefaultAsync(x => x.Id == id);
            if (b == null) return NotFound(new { success = false, message = "Không tìm thấy banner." });

            _context.Banners.Remove(b);
            await _context.SaveChangesAsync();

            return Json(new { success = true, message = "Đã xóa banner thành công." });
        }

        private static BannerDto MapToDto(Banner b)
        {
            var bg = string.IsNullOrWhiteSpace(b.BgColor) ? "pastel-pink" : b.BgColor;
            bool isLightBg = bg is "pastel-pink" or "pastel-blush" or "cream-vanilla" or "gradient-mint" or "clean-white";
            var textColor = !string.IsNullOrWhiteSpace(b.TextColor) ? b.TextColor : (isLightBg ? "#3B2D2C" : "#FFFFFF");
            var subColor = !string.IsNullOrWhiteSpace(b.SubtitleColor) ? b.SubtitleColor : (isLightBg ? "#E87A90" : "#FDE68A");
            var descColor = !string.IsNullOrWhiteSpace(b.DescriptionColor) ? b.DescriptionColor : (isLightBg ? "#7A6967" : "#F1F5F9");

            return new BannerDto
            {
                Id = b.Id,
                Title = b.Title,
                Subtitle = b.Subtitle,
                Description = b.Description,
                ButtonText = b.ButtonText,
                BadgeText = b.BadgeText,
                ImageUrl = b.ImageUrl ?? string.Empty,
                TargetUrl = b.TargetUrl,
                Position = b.Position,
                DisplayOrder = b.DisplayOrder,
                IsActive = b.IsActive,
                FontFamily = string.IsNullOrWhiteSpace(b.FontFamily) ? "Playfair Display" : b.FontFamily,
                TitleFontSize = b.TitleFontSize > 0 ? b.TitleFontSize : (b.Position == "HOME_HERO" ? 40 : (b.Position == "HOME_BENTO" ? 24 : 28)),
                SubtitleFontSize = b.SubtitleFontSize > 0 ? b.SubtitleFontSize : 14,
                DescriptionFontSize = b.DescriptionFontSize > 0 ? b.DescriptionFontSize : 14,
                TextAlign = string.IsNullOrWhiteSpace(b.TextAlign) ? "left" : b.TextAlign,
                FrameStyle = string.IsNullOrWhiteSpace(b.FrameStyle) ? "modern-rounded" : b.FrameStyle,
                BorderRadius = b.BorderRadius >= 0 ? b.BorderRadius : 22,
                BorderWidth = b.BorderWidth >= 0 ? b.BorderWidth : 1,
                BorderStyle = string.IsNullOrWhiteSpace(b.BorderStyle) ? "solid" : b.BorderStyle,
                BorderColor = string.IsNullOrWhiteSpace(b.BorderColor) ? "#F4E3DF" : b.BorderColor,
                BgColor = bg,
                BannerHeight = b.BannerHeight > 0 ? b.BannerHeight : (b.Position == "HOME_HERO" ? 400 : (b.Position == "HOME_STORY" ? 360 : 260)),
                BannerWidth = string.IsNullOrWhiteSpace(b.BannerWidth) ? "100%" : b.BannerWidth,
                ImageFit = string.IsNullOrWhiteSpace(b.ImageFit) ? "cover" : b.ImageFit,
                ImageHeight = b.ImageHeight > 0 ? b.ImageHeight : 220,
                ImageWidth = b.ImageWidth > 0 ? b.ImageWidth : 100,
                ImageShape = string.IsNullOrWhiteSpace(b.ImageShape) ? "rounded" : b.ImageShape,
                ImageZoom = b.ImageZoom > 0 ? Math.Clamp(b.ImageZoom, 40, 350) : 100,
                ImageOffsetX = Math.Clamp(b.ImageOffsetX, -100, 100),
                ImageOffsetY = Math.Clamp(b.ImageOffsetY, -100, 100),
                ImagePosition = string.IsNullOrWhiteSpace(b.ImagePosition) ? "side" : b.ImagePosition,
                LayoutType = string.IsNullOrWhiteSpace(b.LayoutType) ? "split_modern" : b.LayoutType,
                TextColor = textColor,
                SubtitleColor = subColor,
                DescriptionColor = descColor,
                ButtonBgColor = string.IsNullOrWhiteSpace(b.ButtonBgColor) ? "#E87A90" : b.ButtonBgColor,
                ButtonTextColor = string.IsNullOrWhiteSpace(b.ButtonTextColor) ? "#FFFFFF" : b.ButtonTextColor
            };
        }

        private List<string> GetUploadedBannerImageUrls()
        {
            var uploadsFolder = Path.Combine(_webHostEnvironment.WebRootPath, "images", "banners");
            if (!Directory.Exists(uploadsFolder))
            {
                return new List<string>();
            }

            return new DirectoryInfo(uploadsFolder)
                .GetFiles()
                .Where(f => f.Length > 0 && AllowedImageExtensions.Contains(f.Extension.ToLowerInvariant()))
                .OrderByDescending(f => f.LastWriteTimeUtc)
                .Select(f => $"/images/banners/{f.Name}")
                .ToList();
        }

        private static string NormalizeTargetUrl(string? raw)
        {
            var url = (raw ?? string.Empty).Trim();
            if (string.IsNullOrWhiteSpace(url) || url == "#")
            {
                return "/Home/Search";
            }
            if (url.Equals("/About", StringComparison.OrdinalIgnoreCase))
            {
                return "/trang/gioi-thieu-huong-cake";
            }
            if (url.StartsWith("/Category/", StringComparison.OrdinalIgnoreCase))
            {
                return "/danh-muc/" + url["/Category/".Length..];
            }
            return url;
        }

        private async Task EnsureDefaultBannersAsync()
        {
            if (!await _context.Banners.AnyAsync())
            {
                await _context.Banners.AddAsync(new Banner
                {
                    Title = "Hương Vị Ngọt Ngào — Nướng Mới Mỗi Ngày ♡",
                    Subtitle = "TIỆM BÁNH HƯƠNG CAKE PATISSERIE",
                    Description = "100% bánh tươi ra lò mỗi ngày từ bơ sữa nhập khẩu Pháp & New Zealand, không chất bảo quản.",
                    ButtonText = "Khám Phá Menu Bánh",
                    BadgeText = "TIỆM BÁNH TƯƠI MỖI NGÀY",
                    ImageUrl = "https://images.unsplash.com/photo-1563729784474-d77dbb933a9e?auto=format&fit=crop&w=800&q=80",
                    TargetUrl = "#bestSellingSection",
                    Position = "HOME_HERO",
                    DisplayOrder = 1,
                    IsActive = true,
                    FontFamily = "Playfair Display",
                    TitleFontSize = 42,
                    SubtitleFontSize = 14,
                    DescriptionFontSize = 15,
                    FrameStyle = "modern-rounded",
                    BorderRadius = 26,
                    BorderWidth = 1,
                    BorderColor = "#F4E3DF",
                    BgColor = "pastel-blush",
                    BannerHeight = 420,
                    ImageHeight = 320,
                    ImageShape = "arch",
                    ImageFit = "cover",
                    TextColor = "#3B2D2C",
                    SubtitleColor = "#E87A90",
                    DescriptionColor = "#7A6967",
                    ButtonBgColor = "#E87A90",
                    ButtonTextColor = "#FFFFFF"
                });
                await _context.SaveChangesAsync();
            }

            const string allSectionsV4Key = "SEED_BANNER_ALL_SECTIONS_V4";
            if (!await _context.AuditLogs.AnyAsync(a => a.Action == allSectionsV4Key))
            {
                var existing = await _context.Banners.ToListAsync();
                foreach (var b in existing)
                {
                    b.TargetUrl = NormalizeTargetUrl(b.TargetUrl);
                    if (string.Equals(b.TargetUrl, "#rxUploadModal", StringComparison.OrdinalIgnoreCase))
                    {
                        b.TargetUrl = "/Home/CustomOrder";
                    }
                }

                if (!existing.Any(b => string.Equals(b.Position, "HOME_BENTO", StringComparison.OrdinalIgnoreCase)))
                {
                    await _context.Banners.AddRangeAsync(
                        new Banner
                        {
                            Title = "Start Your Day the Sweet Way ♡",
                            Subtitle = "MORNING PASTRY",
                            Description = "Bánh sừng bò croissant bơ Pháp giòn rụm, bánh mì brioche mềm mịn thơm lừng đánh thức năng lượng buổi sáng.",
                            ImageUrl = "https://images.unsplash.com/photo-1555507036-ab1f4038808a?auto=format&fit=crop&w=700&q=80",
                            TargetUrl = "/Home/Search?q=croissant",
                            ButtonText = "Explore Breakfast",
                            BadgeText = "MORNING PASTRY",
                            Position = "HOME_BENTO",
                            DisplayOrder = 1,
                            IsActive = true,
                            FontFamily = "Playfair Display",
                            TitleFontSize = 32,
                            SubtitleFontSize = 12,
                            DescriptionFontSize = 14,
                            FrameStyle = "modern-rounded",
                            BorderRadius = 24,
                            BorderWidth = 1,
                            BorderColor = "#F4DCE2",
                            BgColor = "pastel-pink",
                            BannerHeight = 420,
                            ImageHeight = 240,
                            ImageShape = "rounded",
                            ImageFit = "cover",
                            TextColor = "#3B2D2C",
                            SubtitleColor = "#C4536C",
                            DescriptionColor = "#7E6E6C",
                            ButtonBgColor = "#E87A90",
                            ButtonTextColor = "#FFFFFF"
                        },
                        new Banner
                        {
                            Title = "Bánh Kem Thiết Kế Theo Mẫu Riêng",
                            Subtitle = "BESPOKE DESIGN",
                            Description = "Sinh nhật, kỷ niệm hay tiệc cưới — gửi ảnh mẫu bạn thích, nghệ nhân Hương Cake sẽ hiện thực hóa trọn vẹn.",
                            ImageUrl = "https://images.unsplash.com/photo-1565958011703-44f9829ba187?auto=format&fit=crop&w=600&q=80",
                            TargetUrl = "/Home/CustomOrder",
                            ButtonText = "Gửi Mẫu Bánh",
                            BadgeText = "BESPOKE DESIGN",
                            Position = "HOME_BENTO",
                            DisplayOrder = 2,
                            IsActive = true,
                            FontFamily = "Playfair Display",
                            TitleFontSize = 26,
                            SubtitleFontSize = 12,
                            DescriptionFontSize = 14,
                            FrameStyle = "modern-rounded",
                            BorderRadius = 24,
                            BorderWidth = 1,
                            BorderColor = "#F4DCE2",
                            BgColor = "clean-white",
                            BannerHeight = 230,
                            ImageHeight = 195,
                            ImageShape = "rounded",
                            ImageFit = "cover",
                            TextColor = "#3B2D2C",
                            SubtitleColor = "#C4536C",
                            DescriptionColor = "#7E6E6C",
                            ButtonBgColor = "#E87A90",
                            ButtonTextColor = "#FFFFFF"
                        },
                        new Banner
                        {
                            Title = "Cupcakes Tươi Ngọt Ngào",
                            Subtitle = "HƯƠNG VỊ NHẸ NHÀNG",
                            Description = "Cupcake kem bơ tươi trang trí thủ công tinh tế cho tiệc trà chiều.",
                            ImageUrl = "https://images.unsplash.com/photo-1576618148400-f54bed99fcfd?auto=format&fit=crop&w=240&q=80",
                            TargetUrl = "/Home/Search?q=cupcake",
                            ButtonText = "Xem Cupcakes",
                            BadgeText = "Cupcakes",
                            Position = "HOME_BENTO",
                            DisplayOrder = 3,
                            IsActive = true,
                            FontFamily = "Plus Jakarta Sans",
                            TitleFontSize = 18,
                            SubtitleFontSize = 11,
                            DescriptionFontSize = 13,
                            FrameStyle = "modern-rounded",
                            BorderRadius = 20,
                            BorderWidth = 1,
                            BorderColor = "#F4DCE2",
                            BgColor = "cream-vanilla",
                            BannerHeight = 180,
                            ImageHeight = 120,
                            ImageShape = "circle",
                            ImageFit = "cover",
                            TextColor = "#3B2D2C",
                            SubtitleColor = "#C4536C",
                            DescriptionColor = "#7E6E6C",
                            ButtonBgColor = "#E87A90",
                            ButtonTextColor = "#FFFFFF"
                        },
                        new Banner
                        {
                            Title = "Macaron & Hộp Quà Tặng",
                            Subtitle = "QUÀ TẶNG TINH TẾ",
                            Description = "Set hộp quà Macaron Pháp đa hương vị ngọt thanh sang trọng.",
                            ImageUrl = "https://images.unsplash.com/photo-1569864358642-9d1684040f43?auto=format&fit=crop&w=240&q=80",
                            TargetUrl = "/Home/Search?q=macaron",
                            ButtonText = "Xem Quà Tặng",
                            BadgeText = "Gift Box",
                            Position = "HOME_BENTO",
                            DisplayOrder = 4,
                            IsActive = true,
                            FontFamily = "Plus Jakarta Sans",
                            TitleFontSize = 18,
                            SubtitleFontSize = 11,
                            DescriptionFontSize = 13,
                            FrameStyle = "modern-rounded",
                            BorderRadius = 20,
                            BorderWidth = 1,
                            BorderColor = "#F4DCE2",
                            BgColor = "pastel-blush",
                            BannerHeight = 180,
                            ImageHeight = 120,
                            ImageShape = "circle",
                            ImageFit = "cover",
                            TextColor = "#3B2D2C",
                            SubtitleColor = "#C4536C",
                            DescriptionColor = "#7E6E6C",
                            ButtonBgColor = "#E87A90",
                            ButtonTextColor = "#FFFFFF"
                        }
                    );
                }

                if (!existing.Any(b => string.Equals(b.Position, "HOME_STORY", StringComparison.OrdinalIgnoreCase)))
                {
                    await _context.Banners.AddAsync(new Banner
                    {
                        Title = "Nơi Hương Vị Ngọt Ngào Gắn Kết Yêu Thương",
                        Subtitle = "OUR STORY",
                        Description = "Mỗi chiếc bánh tại Hương Cake đều được nhào nặn từ 100% bơ lạt nhập khẩu Pháp, kem sữa tươi thanh trùng và trái cây hái trong ngày — giữ trọn độ mềm ẩm, ít ngọt tinh tế cho sức khỏe gia đình bạn.",
                        ImageUrl = "https://images.unsplash.com/photo-1578985545062-69928b1d9587?auto=format&fit=crop&w=700&q=80",
                        TargetUrl = "/trang/gioi-thieu-huong-cake",
                        ButtonText = "Tìm Hiểu Câu Chuyện",
                        BadgeText = "Nghệ nhân thủ công từ 2016",
                        Position = "HOME_STORY",
                        DisplayOrder = 1,
                        IsActive = true,
                        FontFamily = "Playfair Display",
                        TitleFontSize = 32,
                        SubtitleFontSize = 13,
                        DescriptionFontSize = 14,
                        FrameStyle = "modern-rounded",
                        BorderRadius = 24,
                        BorderWidth = 1,
                        BorderColor = "#F4DCE2",
                        BgColor = "cream-vanilla",
                        BannerHeight = 360,
                        ImageHeight = 320,
                        ImageShape = "rounded",
                        ImagePosition = "left",
                        ImageFit = "cover",
                        TextColor = "#3B2D2C",
                        SubtitleColor = "#E87A90",
                        DescriptionColor = "#7E6E6C",
                        ButtonBgColor = "#E87A90",
                        ButtonTextColor = "#FFFFFF"
                    });
                }

                if (!existing.Any(b => string.Equals(b.Position, "HOME_NEWSLETTER", StringComparison.OrdinalIgnoreCase)))
                {
                    await _context.Banners.AddAsync(new Banner
                    {
                        Title = "Nhận Ưu Đãi 10% Cho Đơn Đầu Tiên!",
                        Subtitle = "ƯU ĐÃI THÀNH VIÊN HƯƠNG CAKE",
                        Description = "Đăng ký nhận bản tin để nhận mã ưu đãi độc quyền, cập nhật mẫu bánh mới ra lò và những bất ngờ ngọt ngào.",
                        ImageUrl = "https://images.unsplash.com/photo-1587668178277-295251f900ce?auto=format&fit=crop&w=500&q=80",
                        TargetUrl = "/Home/Search",
                        ButtonText = "Đăng ký",
                        BadgeText = "SWEET10",
                        Position = "HOME_NEWSLETTER",
                        DisplayOrder = 1,
                        IsActive = true,
                        FontFamily = "Playfair Display",
                        TitleFontSize = 28,
                        SubtitleFontSize = 12,
                        DescriptionFontSize = 14,
                        FrameStyle = "modern-rounded",
                        BorderRadius = 26,
                        BorderWidth = 1,
                        BorderColor = "#F4D0DA",
                        BgColor = "pastel-pink",
                        BannerHeight = 250,
                        ImageHeight = 205,
                        ImageShape = "rounded",
                        ImageFit = "cover",
                        TextColor = "#3B2D2C",
                        SubtitleColor = "#C4536C",
                        DescriptionColor = "#7E6E6C",
                        ButtonBgColor = "#E87A90",
                        ButtonTextColor = "#FFFFFF"
                    });
                }

                _context.AuditLogs.Add(new AuditLog
                {
                    TableName = "banners",
                    RecordId = allSectionsV4Key,
                    Action = allSectionsV4Key,
                    ChangedAt = DateTimeOffset.UtcNow,
                    NewValues = "Khởi tạo đầy đủ banner Bento, Story, Newsletter & chuẩn hóa TargetUrl thực tế."
                });
                await _context.SaveChangesAsync();
            }

            const string followUsSeedKey = "SEED_BANNER_FOLLOW_US_V1";
            if (!await _context.AuditLogs.AnyAsync(a => a.Action == followUsSeedKey)
                && !await _context.Banners.AnyAsync(b => b.Position == "HOME_FOLLOW_US"))
            {
                await _context.Banners.AddRangeAsync(
                    new Banner
                    {
                        Title = "Follow Us",
                        Subtitle = "@huongcake.bakery",
                        Description = "Bánh dâu kem tươi ngọt thanh nướng mới mỗi sáng.",
                        ImageUrl = "https://images.unsplash.com/photo-1563729784474-d77dbb933a9e?auto=format&fit=crop&w=600&q=80",
                        TargetUrl = "/Home/Search?q=dâu",
                        ButtonText = "Xem Bánh Dâu",
                        BadgeText = "Bánh dâu kem tươi",
                        Position = "HOME_FOLLOW_US",
                        DisplayOrder = 1,
                        IsActive = true,
                        FontFamily = "Playfair Display",
                        TitleFontSize = 24,
                        SubtitleFontSize = 14,
                        DescriptionFontSize = 13,
                        FrameStyle = "modern-rounded",
                        BorderRadius = 26,
                        BorderWidth = 1,
                        BorderColor = "#F4DCE2",
                        BgColor = "clean-white",
                        BannerHeight = 280,
                        ImageHeight = 160,
                        ImageFit = "cover",
                        ImageShape = "rounded",
                        TextColor = "#3B2D2C",
                        SubtitleColor = "#D6687E",
                        DescriptionColor = "#7E6E6C",
                        ButtonBgColor = "#E87A90",
                        ButtonTextColor = "#FFFFFF"
                    },
                    new Banner
                    {
                        Title = "Follow Us — Ảnh 2 (Bánh kem hoa tươi)",
                        Subtitle = "@huongcake.bakery",
                        Description = "Bánh kem hoa tươi đặt làm theo mẫu riêng.",
                        ImageUrl = "https://images.unsplash.com/photo-1565958011703-44f9829ba187?auto=format&fit=crop&w=600&q=80",
                        TargetUrl = "/Home/CustomOrder",
                        ButtonText = "Đặt Theo Mẫu",
                        BadgeText = "Bánh kem hoa tươi",
                        Position = "HOME_FOLLOW_US",
                        DisplayOrder = 2,
                        IsActive = true,
                        FontFamily = "Playfair Display",
                        TitleFontSize = 24,
                        SubtitleFontSize = 14,
                        DescriptionFontSize = 13,
                        FrameStyle = "modern-rounded",
                        BorderRadius = 26,
                        BorderWidth = 1,
                        BorderColor = "#F4DCE2",
                        BgColor = "clean-white",
                        BannerHeight = 280,
                        ImageHeight = 160,
                        ImageFit = "cover",
                        ImageShape = "rounded",
                        TextColor = "#3B2D2C",
                        SubtitleColor = "#D6687E",
                        DescriptionColor = "#7E6E6C",
                        ButtonBgColor = "#E87A90",
                        ButtonTextColor = "#FFFFFF"
                    },
                    new Banner
                    {
                        Title = "Follow Us — Ảnh 3 (Croissant bơ Pháp)",
                        Subtitle = "@huongcake.bakery",
                        Description = "Bánh sừng bò Croissant ngàn lớp giòn tan thơm bơ Pháp.",
                        ImageUrl = "https://images.unsplash.com/photo-1555507036-ab1f4038808a?auto=format&fit=crop&w=600&q=80",
                        TargetUrl = "/Home/Search?q=croissant",
                        ButtonText = "Xem Croissant",
                        BadgeText = "Bánh croissant giòn",
                        Position = "HOME_FOLLOW_US",
                        DisplayOrder = 3,
                        IsActive = true,
                        FontFamily = "Playfair Display",
                        TitleFontSize = 24,
                        SubtitleFontSize = 14,
                        DescriptionFontSize = 13,
                        FrameStyle = "modern-rounded",
                        BorderRadius = 26,
                        BorderWidth = 1,
                        BorderColor = "#F4DCE2",
                        BgColor = "clean-white",
                        BannerHeight = 280,
                        ImageHeight = 160,
                        ImageFit = "cover",
                        ImageShape = "rounded",
                        TextColor = "#3B2D2C",
                        SubtitleColor = "#D6687E",
                        DescriptionColor = "#7E6E6C",
                        ButtonBgColor = "#E87A90",
                        ButtonTextColor = "#FFFFFF"
                    },
                    new Banner
                    {
                        Title = "Follow Us — Ảnh 4 (Bánh ngọt & Cà phê)",
                        Subtitle = "@huongcake.bakery",
                        Description = "Thưởng thức trà chiều cùng Tiramisu & bánh ngọt tươi.",
                        ImageUrl = "https://images.unsplash.com/photo-1517256064527-09c73fc73e38?auto=format&fit=crop&w=600&q=80",
                        TargetUrl = "/Home/Search?q=tiramisu",
                        ButtonText = "Xem Tiramisu",
                        BadgeText = "Bánh ngọt & cà phê",
                        Position = "HOME_FOLLOW_US",
                        DisplayOrder = 4,
                        IsActive = true,
                        FontFamily = "Playfair Display",
                        TitleFontSize = 24,
                        SubtitleFontSize = 14,
                        DescriptionFontSize = 13,
                        FrameStyle = "modern-rounded",
                        BorderRadius = 26,
                        BorderWidth = 1,
                        BorderColor = "#F4DCE2",
                        BgColor = "clean-white",
                        BannerHeight = 280,
                        ImageHeight = 160,
                        ImageFit = "cover",
                        ImageShape = "rounded",
                        TextColor = "#3B2D2C",
                        SubtitleColor = "#D6687E",
                        DescriptionColor = "#7E6E6C",
                        ButtonBgColor = "#E87A90",
                        ButtonTextColor = "#FFFFFF"
                    }
                );

                _context.AuditLogs.Add(new AuditLog
                {
                    TableName = "banners",
                    RecordId = followUsSeedKey,
                    Action = followUsSeedKey,
                    ChangedAt = DateTimeOffset.UtcNow,
                    NewValues = "Khởi tạo mục Follow Us (4 ảnh) cho phép Admin chỉnh sửa trong BannerAdmin."
                });
                await _context.SaveChangesAsync();
            }
        }

        private Guid GetCurrentUserId()
        {
            return Guid.TryParse(User.FindFirst(ClaimTypes.NameIdentifier)?.Value, out var id) ? id : Guid.Empty;
        }
    }
}
