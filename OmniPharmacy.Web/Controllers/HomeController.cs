using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Security.Claims;
using System.Text.Json;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using OmniPharmacy.Application.DTOs;
using OmniPharmacy.Application.Interfaces;
using OmniPharmacy.Domain.Entities;
using OmniPharmacy.Infrastructure.Data;
using OmniPharmacy.Web.Models;

namespace OmniPharmacy.Web.Controllers
{
    public class HomeController : Controller
    {
        private readonly ApplicationDbContext _context;
        private readonly IMenuService _menuService;
        private readonly IDrugInteractionService _interactionService;
        private readonly ISmartSearchService _smartSearchService;
        private readonly IBirthdayLoyaltyService _birthdayLoyaltyService;
        private readonly ILogger<HomeController> _logger;

        private const string CART_SESSION_KEY = "OmniPharmacy_Client_Cart";
        private const string BIRTHDAY_SESSION_KEY = "OmniPharmacy_Birthday_Choice";

        public HomeController(
            ApplicationDbContext context, 
            IMenuService menuService,
            IDrugInteractionService interactionService,
            ISmartSearchService smartSearchService,
            IBirthdayLoyaltyService birthdayLoyaltyService,
            ILogger<HomeController> logger)
        {
            _context = context;
            _menuService = menuService;
            _interactionService = interactionService;
            _smartSearchService = smartSearchService;
            _birthdayLoyaltyService = birthdayLoyaltyService;
            _logger = logger;
        }

        // =========================================================================
        // 1. TRANG CHỦ CLIENT: GET / hoặc /Home/Index
        // =========================================================================
        [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
        public async Task<IActionResult> Index()
        {
            // Tự động kiểm tra và khởi tạo dữ liệu menu/trang/bài viết mẫu nếu rỗng
            await _menuService.SeedDefaultMainNavAsync();

            // 1. Nạp Banners cho Hero Slider (HERO_HOME hoặc HOME_HERO)
            var heroBanners = await _context.Banners
                .AsNoTracking()
                .Where(b => b.IsActive)
                .OrderBy(b => b.DisplayOrder)
                .ToListAsync();

            // 2. Lưới danh mục phổ biến (Icons Grid)
            var categoryEntities = await _context.Categories
                .AsNoTracking()
                .Where(c => c.IsActive)
                .OrderBy(c => c.Name)
                .Take(8)
                .ToListAsync();

            var categoryCards = new List<ClientCategoryCardDto>();
            string[] iconPresets = { "bi-cake2", "bi-cup-hot", "bi-basket2", "bi-star", "bi-heart", "bi-flower1", "bi-award", "bi-balloon-heart" };
            string[] colorPresets = { "emerald", "blue", "rose", "amber", "teal", "indigo", "cyan", "purple" };
            int cIdx = 0;

            foreach (var cat in categoryEntities)
            {
                var medCount = await _context.Medicines.CountAsync(m => m.CategoryId == cat.Id && m.IsActive);
                categoryCards.Add(new ClientCategoryCardDto
                {
                    Id = cat.Id,
                    Name = cat.Name,
                    Slug = cat.Slug,
                    Icon = iconPresets[cIdx % iconPresets.Length],
                    ColorClass = colorPresets[cIdx % colorPresets.Length],
                    MedicineCount = medCount,
                    DiscountPercent = cat.DiscountPercent
                });
                cIdx++;
            }

            // 3. Lưới sản phẩm bánh tươi có sẵn (ưu tiên bánh mới thêm / mới cập nhật lên đầu)
            var otcMedicines = await _context.Medicines
                .AsNoTracking()
                .Where(m => m.IsActive && !m.IsPrescription)
                .Include(m => m.Category)
                .Include(m => m.Units)
                .Include(m => m.Batches)
                .OrderByDescending(m => m.UpdatedAt ?? m.CreatedAt)
                .Take(24)
                .ToListAsync();

            var otcCards = otcMedicines.Select(m => MapToClientCard(m)).ToList();

            // 4. Khu vực Bánh đặt làm theo mẫu
            var rxMedicines = await _context.Medicines
                .AsNoTracking()
                .Where(m => m.IsActive && m.IsPrescription)
                .Include(m => m.Category)
                .Include(m => m.Units)
                .Include(m => m.Batches)
                .OrderByDescending(m => m.UpdatedAt ?? m.CreatedAt)
                .Take(24)
                .ToListAsync();

            var rxCards = rxMedicines.Select(m => MapToClientCard(m)).ToList();

            // 5. Bài viết & cẩm nang làm bánh
            var articles = await _context.Articles
                .AsNoTracking()
                .Where(a => a.IsPublished)
                .OrderByDescending(a => a.PublishedAt)
                .Take(3)
                .ToListAsync();

            var totalMedCount = await _context.Medicines.CountAsync(m => m.IsActive);

            var viewModel = new ClientHomeViewModel
            {
                HeroBanners = heroBanners,
                Categories = categoryCards,
                OtcMedicines = otcCards,
                RxMedicines = rxCards,
                Articles = articles,
                TotalMedicines = totalMedCount
            };

            return View(viewModel);
        }

        private static string ResolveCakeImageUrl(string? imageUrl)
        {
            if (string.IsNullOrWhiteSpace(imageUrl) ||
                imageUrl.Contains("medicine-default.", StringComparison.OrdinalIgnoreCase))
            {
                return "https://images.unsplash.com/photo-1578985545062-69928b1d9587?auto=format&fit=crop&w=600&q=80";
            }
            return imageUrl;
        }

        private static decimal GetAvailableBaseStock(Medicine med)
        {
            var nowUtc = DateTime.UtcNow;
            return med.Batches?
                .Where(b => b.Status == "ACTIVE" && b.ExpDate > nowUtc && b.RemainingQuantity > 0)
                .Sum(b => b.RemainingQuantity) ?? 0m;
        }

        private static int GetMaxOrderableUnits(Medicine med, MedicineUnit? unit)
        {
            var availBase = GetAvailableBaseStock(med);
            var conv = (unit != null && unit.ConversionRate > 0) ? unit.ConversionRate : 1m;
            return (int)Math.Floor(availBase / conv);
        }

        private static ClientMedicineCardDto MapToClientCard(Medicine m)
        {
            var primaryUnit = m.Units.FirstOrDefault(u => u.IsBaseUnit) ?? m.Units.FirstOrDefault();
            var totalAvail = GetMaxOrderableUnits(m, primaryUnit);

            var activeIng = m.ActiveIngredient ?? "";
            var lowerIng = activeIng.ToLower();
            if (lowerIng.Contains("mg") || lowerIng.Contains("viên") || lowerIng.Contains("paracetamol") || 
                lowerIng.Contains("acid") || lowerIng.Contains("kháng") || lowerIng.Contains("dược") ||
                lowerIng.Contains("thuốc") || lowerIng.Contains("sulfa") || lowerIng.Contains("amoxicillin"))
            {
                activeIng = "100% bơ lạt Pháp Elle & Vire, kem tươi Anchor New Zealand, bột mì hữu cơ thượng hạng, trứng gà tươi";
            }

            var unitName = primaryUnit?.UnitName ?? "Cái";
            if (string.Equals(unitName, "Viên", StringComparison.OrdinalIgnoreCase)) unitName = "Cái";

            return new ClientMedicineCardDto
            {
                Id = m.Id,
                Code = m.Code,
                Name = m.Name,
                CategoryName = m.Category?.Name ?? "Bánh ngọt & Pastry",
                CategorySlug = m.Category?.Slug ?? "",
                ActiveIngredient = activeIng,
                RegistrationNo = m.RegistrationNo,
                DosageForm = m.DosageForm,
                PackagingSpec = m.PackagingSpec,
                Manufacturer = m.Manufacturer ?? "Bếp Bánh Tươi Hương Cake Patisserie",
                OriginCountry = m.OriginCountry ?? "Việt Nam",
                IsPrescription = m.IsPrescription,
                PrimaryUnitId = primaryUnit?.Id ?? Guid.Empty,
                PrimaryUnitName = unitName,
                SalePrice = primaryUnit?.SalePrice ?? 0,
                DiscountPercent = m.Category?.DiscountPercent ?? 0,
                TotalAvailableQuantity = totalAvail,
                ImageUrl = ResolveCakeImageUrl(m.ImageUrl),
                LastUpdatedAt = m.UpdatedAt ?? m.CreatedAt
            };
        }

        // =========================================================================
        // 2. SMART SEARCH API ĐA TIÊU CHÍ (DEBOUNCE AUTOCOMPLETE)
        // =========================================================================
        [HttpGet]
        public async Task<IActionResult> SearchApi(string? q)
        {
            if (string.IsNullOrWhiteSpace(q))
            {
                return Json(new List<SmartSearchResultDto>());
            }

            var queryStr = q.Trim().ToLower();

            var medicines = await _context.Medicines
                .AsNoTracking()
                .Where(m => m.IsActive && (
                    m.Name.ToLower().Contains(queryStr) ||
                    m.ActiveIngredient.ToLower().Contains(queryStr) ||
                    m.RegistrationNo.ToLower().Contains(queryStr) ||
                    m.Category.Name.ToLower().Contains(queryStr)
                ))
                .Include(m => m.Category)
                .Include(m => m.Units)
                .Include(m => m.Batches)
                .Take(6)
                .ToListAsync();

            var results = medicines.Select(m =>
            {
                var primaryUnit = m.Units.FirstOrDefault(u => u.IsBaseUnit) ?? m.Units.FirstOrDefault();
                var inStock = GetMaxOrderableUnits(m, primaryUnit) > 0;

                return new SmartSearchResultDto
                {
                    Id = m.Id,
                    Name = m.Name,
                    ActiveIngredient = m.ActiveIngredient,
                    RegistrationNo = m.RegistrationNo,
                    CategoryName = m.Category?.Name ?? "Bánh ngọt & Pastry",
                    SalePrice = primaryUnit?.SalePrice ?? 0,
                    UnitName = primaryUnit?.UnitName ?? "Cái",
                    IsPrescription = m.IsPrescription,
                    InStock = inStock,
                    ImageUrl = ResolveCakeImageUrl(m.ImageUrl),
                    Url = $"/Home/Detail/{m.Id}"
                };
            }).ToList();

            return Json(results);
        }

        // =========================================================================
        // 3. TRANG TÌM KIẾM CHI TIẾT (FULL SEARCH VIEW)
        // =========================================================================
        [HttpGet]
        public async Task<IActionResult> Search(string? q, bool? prescription, Guid? categoryId)
        {
            var dtos = await _smartSearchService.SearchMedicinesAsync(q, prescription, categoryId);

            ViewBag.SearchKeyword = q;
            ViewBag.IsPrescriptionFilter = prescription;
            ViewBag.Categories = await _context.Categories.Where(c => c.IsActive).OrderBy(c => c.Name).ToListAsync();

            return View("SearchResults", dtos);
        }

        // =========================================================================
        // 4. CHI TIẾT DƯỢC PHẨM: GET /Home/Detail/{id}
        // =========================================================================
        [HttpGet]
        [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
        public async Task<IActionResult> Detail(Guid id)
        {
            var medicine = await _context.Medicines
                .AsNoTracking()
                .Include(m => m.Category)
                .Include(m => m.Units)
                .Include(m => m.Batches)
                .FirstOrDefaultAsync(m => m.Id == id && m.IsActive);

            if (medicine == null)
            {
                return NotFound();
            }

            var cardDto = MapToClientCard(medicine);
            var relatedEntities = await _context.Medicines
                .AsNoTracking()
                .Where(m => m.CategoryId == medicine.CategoryId && m.Id != medicine.Id && m.IsActive)
                .Include(m => m.Category)
                .Include(m => m.Units)
                .Include(m => m.Batches)
                .OrderByDescending(m => m.UpdatedAt ?? m.CreatedAt)
                .Take(4)
                .ToListAsync();

            ViewBag.RelatedMedicines = relatedEntities.Select(m => MapToClientCard(m)).ToList();

            return View(cardDto);
        }

        // =========================================================================
        // 5. TRANG ĐỘNG: /trang/{slug} (STATIC PAGE)
        // =========================================================================
        [HttpGet("trang/{slug}")]
        public async Task<IActionResult> StaticPage(string slug)
        {
            var querySlug = slug?.Trim().ToLower() ?? "";
            if (querySlug == "he-thong-nha-thuoc") querySlug = "he-thong-tiem-banh";
            if (querySlug == "giay-phep-gpp") querySlug = "gioi-thieu-huong-cake";

            var page = await _context.Pages
                .AsNoTracking()
                .FirstOrDefaultAsync(p => (p.Slug == querySlug || p.Slug == slug) && p.IsPublished);

            if (page == null)
            {
                // Fallback nếu CSDL chưa nạp page mới
                page = await _context.Pages.AsNoTracking().FirstOrDefaultAsync(p => p.IsPublished);
                if (page == null) return NotFound();
            }

            // Ghi đè hiển thị chuẩn thương hiệu Tiệm Bánh Hương Cake
            if (querySlug == "he-thong-tiem-banh" || slug == "he-thong-nha-thuoc" || page.Title.Contains("Nhà Thuốc") || page.Content.Contains("nhà thuốc") || page.Content.Contains("Dược sĩ"))
            {
                page.Title = "Hệ Thống Tiệm Bánh Hương Cake Patisserie Toàn Quốc";
                page.Content = @"<p class='mb-3'>Chào mừng bạn đến với hệ thống tiệm bánh tươi cao cấp <strong>Hương Cake Bakery &amp; Patisserie</strong>. Tự hào là điểm hẹn ngọt ngào của những tín đồ đam mê bánh ngọt phong cách Pháp, chúng tôi sẵn sàng phục vụ tại các chi nhánh:</p>
<ul class='list-unstyled d-flex flex-column gap-2 mb-4'>
    <li><i class='bi bi-geo-alt-fill text-danger me-2'></i><strong>Chi nhánh 1 (Trụ sở chính):</strong> 125 Phố Huế, Q. Hai Bà Trưng, Hà Nội - Hotline: 0902 345 678</li>
    <li><i class='bi bi-geo-alt-fill text-danger me-2'></i><strong>Chi nhánh 2:</strong> 48 Tràng Tiền, Q. Hoàn Kiếm, Hà Nội - Hotline: 0918 765 432</li>
    <li><i class='bi bi-geo-alt-fill text-danger me-2'></i><strong>Chi nhánh 3:</strong> 86 Nguyễn Trãi, P. Bến Thành, Quận 1, TP. Hồ Chí Minh - Hotline: 0903 888 999</li>
    <li><i class='bi bi-geo-alt-fill text-danger me-2'></i><strong>Chi nhánh 4:</strong> 152 Bạch Đằng, Q. Hải Châu, Đà Nẵng - Hotline: 0977 555 444</li>
</ul>
<p class='mb-2'>Toàn bộ các tiệm bánh đều mở cửa từ <strong>06:30 đến 22:30</strong> hàng ngày, phục vụ bánh tươi nướng mới nóng hổi mỗi sáng, tiệc trà chiều thư thái và thiết kế bánh sinh nhật theo yêu cầu trong 2-4 giờ.</p>";
            }
            else if (querySlug == "gioi-thieu-huong-cake" || slug == "giay-phep-gpp" || page.Title.Contains("GPP") || page.Content.Contains("GPP"))
            {
                page.Title = "Giới Thiệu Hương Cake & Tiêu Chuẩn Vệ Sinh An Toàn Thực Phẩm HACCP";
                page.Content = @"<p class='mb-3'><strong>Hương Cake Bakery &amp; Patisserie</strong> được sáng lập với tình yêu mãnh liệt dành cho nghệ thuật làm bánh thủ công cao cấp kiểu Pháp. Chúng tôi cam kết mang đến những sản phẩm bánh tinh túy, thanh lành và trọn vẹn yêu thương.</p>
<p class='mb-3'>Toàn bộ quy trình nhào bột, ủ men lạnh và nướng bánh đều tuân thủ nghiêm ngặt tiêu chuẩn vệ sinh an toàn thực phẩm <strong>HACCP &amp; ISO 22000</strong>. 100% nguyên liệu sử dụng là bơ lạt động vật nhập khẩu Elle &amp; Vire (Pháp), Cream Cheese Anchor (New Zealand) và Socola Callebaut (Bỉ), tuyệt đối không sử dụng chất bảo quản công nghiệp hoặc đường hóa học.</p>";
            }
            else if (querySlug == "chinh-sach-doi-tra")
            {
                page.Title = "Chính Sách Đổi Trả & Hoàn Tiền - Tiệm Bánh Hương Cake";
                page.Content = @"<p class='mb-3'>Tại <strong>Hương Cake</strong>, sự hài lòng của quý khách là ưu tiên hàng đầu. Mỗi chiếc bánh đều được làm tươi mới trong ngày và bảo quản bằng xe lạnh chuyên dụng.</p>
<ul class='d-flex flex-column gap-2 mb-3'>
    <li><strong>Đổi mới hoặc hoàn tiền 100%:</strong> Nếu bánh giao không đúng mẫu đã chốt, bị xô lệch nghiêm trọng do vận chuyển hoặc có vấn đề về chất lượng nguyên liệu khi nhận hàng.</li>
    <li><strong>Thời gian tiếp nhận:</strong> Quý khách vui lòng chụp ảnh hiện trạng hộp bánh trong vòng <strong>2 giờ</strong> kể từ lúc nhận hàng và gửi qua hotline <strong>0902 345 678</strong> để bếp xử lý đổi bánh ngay lập tức.</li>
    <li><strong>Điều chỉnh đơn đặt theo mẫu:</strong> Hỗ trợ thay đổi lời chúc, màu kem hoặc giờ giao miễn phí trước thời điểm giao tối thiểu 4 tiếng.</li>
</ul>";
            }

            return View("PageDetail", page);
        }

        // =========================================================================
        // 5.1 ALIAS TRANG GIỚI THIỆU / LIÊN HỆ / ĐẶT BÁNH THEO MẪU / CẨM NANG
        // =========================================================================
        [HttpGet("About")]
        [HttpGet("gioi-thieu")]
        public Task<IActionResult> About() => StaticPage("gioi-thieu-huong-cake");

        [HttpGet("Contact")]
        [HttpGet("lien-he")]
        public Task<IActionResult> Contact() => StaticPage("he-thong-tiem-banh");

        [HttpGet("Home/CustomOrder")]
        [HttpGet("dat-banh-theo-mau")]
        [Authorize]
        public IActionResult CustomOrder()
        {
            return View();
        }

        [HttpGet("Home/Articles")]
        [HttpGet("cam-nang")]
        public async Task<IActionResult> Articles()
        {
            var articles = await _context.Articles
                .AsNoTracking()
                .Where(a => a.IsPublished)
                .OrderByDescending(a => a.PublishedAt)
                .ToListAsync();

            return View(articles);
        }

        // =========================================================================
        // 6. BÀI VIẾT SỨC KHỎE: /suc-khoe/{slug} (ARTICLE)
        // =========================================================================
        [HttpGet("suc-khoe/{slug}")]
        public async Task<IActionResult> ArticleDetail(string slug)
        {
            var querySlug = slug?.Trim().ToLower() ?? "";
            if (querySlug == "huong-dan-paracetamol") querySlug = "bi-quyet-lam-banh-croissant";
            if (querySlug == "tuong-tac-khang-sinh") querySlug = "banh-ngot-va-tra-chieu";
            if (querySlug == "phong-ngua-tieu-duong") querySlug = "dong-banh-an-kieng-healthy";

            var article = await _context.Articles
                .AsNoTracking()
                .FirstOrDefaultAsync(a => (a.Slug == querySlug || a.Slug == slug) && a.IsPublished);

            if (article == null)
            {
                article = await _context.Articles.AsNoTracking().FirstOrDefaultAsync(a => a.IsPublished);
                if (article == null) return NotFound();
            }

            if (article.Title.Contains("Paracetamol") || article.Content.Contains("thuốc"))
            {
                article.Title = "Bí Quyết Làm Bánh Croissant Bơ Pháp Chuẩn Ngàn Lớp Thơm Ngon Tại Nhà";
                article.Summary = "Khám phá kỹ thuật cán bơ lạnh tảng và ủ men chậm tạo nên thớ bánh tổ ong giòn rụm béo ngậy chuẩn phong cách Pháp.";
                article.Content = "Để có mẻ croissant đạt chuẩn, thợ làm bánh cần chú ý nhiệt độ bơ luôn giữ ở mức 16-18°C và thời gian ủ bột lạnh tối thiểu 24 tiếng. Bánh nướng ở 200°C trong 15 phút đầu để tạo lớp vỏ nở xốp hoàn hảo...";
                article.ThumbnailUrl = "https://images.unsplash.com/photo-1555507036-ab1f4038808a?auto=format&fit=crop&w=600&q=80";
                article.AuthorName = "Bếp Trưởng Hương Cake";
            }

            ViewBag.RecentArticles = await _context.Articles
                .AsNoTracking()
                .Where(a => a.IsPublished && a.Id != article.Id)
                .OrderByDescending(a => a.PublishedAt)
                .Take(3)
                .ToListAsync();

            return View("ArticleDetail", article);
        }

        // =========================================================================
        // 7. DANH MỤC SẢN PHẨM: /danh-muc/{slug} hoặc /Category/{slug}
        // =========================================================================
        [HttpGet("danh-muc/{slug}")]
        [HttpGet("Category/{slug}")]
        [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
        public async Task<IActionResult> CategoryView(string slug)
        {
            var querySlug = slug?.Trim().ToLower() ?? "";
            if (querySlug == "thuoc-khang-sinh") querySlug = "banh-sinh-nhat-kem-tiec";
            if (querySlug == "thuoc-tim-mach") querySlug = "banh-mi-chau-au";
            if (querySlug == "thuoc-ke-don") querySlug = "banh-kem-sinh-nhat";
            if (querySlug == "thuoc-khong-ke-don") querySlug = "banh-mousse-cheesecake";
            if (querySlug == "thuc-pham-chuc-nang") querySlug = "banh-mi-pastry";
            if (querySlug == "dung-cu-y-te" || querySlug == "thiet-bi-y-te") querySlug = "cupcake-mini-cake";
            if (querySlug == "my-pham") querySlug = "banh-quy-tra-chieu";

            var category = await _context.Categories
                .AsNoTracking()
                .FirstOrDefaultAsync(c => (c.Slug == querySlug || c.Slug == slug) && c.IsActive);

            if (category == null)
            {
                return RedirectToAction(nameof(Search), new { q = (slug ?? "").Replace("-", " ") });
            }

            var medicines = await _context.Medicines
                .AsNoTracking()
                .Where(m => m.CategoryId == category.Id && m.IsActive)
                .Include(m => m.Category)
                .Include(m => m.Units)
                .Include(m => m.Batches)
                .OrderByDescending(m => m.UpdatedAt ?? m.CreatedAt)
                .ToListAsync();

            var dtos = medicines.Select(m => MapToClientCard(m)).ToList();
            ViewBag.CurrentCategory = category;

            return View("CategoryMedicines", dtos);
        }

        // =========================================================================
        // 8. MINI CART API ACTIONS (CHỈ CHO PHÉP KHI KHÁCH ĐÃ ĐĂNG NHẬP)
        // =========================================================================
        [HttpGet]
        public async Task<IActionResult> GetMiniCart()
        {
            if (User.Identity?.IsAuthenticated != true)
            {
                return Json(new CartSummaryDto());
            }

            var cart = await LoadCartAsync();
            return Json(cart);
        }

        public class AddToCartRequest
        {
            public Guid MedicineId { get; set; }
            public Guid UnitId { get; set; }
            public int Quantity { get; set; } = 1;
        }

        [HttpPost]
        public async Task<IActionResult> AddToCart([FromBody] AddToCartRequest req)
        {
            // Nghiệp vụ: Chưa đăng nhập thì không mua được hàng
            if (User.Identity?.IsAuthenticated != true)
            {
                var referer = Request.Headers["Referer"].ToString();
                var returnUrl = (!string.IsNullOrWhiteSpace(referer) && Url.IsLocalUrl(referer)) ? referer : "/";
                return Unauthorized(new
                {
                    success = false,
                    requireLogin = true,
                    message = "Bạn cần đăng nhập tài khoản để mua hàng. Bạn có muốn chuyển đến trang Đăng nhập ngay bây giờ không?",
                    redirectUrl = Url.Action("Login", "Account", new { returnUrl })
                });
            }

            if (req.MedicineId == Guid.Empty)
            {
                return BadRequest("Invalid MedicineId");
            }

            var med = await _context.Medicines
                .Include(m => m.Units)
                .Include(m => m.Category)
                .Include(m => m.Batches)
                .FirstOrDefaultAsync(m => m.Id == req.MedicineId && m.IsActive);

            if (med == null) return NotFound("Medicine not found");

            var unit = med.Units.FirstOrDefault(u => u.Id == req.UnitId)
                       ?? med.Units.FirstOrDefault(u => u.IsBaseUnit)
                       ?? med.Units.FirstOrDefault();

            if (unit == null) return BadRequest("Unit not found");

            var availBase = GetAvailableBaseStock(med);
            var conv = unit.ConversionRate > 0 ? unit.ConversionRate : 1m;
            var maxOrderable = (int)Math.Floor(availBase / conv);
            if (maxOrderable <= 0)
            {
                return BadRequest(new
                {
                    success = false,
                    outOfStock = true,
                    availableQuantity = 0,
                    message = $"Bánh \"{med.Name}\" hiện đã hết hàng trong kho, không thể chọn mua."
                });
            }

            var cart = await LoadCartAsync();
            var existing = cart.Items.FirstOrDefault(i => i.MedicineId == med.Id && i.UnitId == unit.Id);
            var requestedAdd = Math.Max(1, req.Quantity);
            var otherUnitsBaseQty = cart.Items
                .Where(i => i.MedicineId == med.Id && i.UnitId != unit.Id)
                .Sum(i => i.Quantity * (i.UnitConversionRate > 0 ? i.UnitConversionRate : 1m));
            var existingLineQty = existing?.Quantity ?? 0;
            var maxForThisUnit = (int)Math.Floor(Math.Max(0m, availBase - otherUnitsBaseQty) / conv);

            if (existingLineQty + requestedAdd > maxForThisUnit)
            {
                var remainingCanAdd = Math.Max(0, maxForThisUnit - existingLineQty);
                var msg = remainingCanAdd <= 0
                    ? $"Bánh \"{med.Name}\" chỉ còn {maxForThisUnit} {unit.UnitName} trong kho và bạn đã thêm đủ vào giỏ."
                    : $"Bánh \"{med.Name}\" hiện chỉ còn {maxForThisUnit} {unit.UnitName} khả dụng trong kho.";
                return BadRequest(new
                {
                    success = false,
                    outOfStock = true,
                    availableQuantity = maxForThisUnit,
                    message = msg
                });
            }

            var discPercent = med.Category?.DiscountPercent ?? 0;
            var origPrice = unit.SalePrice;
            var discountedPrice = discPercent > 0 
                ? Math.Round(origPrice * (100 - discPercent) / 100m) 
                : origPrice;

            if (existing != null)
            {
                existing.Quantity += requestedAdd;
                existing.IsSelected = true;
                existing.CategoryId = med.CategoryId;
                existing.CategoryName = med.Category?.Name ?? string.Empty;
                existing.DiscountPercent = discPercent;
                existing.OriginalUnitPrice = origPrice;
                existing.UnitPrice = discountedPrice;
                existing.AvailableQuantity = availBase;
                existing.UnitConversionRate = conv;
            }
            else
            {
                cart.Items.Add(new CartItemDto
                {
                    MedicineId = med.Id,
                    UnitId = unit.Id,
                    CategoryId = med.CategoryId,
                    CategoryName = med.Category?.Name ?? string.Empty,
                    MedicineName = med.Name,
                    UnitName = unit.UnitName,
                    DiscountPercent = discPercent,
                    OriginalUnitPrice = origPrice,
                    UnitPrice = discountedPrice,
                    Quantity = requestedAdd,
                    IsSelected = true,
                    IsPrescription = med.IsPrescription,
                    ImageUrl = ResolveCakeImageUrl(med.ImageUrl),
                    AvailableQuantity = availBase,
                    UnitConversionRate = conv
                });
            }

            await SaveCartAsync(cart);
            return Json(cart);
        }

        public class UpdateCartRequest
        {
            public Guid MedicineId { get; set; }
            public Guid UnitId { get; set; }
            public int Quantity { get; set; }
        }

        [HttpPost]
        public async Task<IActionResult> UpdateCartQuantity([FromBody] UpdateCartRequest req)
        {
            if (User.Identity?.IsAuthenticated != true)
            {
                return Unauthorized(new { success = false, requireLogin = true, message = "Bạn cần đăng nhập tài khoản để mua hàng. Bạn có muốn chuyển đến trang Đăng nhập ngay bây giờ không?" });
            }

            var cart = await LoadCartAsync();
            var item = cart.Items.FirstOrDefault(i => i.MedicineId == req.MedicineId && i.UnitId == req.UnitId);

            if (item != null)
            {
                if (req.Quantity <= 0)
                {
                    cart.Items.Remove(item);
                }
                else
                {
                    if (!item.InStock)
                    {
                        item.IsSelected = false;
                        await SaveCartAsync(cart);
                        return BadRequest(new
                        {
                            success = false,
                            outOfStock = true,
                            availableQuantity = 0,
                            message = $"Bánh \"{item.MedicineName}\" hiện đã hết hàng trong kho."
                        });
                    }

                    var conv = item.UnitConversionRate > 0 ? item.UnitConversionRate : 1m;
                    var otherUnitsBaseQty = cart.Items
                        .Where(i => i.MedicineId == item.MedicineId && i.UnitId != item.UnitId)
                        .Sum(i => i.Quantity * (i.UnitConversionRate > 0 ? i.UnitConversionRate : 1m));
                    var maxForThisLine = (int)Math.Floor(Math.Max(0m, item.AvailableQuantity - otherUnitsBaseQty) / conv);

                    if (req.Quantity > maxForThisLine)
                    {
                        return BadRequest(new
                        {
                            success = false,
                            outOfStock = true,
                            availableQuantity = maxForThisLine,
                            message = $"Bánh \"{item.MedicineName}\" chỉ còn tối đa {maxForThisLine} {item.UnitName} trong kho."
                        });
                    }

                    item.Quantity = req.Quantity;
                }
                await SaveCartAsync(cart);
            }

            return Json(cart);
        }

        public class RemoveCartRequest
        {
            public Guid MedicineId { get; set; }
            public Guid UnitId { get; set; }
        }

        [HttpPost]
        public async Task<IActionResult> RemoveFromCart([FromBody] RemoveCartRequest req)
        {
            if (User.Identity?.IsAuthenticated != true)
            {
                return Unauthorized(new { success = false, requireLogin = true, message = "Bạn cần đăng nhập tài khoản để mua hàng. Bạn có muốn chuyển đến trang Đăng nhập ngay bây giờ không?" });
            }

            var cart = await LoadCartAsync();
            var item = cart.Items.FirstOrDefault(i => i.MedicineId == req.MedicineId && i.UnitId == req.UnitId);

            if (item != null)
            {
                cart.Items.Remove(item);
                await SaveCartAsync(cart);
            }

            return Json(cart);
        }

        public class ToggleCartSelectionRequest
        {
            public Guid? MedicineId { get; set; }
            public Guid? UnitId { get; set; }
            public bool IsSelected { get; set; }
            public bool? SelectAll { get; set; }
        }

        [HttpPost]
        public async Task<IActionResult> ToggleCartSelection([FromBody] ToggleCartSelectionRequest req)
        {
            if (User.Identity?.IsAuthenticated != true)
            {
                return Unauthorized(new { success = false, requireLogin = true });
            }

            var cart = await LoadCartAsync();
            if (req.SelectAll.HasValue)
            {
                foreach (var it in cart.Items)
                {
                    it.IsSelected = req.SelectAll.Value && it.InStock;
                }
            }
            else if (req.MedicineId.HasValue && req.UnitId.HasValue)
            {
                var item = cart.Items.FirstOrDefault(i => i.MedicineId == req.MedicineId.Value && i.UnitId == req.UnitId.Value);
                if (item != null)
                {
                    if (req.IsSelected && !item.InStock)
                    {
                        item.IsSelected = false;
                        SaveCartToSession(cart);
                        return BadRequest(new
                        {
                            success = false,
                            outOfStock = true,
                            message = $"Bánh \"{item.MedicineName}\" hiện đã hết hàng trong kho, không thể chọn mua.",
                            cart
                        });
                    }
                    item.IsSelected = req.IsSelected && item.InStock;
                }
            }

            SaveCartToSession(cart);
            return Json(cart);
        }

        // =========================================================================
        
        public class SelectBirthdayRewardRequest
        {
            public string Choice { get; set; } = "SILVER_50K";
            public Guid? GiftMedicineId { get; set; }
            public Guid? GiftUnitId { get; set; }
        }

        [HttpPost]
        public async Task<IActionResult> SelectBirthdayReward([FromBody] SelectBirthdayRewardRequest req)
        {
            if (User.Identity?.IsAuthenticated != true)
            {
                return Unauthorized(new { success = false, requireLogin = true });
            }

            var userId = GetAuthenticatedUserId();
            var cart = await LoadCartAsync();
            var selectedSubTotal = cart.SelectedSubTotal;

            SaveBirthdaySelectionToSession(req);
            var privilege = await _birthdayLoyaltyService.EvaluateForUserAsync(
                userId,
                selectedSubTotal,
                req.Choice,
                req.GiftMedicineId,
                req.GiftUnitId);

            return Json(new { success = true, privilege });
        }

        // =========================================================================
        // 8.1 TRANG GIỎ HÀNG CHUYÊN BIỆT: GET /Home/Cart hoặc /Cart
        // =========================================================================
        [HttpGet]
        public async Task<IActionResult> Cart()
        {
            var cart = await LoadCartAsync();
            var medIds = cart.Items.Select(i => i.MedicineId).Distinct().ToList();
            var interactions = await _interactionService.CheckInteractionsAsync(medIds);
            ViewBag.DrugInteractions = interactions;

            var userId = GetAuthenticatedUserId();
            var bdaySel = GetBirthdaySelectionFromSession();
            ViewBag.BirthdayPrivilege = await _birthdayLoyaltyService.EvaluateForUserAsync(
                userId,
                cart.SelectedSubTotal,
                bdaySel?.Choice,
                bdaySel?.GiftMedicineId,
                bdaySel?.GiftUnitId);

            return View(cart);
        }

        // 9. TRANG ĐẶT MUA THUỐC CHO KHÁCH HÀNG (/Home/Checkout)
        // =========================================================================
        [HttpGet]
        [Authorize]
        public async Task<IActionResult> Checkout()
        {
            var cart = await LoadCartAsync();
            if (cart.Items.Count == 0)
            {
                TempData["ClientSuccessMessage"] = "Giỏ hàng của bạn đang trống. Hãy lựa chọn món bánh yêu thích trước khi đặt hàng.";
                return RedirectToAction(nameof(Index));
            }

            var selectedItems = cart.Items.Where(i => i.IsSelected && i.InStock).ToList();
            if (selectedItems.Count == 0)
            {
                TempData["ClientErrorMessage"] = cart.OutOfStockCount > 0
                    ? "Các sản phẩm khả dụng chưa được tích chọn hoặc bánh trong giỏ hiện đã hết hàng. Vui lòng kiểm tra lại giỏ bánh."
                    : "Vui lòng tích chọn ít nhất 1 sản phẩm trong giỏ bánh để tiến hành thanh toán.";
                return RedirectToAction(nameof(Cart));
            }

            var checkoutCart = new CartSummaryDto { Items = selectedItems };

            var model = new CustomerCheckoutRequestDto();
            var userId = GetAuthenticatedUserId();
            if (userId.HasValue)
            {
                var customer = await _context.Users.AsNoTracking().FirstOrDefaultAsync(u => u.Id == userId.Value);
                if (customer != null)
                {
                    model.ReceiverName = customer.FullName;
                    model.ReceiverPhone = customer.PhoneNumber;
                }
            }

            var bdaySel = GetBirthdaySelectionFromSession();
            var birthdayPrivilege = await _birthdayLoyaltyService.EvaluateForUserAsync(
                userId,
                checkoutCart.SubTotal,
                bdaySel?.Choice,
                bdaySel?.GiftMedicineId,
                bdaySel?.GiftUnitId);

            model.BirthdayChoice = birthdayPrivilege.SelectedChoice;
            model.BirthdayGiftMedicineId = birthdayPrivilege.SelectedGiftMedicineId;
            model.BirthdayGiftUnitId = birthdayPrivilege.SelectedGiftUnitId;

            ViewBag.Cart = checkoutCart;
            ViewBag.BirthdayPrivilege = birthdayPrivilege;
            var medIds = selectedItems.Select(i => i.MedicineId).Distinct().ToList();
            ViewBag.DrugInteractions = await _interactionService.CheckInteractionsAsync(medIds);
            return View(model);
        }

        [HttpPost]
        [Authorize]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> PlaceOrder(CustomerCheckoutRequestDto model)
        {
            var cart = await LoadCartAsync();
            if (cart.Items.Count == 0)
            {
                TempData["ClientSuccessMessage"] = "Giỏ hàng trống, không thể tạo đơn.";
                return RedirectToAction(nameof(Index));
            }

            var selectedItems = cart.Items.Where(i => i.IsSelected && i.InStock).ToList();
            if (selectedItems.Count == 0)
            {
                TempData["ClientErrorMessage"] = cart.OutOfStockCount > 0
                    ? "Bánh trong giỏ hiện đã hết hàng hoặc chưa được tích chọn. Vui lòng kiểm tra lại giỏ bánh."
                    : "Vui lòng tích chọn ít nhất 1 sản phẩm trong giỏ bánh để đặt hàng.";
                return RedirectToAction(nameof(Cart));
            }

            var checkoutCart = new CartSummaryDto { Items = selectedItems };
            var userId = GetAuthenticatedUserId();
            var bdaySel = GetBirthdaySelectionFromSession();
            var chosenMode = !string.IsNullOrWhiteSpace(model.BirthdayChoice) ? model.BirthdayChoice : bdaySel?.Choice;
            var chosenGiftMedId = model.BirthdayGiftMedicineId ?? bdaySel?.GiftMedicineId;
            var chosenGiftUnitId = model.BirthdayGiftUnitId ?? bdaySel?.GiftUnitId;

            var birthdayPrivilege = await _birthdayLoyaltyService.EvaluateForUserAsync(
                userId,
                checkoutCart.SubTotal,
                chosenMode,
                chosenGiftMedId,
                chosenGiftUnitId);

            if (!ModelState.IsValid)
            {
                ViewBag.Cart = checkoutCart;
                ViewBag.BirthdayPrivilege = birthdayPrivilege;
                var medIdsInvalid = selectedItems.Select(i => i.MedicineId).Distinct().ToList();
                ViewBag.DrugInteractions = await _interactionService.CheckInteractionsAsync(medIdsInvalid);
                return View("Checkout", model);
            }

            decimal merchandiseTotal = checkoutCart.OriginalSubTotal;
            decimal totalDiscount = checkoutCart.TotalDiscountAmount;
            decimal shippingFee = checkoutCart.SubTotal >= 300000m ? 0m : 25000m;
            decimal birthdayDiscount = 0m;
            string birthdayNote = string.Empty;
            var today = DateTime.Now.Date;
            var nowUtc = DateTime.UtcNow;

            Medicine? giftMed = null;
            MedicineUnit? giftUnit = null;

            if (birthdayPrivilege.IsEligibleToday)
            {
                if (birthdayPrivilege.SelectedChoice == "GOLD_40_PERCENT")
                {
                    birthdayDiscount = birthdayPrivilege.BirthdayDiscountAmount;
                    totalDiscount += birthdayDiscount;
                    birthdayNote = $"[🎂 Ưu đãi Sinh Nhật Hạng {birthdayPrivilege.Tier} (-40%): Tiết kiệm -{birthdayDiscount:N0} đ | Đã dùng 1/1 lần năm {today.Year}]";
                }
                else if (birthdayPrivilege.SelectedChoice == "SILVER_50K")
                {
                    birthdayDiscount = birthdayPrivilege.BirthdayDiscountAmount;
                    totalDiscount += birthdayDiscount;
                    birthdayNote = $"[🎂 Ưu đãi Sinh Nhật Hạng Bạc (Giảm 50K): Tiết kiệm -{birthdayDiscount:N0} đ | Đã dùng 1/1 lần năm {today.Year}]";
                }
                else if (birthdayPrivilege.SelectedChoice == "SILVER_FREE_CAKE" && birthdayPrivilege.SelectedGiftMedicineId.HasValue && birthdayPrivilege.SelectedGiftUnitId.HasValue)
                {
                    giftMed = await _context.Medicines.AsNoTracking().FirstOrDefaultAsync(m => m.Id == birthdayPrivilege.SelectedGiftMedicineId.Value && m.IsActive);
                    giftUnit = await _context.MedicineUnits.AsNoTracking().FirstOrDefaultAsync(u => u.Id == birthdayPrivilege.SelectedGiftUnitId.Value && u.MedicineId == birthdayPrivilege.SelectedGiftMedicineId.Value);

                    if (giftMed != null && giftUnit != null)
                    {
                        merchandiseTotal += giftUnit.SalePrice;
                        totalDiscount += giftUnit.SalePrice;
                        birthdayNote = $"[🎁 Quà Sinh Nhật Hạng Bạc: Tặng miễn phí 1x {giftMed.Name} ({giftUnit.UnitName}) trị giá {giftUnit.SalePrice:N0} đ -> 0 đ | Đã dùng 1/1 lần năm {today.Year}]";
                    }
                }
            }

            decimal finalAmount = Math.Max(0m, checkoutCart.SubTotal - birthdayDiscount) + shippingFee;
            var orderCode = $"WEB-{DateTime.UtcNow:yyyyMMdd}-{Random.Shared.Next(1000, 9999)}";

            var discountNote = checkoutCart.TotalDiscountAmount > 0
                ? $"[Ưu đãi danh mục: Tiết kiệm -{checkoutCart.TotalDiscountAmount:N0} đ]"
                : string.Empty;

            var order = new Order
            {
                OrderCode = orderCode,
                Channel = "WEB",
                CustomerId = userId,
                CreatorId = userId,
                OrderDate = DateTimeOffset.UtcNow,
                TotalMerchandiseAmount = merchandiseTotal,
                DiscountAmount = totalDiscount,
                ShippingFee = shippingFee,
                FinalAmount = finalAmount,
                PaymentStatus = "UNPAID",
                OrderStatus = "PENDING",
                ShippingAddress = model.ShippingAddress.Trim(),
                Note = string.Join(" | ", new[]
                {
                    $"Người nhận: {model.ReceiverName.Trim()} - SĐT: {model.ReceiverPhone.Trim()}",
                    string.IsNullOrWhiteSpace(model.Note) ? null : $"Ghi chú: {model.Note.Trim()}",
                    string.IsNullOrEmpty(discountNote) ? null : discountNote,
                    string.IsNullOrEmpty(birthdayNote) ? null : birthdayNote
                }.Where(s => !string.IsNullOrEmpty(s)))
            };

            foreach (var item in checkoutCart.Items)
            {
                // Ưu tiên lô bánh còn hạn dùng gần nhất theo chuẩn FEFO (chỉ lấy lô đang hoạt động & còn tồn kho > 0)
                var candidateBatches = await _context.MedicineBatches
                    .Where(b => b.MedicineId == item.MedicineId && b.Status == "ACTIVE" && b.ExpDate > nowUtc && b.RemainingQuantity > 0)
                    .OrderBy(b => b.ExpDate)
                    .ToListAsync();

                var activeBatches = candidateBatches.Where(b => b.RemainingQuantity > 0).ToList();
                var conv = item.UnitConversionRate > 0 ? item.UnitConversionRate : 1m;
                var requiredBaseQty = item.Quantity * conv;
                var totalAvailableBase = activeBatches.Sum(b => b.RemainingQuantity);

                if (activeBatches.Count == 0 || totalAvailableBase <= 0m)
                {
                    ModelState.AddModelError(string.Empty, $"Bánh \"{item.MedicineName}\" hiện đã hết hàng trong kho, không thể chọn mua.");
                    ViewBag.Cart = checkoutCart;
                    ViewBag.BirthdayPrivilege = birthdayPrivilege;
                    var medIdsMissing = selectedItems.Select(i => i.MedicineId).Distinct().ToList();
                    ViewBag.DrugInteractions = await _interactionService.CheckInteractionsAsync(medIdsMissing);
                    return View("Checkout", model);
                }

                if (totalAvailableBase < requiredBaseQty)
                {
                    var maxAvailUnit = (int)Math.Floor(totalAvailableBase / conv);
                    ModelState.AddModelError(string.Empty, $"Bánh \"{item.MedicineName}\" hiện chỉ còn {maxAvailUnit} {item.UnitName} trong kho, không đủ số lượng đặt ({item.Quantity}).");
                    ViewBag.Cart = checkoutCart;
                    ViewBag.BirthdayPrivilege = birthdayPrivilege;
                    var medIdsShort = selectedItems.Select(i => i.MedicineId).Distinct().ToList();
                    ViewBag.DrugInteractions = await _interactionService.CheckInteractionsAsync(medIdsShort);
                    return View("Checkout", model);
                }

                var primaryBatch = activeBatches[0];
                decimal remainingNeed = requiredBaseQty;
                foreach (var b in activeBatches)
                {
                    if (remainingNeed <= 0m) break;
                    var take = Math.Min(b.RemainingQuantity, remainingNeed);
                    b.RemainingQuantity -= take;
                    remainingNeed -= take;
                    if (b.RemainingQuantity <= 0m)
                    {
                        b.RemainingQuantity = 0m;
                        b.Status = "EMPTY";
                    }
                }

                order.Items.Add(new OrderItem
                {
                    OrderId = order.Id,
                    MedicineId = item.MedicineId,
                    BatchId = primaryBatch.Id,
                    UnitId = item.UnitId,
                    Quantity = item.Quantity,
                    UnitPrice = item.OriginalUnitPrice > 0 ? item.OriginalUnitPrice : item.UnitPrice,
                    DiscountAmount = item.DiscountAmount,
                    LineTotal = item.LineTotal
                });
            }

            if (giftMed != null && giftUnit != null)
            {
                var giftCandidateBatches = await _context.MedicineBatches
                    .Where(b => b.MedicineId == giftMed.Id && b.Status == "ACTIVE" && b.ExpDate > nowUtc && b.RemainingQuantity > 0)
                    .OrderBy(b => b.ExpDate)
                    .ToListAsync();

                var giftActiveBatches = giftCandidateBatches.Where(b => b.RemainingQuantity > 0).ToList();
                var giftConv = giftUnit.ConversionRate > 0 ? giftUnit.ConversionRate : 1m;
                if (giftActiveBatches.Count == 0 || giftActiveBatches.Sum(b => b.RemainingQuantity) < giftConv)
                {
                    ModelState.AddModelError(string.Empty, $"Bánh quà tặng sinh nhật \"{giftMed.Name}\" hiện đã hết hàng trong kho. Vui lòng chọn chiếc bánh khác hoặc đổi sang giảm 50.000đ.");
                    ViewBag.Cart = checkoutCart;
                    ViewBag.BirthdayPrivilege = birthdayPrivilege;
                    var medIdsGiftMissing = selectedItems.Select(i => i.MedicineId).Distinct().ToList();
                    ViewBag.DrugInteractions = await _interactionService.CheckInteractionsAsync(medIdsGiftMissing);
                    return View("Checkout", model);
                }

                var giftPrimaryBatch = giftActiveBatches[0];
                decimal giftNeed = giftConv;
                foreach (var gb in giftActiveBatches)
                {
                    if (giftNeed <= 0m) break;
                    var take = Math.Min(gb.RemainingQuantity, giftNeed);
                    gb.RemainingQuantity -= take;
                    giftNeed -= take;
                    if (gb.RemainingQuantity <= 0m)
                    {
                        gb.RemainingQuantity = 0m;
                        gb.Status = "EMPTY";
                    }
                }

                order.Items.Add(new OrderItem
                {
                    OrderId = order.Id,
                    MedicineId = giftMed.Id,
                    BatchId = giftPrimaryBatch.Id,
                    UnitId = giftUnit.Id,
                    Quantity = 1,
                    UnitPrice = giftUnit.SalePrice,
                    DiscountAmount = giftUnit.SalePrice,
                    LineTotal = 0m
                });
            }

            order.Transactions.Add(new PaymentTransaction
            {
                OrderId = order.Id,
                PaymentMethod = string.IsNullOrWhiteSpace(model.PaymentMethod) ? "COD" : model.PaymentMethod.Trim(),
                Amount = order.FinalAmount,
                Status = "PENDING"
            });

            await _context.Orders.AddAsync(order);

            // Đánh dấu đã sử dụng ưu đãi sinh nhật 1 lần duy nhất trong năm (hết hạn sau đơn này)
            if (birthdayPrivilege.IsEligibleToday && userId.HasValue && !string.IsNullOrEmpty(birthdayNote))
            {
                var trackedUser = await _context.Users.FirstOrDefaultAsync(u => u.Id == userId.Value);
                if (trackedUser != null)
                {
                    trackedUser.BirthdayRewardClaimedYear = today.Year;
                    trackedUser.BirthdayRewardClaimedAt = DateTimeOffset.UtcNow;
                    trackedUser.UpdatedAt = DateTimeOffset.UtcNow;

                    await _context.AuditLogs.AddAsync(new AuditLog
                    {
                        TableName = "users",
                        RecordId = trackedUser.Id.ToString(),
                        Action = "BIRTHDAY_REWARD_CLAIMED",
                        ChangedBy = trackedUser.Id,
                        ChangedAt = DateTimeOffset.UtcNow,
                        NewValues = JsonSerializer.Serialize(new
                        {
                            OrderCode = order.OrderCode,
                            Tier = birthdayPrivilege.Tier,
                            Choice = birthdayPrivilege.SelectedChoice,
                            BirthdayDiscount = birthdayDiscount,
                            GiftCake = birthdayPrivilege.SelectedGiftName,
                            ClaimedYear = today.Year
                        })
                    });
                }
                HttpContext.Session.Remove(BIRTHDAY_SESSION_KEY);
            }

            await _context.SaveChangesAsync();

            // Chỉ xóa các sản phẩm đã mua, giữ nguyên các sản phẩm chưa tích chọn lại trong giỏ hàng
            var remainingCart = new CartSummaryDto
            {
                Items = cart.Items.Where(i => !i.IsSelected).ToList()
            };
            await SaveCartAsync(remainingCart);

            var isQrPayment = (model.PaymentMethod?.Trim().ToUpperInvariant() is "BANK_TRANSFER" or "QR" or "VIETQR");
            if (isQrPayment)
            {
                TempData["ClientSuccessMessage"] = $"Đặt bánh thành công! Vui lòng quét mã VietQR bên dưới để thanh toán số tiền {order.FinalAmount:N0} đ.";
                return RedirectToAction(nameof(PaymentQR), new { orderId = order.Id });
            }

            TempData["ClientSuccessMessage"] = $"Đặt bánh thành công! Mã đơn hàng của bạn là {order.OrderCode}. Bạn sẽ thanh toán khi nhận hàng (COD). Bếp trưởng Hương Cake đang chuẩn bị bánh để giao cho Shipper.";
            return RedirectToAction(nameof(OrderDetail), new { id = order.Id });
        }

        // =========================================================================
        // 10. TRANG THANH TOĂN VIETQR: GET /Home/PaymentQR?orderId={id}
        // =========================================================================
        [HttpGet]
        [Authorize]
        public async Task<IActionResult> PaymentQR(Guid orderId)
        {
            var userId = GetAuthenticatedUserId();
            var order = await _context.Orders
                .Include(o => o.Items)
                    .ThenInclude(i => i.Medicine)
                .Include(o => o.Transactions)
                .FirstOrDefaultAsync(o => o.Id == orderId);

            if (order == null)
            {
                TempData["ClientErrorMessage"] = "Không tìm thấy đơn hàng yêu cầu.";
                return RedirectToAction(nameof(Index));
            }

            if (order.CustomerId != userId && !User.IsInRole("ADMIN") && !User.IsInRole("PHARMACIST"))
            {
                return Forbid();
            }

            // Nếu đơn đã được người bán xác nhận nhận tiền rồi thì chuyển ngay sang xem Hóa đơn
            if (order.PaymentStatus == "PAID")
            {
                TempData["ClientSuccessMessage"] = $"Đơn hàng {order.OrderCode} đã được Thu ngân Hương Cake xác nhận nhận tiền thành công!";
                return RedirectToAction(nameof(OrderDetail), new { id = order.Id });
            }

            return View(order);
        }

        // =========================================================================
        // 10.1 KHÁCH BÁO ĐÃ CHUYỂN KHOẢN: POST /Home/NotifyTransferred
        // =========================================================================
        [HttpPost]
        [Authorize]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> NotifyTransferred([FromForm] Guid orderId)
        {
            var userId = GetAuthenticatedUserId();
            var order = await _context.Orders.FirstOrDefaultAsync(o => o.Id == orderId && o.CustomerId == userId);
            if (order == null)
            {
                return Json(new { success = false, message = "Không tìm thấy đơn hàng." });
            }

            var noteMsg = $"[Khách hàng ({User.Identity?.Name}) BÁO ĐÃ CHUYỂN KHOẢN XONG lúc {DateTime.Now:dd/MM/yyyy HH:mm} - Chờ Thu ngân Hương Cake xác nhận nhận tiền]";
            if (!(order.Note?.Contains("BÁO ĐÃ CHUYỂN KHOẢN XONG") ?? false))
            {
                order.Note = string.Join(" | ", new[] { order.Note, noteMsg }.Where(s => !string.IsNullOrEmpty(s)));
                if (order.PaymentStatus != "PAID")
                {
                    order.PaymentStatus = "PENDING";
                }
                order.UpdatedAt = DateTimeOffset.UtcNow;
                await _context.SaveChangesAsync();
            }

            return Json(new
            {
                success = true,
                message = "Đã thông báo đến Thu ngân Hương Cake! Đang chờ xác nhận nhận tiền...",
                orderCode = order.OrderCode
            });
        }

        // =========================================================================
        // 10.2 KIỂM TRA TRẠNG THÁI THANH TOÁN THỜI GIAN THỰC (POLLING)
        // =========================================================================
        [HttpGet]
        [Authorize]
        public async Task<IActionResult> CheckPaymentStatus(Guid orderId)
        {
            var userId = GetAuthenticatedUserId();
            var order = await _context.Orders
                .AsNoTracking()
                .FirstOrDefaultAsync(o => o.Id == orderId && (o.CustomerId == userId || User.IsInRole("ADMIN") || User.IsInRole("PHARMACIST")));

            if (order == null)
            {
                return Json(new { success = false, message = "Không tìm thấy đơn hàng." });
            }

            var isPaid = (order.PaymentStatus == "PAID");
            var isShippingOrCompleted = order.OrderStatus is "SHIPPING" or "CUSTOMER_RECEIVED" or "COMPLETED";

            return Json(new
            {
                success = true,
                isPaid = isPaid,
                orderStatus = order.OrderStatus,
                paymentStatus = order.PaymentStatus,
                isShippingOrCompleted = isShippingOrCompleted,
                redirectUrl = Url.Action("OrderDetail", "Home", new { id = order.Id })
            });
        }

        // =========================================================================
        // 11. DANH SÁCH ĐƠN HÀNG CỦA KHÁCH: GET /Home/MyOrders
        // =========================================================================
        [HttpGet]
        [Authorize]
        public async Task<IActionResult> MyOrders()
        {
            var userId = GetAuthenticatedUserId();
            if (!userId.HasValue) return RedirectToAction("Login", "Account");

            var orders = await _context.Orders
                .AsNoTracking()
                .Where(o => o.CustomerId == userId.Value)
                .Include(o => o.Items)
                    .ThenInclude(i => i.Medicine)
                .Include(o => o.Transactions)
                .OrderByDescending(o => o.OrderDate)
                .ToListAsync();

            var prescriptions = await _context.PrescriptionSubmissions
                .AsNoTracking()
                .Include(s => s.AssignedPharmacist)
                .Include(s => s.Order)
                .Include(s => s.Items)
                    .ThenInclude(i => i.Medicine)
                .Where(s => s.CustomerId == userId.Value)
                .OrderByDescending(s => s.CreatedAt)
                .ToListAsync();

            ViewBag.Prescriptions = prescriptions;

            return View(orders);
        }

        // =========================================================================
        // 12. CHI TIẾT ĐƠN HÀNG PHÍA KHÁCH: GET /Home/OrderDetail/{id}
        // =========================================================================
        [HttpGet]
        [Authorize]
        public async Task<IActionResult> OrderDetail(Guid id)
        {
            var userId = GetAuthenticatedUserId();
            if (!userId.HasValue) return RedirectToAction("Login", "Account");

            var order = await _context.Orders
                .AsNoTracking()
                .Include(o => o.Items)
                    .ThenInclude(i => i.Medicine)
                .Include(o => o.Items)
                    .ThenInclude(i => i.Unit)
                .Include(o => o.Transactions)
                .FirstOrDefaultAsync(o => o.Id == id);

            if (order == null)
            {
                TempData["ClientErrorMessage"] = "Không tìm thấy đơn hàng.";
                return RedirectToAction(nameof(MyOrders));
            }

            if (order.CustomerId != userId.Value && !User.IsInRole("ADMIN") && !User.IsInRole("PHARMACIST"))
            {
                return Forbid();
            }

            return View(order);
        }

        // =========================================================================
        // 13. KHÁCH BẤM XÁC NHẬN ĐÃ NHẬN HÀNG: POST /Home/ConfirmReceived
        // =========================================================================
        [HttpPost]
        [Authorize]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ConfirmReceived(Guid orderId)
        {
            var userId = GetAuthenticatedUserId();
            if (!userId.HasValue) return RedirectToAction("Login", "Account");

            var order = await _context.Orders.FirstOrDefaultAsync(o => o.Id == orderId && o.CustomerId == userId.Value);
            if (order == null)
            {
                TempData["ClientErrorMessage"] = "Không tìm thấy đơn hàng.";
                return RedirectToAction(nameof(MyOrders));
            }

            if (order.OrderStatus != "SHIPPING")
            {
                TempData["ClientWarningMessage"] = $"Đơn hàng hiện đang ở trạng thái {order.OrderStatus}, không thể xác nhận nhận hàng.";
                return RedirectToAction(nameof(OrderDetail), new { id = orderId });
            }

            var noteMsg = $"[Khách hàng ({User.Identity?.Name}) đã bấm xác nhận ĐÃ NHẬN ĐƯỢC HÀNG & THANH TOÁN CHO SHIPPER lúc {DateTime.Now:dd/MM/yyyy HH:mm}]";
            order.OrderStatus = "CUSTOMER_RECEIVED";
            order.Note = string.Join(" | ", new[] { order.Note, noteMsg }.Where(s => !string.IsNullOrEmpty(s)));
            order.UpdatedAt = DateTimeOffset.UtcNow;

            await _context.SaveChangesAsync();

            TempData["ClientSuccessMessage"] = "Bạn đã xác nhận nhận bánh và thanh toán thành công! Thông báo đã được gửi về cho Tiệm Bánh Hương Cake để hoàn tất đơn bánh.";
            return RedirectToAction(nameof(OrderDetail), new { id = orderId });
        }

        private SelectBirthdayRewardRequest? GetBirthdaySelectionFromSession()
        {
            var json = HttpContext.Session.GetString(BIRTHDAY_SESSION_KEY);
            if (string.IsNullOrWhiteSpace(json)) return null;
            try
            {
                return JsonSerializer.Deserialize<SelectBirthdayRewardRequest>(json);
            }
            catch
            {
                return null;
            }
        }

        private void SaveBirthdaySelectionToSession(SelectBirthdayRewardRequest selection)
        {
            HttpContext.Session.SetString(BIRTHDAY_SESSION_KEY, JsonSerializer.Serialize(selection));
        }

        private Guid? GetAuthenticatedUserId()
        {
            if (User.Identity?.IsAuthenticated != true) return null;
            var idStr = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
            return Guid.TryParse(idStr, out var id) ? id : null;
        }

        private async Task<CartSummaryDto> LoadCartAsync()
        {
            var sessionCart = GetCartFromSession();
            var userId = GetAuthenticatedUserId();

            if (sessionCart.Items.Count == 0 && userId.HasValue)
            {
                var dbCart = await _context.Carts
                    .AsNoTracking()
                    .FirstOrDefaultAsync(c => c.UserId == userId.Value && c.Channel == "WEB");

                if (dbCart != null)
                {
                    var dbItems = await _context.CartItems
                        .AsNoTracking()
                        .Where(ci => ci.CartId == dbCart.Id)
                        .Include(ci => ci.Medicine)
                            .ThenInclude(m => m.Category)
                        .Include(ci => ci.Unit)
                        .ToListAsync();

                    foreach (var ci in dbItems)
                    {
                        if (ci.Medicine == null || ci.Unit == null || !ci.Medicine.IsActive) continue;
                        var disc = ci.Medicine.Category?.DiscountPercent ?? 0;
                        var origPrice = ci.Unit.SalePrice;
                        var discountedPrice = disc > 0 ? Math.Round(origPrice * (100 - disc) / 100m) : origPrice;

                        sessionCart.Items.Add(new CartItemDto
                        {
                            MedicineId = ci.MedicineId,
                            UnitId = ci.UnitId,
                            CategoryId = ci.Medicine.CategoryId,
                            CategoryName = ci.Medicine.Category?.Name ?? string.Empty,
                            MedicineName = ci.Medicine.Name,
                            UnitName = ci.Unit.UnitName,
                            DiscountPercent = disc,
                            OriginalUnitPrice = origPrice,
                            UnitPrice = discountedPrice,
                            Quantity = (int)Math.Max(1, Math.Round(ci.Quantity)),
                            IsPrescription = ci.Medicine.IsPrescription,
                            ImageUrl = ResolveCakeImageUrl(ci.Medicine.ImageUrl)
                        });
                    }
                }
            }

            // Đồng bộ tên, giá, đơn vị, ảnh và mức giảm giá mới nhất từ CSDL (xóa bánh đã ngừng kinh doanh)
            if (sessionCart.Items.Count > 0)
            {
                var medIds = sessionCart.Items.Select(i => i.MedicineId).Distinct().ToList();
                var medicines = await _context.Medicines
                    .AsNoTracking()
                    .Include(m => m.Category)
                    .Include(m => m.Units)
                    .Include(m => m.Batches)
                    .Where(m => medIds.Contains(m.Id) && m.IsActive)
                    .ToListAsync();

                var medDict = medicines.ToDictionary(m => m.Id);

                for (int idx = sessionCart.Items.Count - 1; idx >= 0; idx--)
                {
                    var item = sessionCart.Items[idx];
                    if (!medDict.TryGetValue(item.MedicineId, out var med) || med == null)
                    {
                        sessionCart.Items.RemoveAt(idx);
                        continue;
                    }

                    item.MedicineName = med.Name;
                    item.IsPrescription = med.IsPrescription;
                    item.CategoryId = med.CategoryId;
                    item.CategoryName = med.Category?.Name ?? string.Empty;
                    var currentDisc = med.Category?.DiscountPercent ?? 0;
                    item.DiscountPercent = currentDisc;
                    item.ImageUrl = ResolveCakeImageUrl(med.ImageUrl);

                    var unit = med.Units?.FirstOrDefault(u => u.Id == item.UnitId)
                               ?? med.Units?.FirstOrDefault(u => u.IsBaseUnit)
                               ?? med.Units?.FirstOrDefault();

                    if (unit != null)
                    {
                        item.UnitId = unit.Id;
                        item.UnitName = unit.UnitName;
                        item.OriginalUnitPrice = unit.SalePrice;
                        item.UnitPrice = currentDisc > 0
                            ? Math.Round(unit.SalePrice * (100 - currentDisc) / 100m)
                            : unit.SalePrice;
                    }

                    var availBase = GetAvailableBaseStock(med);
                    item.AvailableQuantity = availBase;
                    item.UnitConversionRate = (unit != null && unit.ConversionRate > 0) ? unit.ConversionRate : 1m;
                    if (!item.InStock)
                    {
                        item.IsSelected = false;
                    }
                    else if (item.Quantity > item.MaxOrderableQuantity)
                    {
                        item.Quantity = item.MaxOrderableQuantity;
                    }
                }

                SaveCartToSession(sessionCart);
            }

            return sessionCart;
        }
        private async Task SaveCartAsync(CartSummaryDto cart)
        {
            SaveCartToSession(cart);

            var userId = GetAuthenticatedUserId();
            if (!userId.HasValue) return;

            var dbCart = await _context.Carts
                .Include(c => c.Items)
                .FirstOrDefaultAsync(c => c.UserId == userId.Value && c.Channel == "WEB");

            if (dbCart == null)
            {
                dbCart = new Cart { UserId = userId.Value, Channel = "WEB" };
                await _context.Carts.AddAsync(dbCart);
                await _context.SaveChangesAsync();
            }

            if (dbCart.Items.Count > 0)
            {
                _context.CartItems.RemoveRange(dbCart.Items);
            }

            foreach (var item in cart.Items)
            {
                _context.CartItems.Add(new CartItem
                {
                    CartId = dbCart.Id,
                    MedicineId = item.MedicineId,
                    UnitId = item.UnitId,
                    Quantity = item.Quantity
                });
            }

            await _context.SaveChangesAsync();
        }

        private CartSummaryDto GetCartFromSession()
        {
            var json = HttpContext.Session.GetString(CART_SESSION_KEY);
            if (string.IsNullOrEmpty(json))
            {
                return new CartSummaryDto();
            }

            try
            {
                return JsonSerializer.Deserialize<CartSummaryDto>(json) ?? new CartSummaryDto();
            }
            catch
            {
                return new CartSummaryDto();
            }
        }

        private void SaveCartToSession(CartSummaryDto cart)
        {
            var json = JsonSerializer.Serialize(cart);
            HttpContext.Session.SetString(CART_SESSION_KEY, json);
        }

        public IActionResult Privacy()
        {
            return View();
        }

        [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
        public IActionResult Error()
        {
            return View(new ErrorViewModel { RequestId = Activity.Current?.Id ?? HttpContext.TraceIdentifier });
        }
    }
}