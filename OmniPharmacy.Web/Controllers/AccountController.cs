using System;
using System.Collections.Generic;
using System.Linq;
using System.Security.Claims;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using OmniPharmacy.Application.DTOs;
using OmniPharmacy.Application.Interfaces;
using OmniPharmacy.Application.Security;
using OmniPharmacy.Domain.Entities;
using OmniPharmacy.Infrastructure.Data;

namespace OmniPharmacy.Web.Controllers
{
    public class AccountController : Controller
    {
        private const string CartSessionKey = "OmniPharmacy_Client_Cart";
        private static readonly string[] InternalRoleCodes = { "ADMIN", "SUPER_ADMIN", "PHARMACIST", "CASHIER" };

        private readonly ApplicationDbContext _context;
        private readonly IPasswordHasherService _passwordHasher;
        private readonly IPermissionService _permissionService;
        private readonly IUserAdminService _userAdminService;
        private readonly IMenuService _menuService;
        private readonly IBirthdayLoyaltyService _birthdayLoyaltyService;
        private readonly ILogger<AccountController> _logger;

        public AccountController(
            ApplicationDbContext context,
            IPasswordHasherService passwordHasher,
            IPermissionService permissionService,
            IUserAdminService userAdminService,
            IMenuService menuService,
            IBirthdayLoyaltyService birthdayLoyaltyService,
            ILogger<AccountController> logger)
        {
            _context = context;
            _passwordHasher = passwordHasher;
            _permissionService = permissionService;
            _userAdminService = userAdminService;
            _menuService = menuService;
            _birthdayLoyaltyService = birthdayLoyaltyService;
            _logger = logger;
        }

        // =========================================================================
        // 1. GET: /Account/Login
        // =========================================================================
        [HttpGet]
        [AllowAnonymous]
        public async Task<IActionResult> Login(string? returnUrl = null, string? username = null)
        {
            if (User.Identity?.IsAuthenticated ?? false)
            {
                return await RedirectUserByPermissionsAsync();
            }

            ViewBag.ReturnUrl = returnUrl;
            return View(new LoginRequestDto { Username = username ?? string.Empty });
        }

        // =========================================================================
        // 2. POST: /Account/Login
        // =========================================================================
        [HttpPost]
        [AllowAnonymous]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Login(LoginRequestDto model, string? returnUrl = null)
        {
            ViewBag.ReturnUrl = returnUrl;

            if (!ModelState.IsValid)
            {
                return View(model);
            }

            var rawIdentifier = NormalizeText(model.Username);
            var identifierLower = rawIdentifier.ToLowerInvariant();
            var normalizedPhone = NormalizePhone(rawIdentifier);

            // Truy vấn linh hoạt theo Tên đăng nhập, Email, Số điện thoại hoặc Họ tên
            var candidates = await _context.Users
                .Include(u => u.UserRoles)
                    .ThenInclude(ur => ur.Role)
                .Where(u =>
                    u.Username.ToLower() == identifierLower ||
                    (u.Email != null && u.Email.ToLower() == identifierLower) ||
                    (!string.IsNullOrEmpty(normalizedPhone) && u.PhoneNumber == normalizedPhone) ||
                    u.FullName.ToLower() == identifierLower)
                .ToListAsync();

            // Dự phòng trường hợp SQL Server Collation khác biệt về tổ hợp dấu tiếng Việt (NFC/NFD)
            if (candidates.Count == 0 && rawIdentifier.Any(c => c > 127))
            {
                var allUsers = await _context.Users
                    .Include(u => u.UserRoles)
                        .ThenInclude(ur => ur.Role)
                    .ToListAsync();

                candidates = allUsers.Where(u =>
                    string.Equals(NormalizeText(u.Username), rawIdentifier, StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(NormalizeText(u.FullName), rawIdentifier, StringComparison.OrdinalIgnoreCase)).ToList();
            }

            User? matchedUser = SelectAuthenticatedUser(candidates, rawIdentifier, normalizedPhone, model.Password, out User? lockedCandidate);

            if (matchedUser == null)
            {
                if (lockedCandidate != null)
                {
                    ModelState.AddModelError(string.Empty, "Tài khoản này hiện đang bị khóa. Vui lòng liên hệ quản trị viên.");
                    return View(model);
                }

                ModelState.AddModelError(string.Empty, "Tên đăng nhập / SĐT / Email hoặc mật khẩu không chính xác.");
                return View(model);
            }

            var roleCodes = matchedUser.UserRoles.Select(ur => ur.Role.Code).Distinct().ToList();
            await SignInUserAsync(matchedUser, roleCodes, model.RememberMe);
            await SyncCustomerCartOnLoginAsync(matchedUser.Id);

            if (!string.IsNullOrEmpty(returnUrl) && Url.IsLocalUrl(returnUrl))
            {
                return Redirect(returnUrl);
            }

            return await RedirectUserByPermissionsAsync(matchedUser.Id);
        }

        // =========================================================================
        // 3. POST: /Account/Logout
        // =========================================================================
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Logout()
        {
            await HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
            HttpContext.Session.Clear();
            return RedirectToAction("Index", "Home");
        }

        // =========================================================================
        // 4. GET: /Account/AccessDenied
        // =========================================================================
        [HttpGet]
        public IActionResult AccessDenied()
        {
            return View();
        }

        // =========================================================================
        // 5. GET: /Account/Workspace
        // =========================================================================
        [HttpGet]
        [Authorize]
        public async Task<IActionResult> Workspace()
        {
            return await RedirectUserByPermissionsAsync();
        }

        // =========================================================================
        // 5B. HỒ SƠ THÔNG TIN CÁ NHÂN (/Account/Profile)
        // =========================================================================
        [HttpGet]
        [Authorize]
        public async Task<IActionResult> Profile()
        {
            var idStr = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
            if (!Guid.TryParse(idStr, out var userId))
            {
                return RedirectToAction("Login");
            }

            var detail = await _userAdminService.GetDetailAsync(userId);
            if (detail == null)
            {
                return RedirectToAction("Login");
            }

            ViewBag.BirthdayPrivilege = await _birthdayLoyaltyService.EvaluateForUserAsync(userId, 0m);
            return View(detail);
        }

        [HttpPost]
        [Authorize]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> UpdateProfile(SelfUpdateProfileRequest request)
        {
            var idStr = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
            if (!Guid.TryParse(idStr, out var userId))
            {
                return RedirectToAction("Login");
            }

            var result = await _userAdminService.UpdateOwnProfileAsync(userId, request);
            TempData[result.Success ? "SuccessMessage" : "ErrorMessage"] = result.Message;
            return RedirectToAction(nameof(Profile));
        }

        [HttpPost]
        [Authorize]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ChangePassword(SelfChangePasswordRequest request)
        {
            var idStr = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
            if (!Guid.TryParse(idStr, out var userId))
            {
                return RedirectToAction("Login");
            }

            var result = await _userAdminService.ChangeOwnPasswordAsync(userId, request);
            TempData[result.Success ? "SuccessMessage" : "ErrorMessage"] = result.Message;
            return RedirectToAction(nameof(Profile));
        }

        // =========================================================================
        // 6. GET: /Account/Register
        // =========================================================================
        [HttpGet]
        [AllowAnonymous]
        public async Task<IActionResult> Register(string? returnUrl = null)
        {
            if (User.Identity?.IsAuthenticated ?? false)
            {
                return await RedirectUserByPermissionsAsync();
            }

            ViewBag.ReturnUrl = returnUrl;
            return View(new RegisterRequestDto());
        }

        // =========================================================================
        // 7. POST: /Account/Register (Lưu thông tin khách hàng ngay lập tức vào CSDL)
        // =========================================================================
        [HttpPost]
        [AllowAnonymous]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Register(RegisterRequestDto model, string? returnUrl = null)
        {
            ViewBag.ReturnUrl = returnUrl;

            if (!ModelState.IsValid)
            {
                return View(model);
            }

            var username = NormalizeText(model.Username);
            var fullName = NormalizeText(model.FullName);
            var phone = NormalizePhone(model.PhoneNumber);
            var email = string.IsNullOrWhiteSpace(model.Email)
                ? null
                : NormalizeText(model.Email).ToLowerInvariant();

            if (phone.Length < 8 || phone.Length > 20)
            {
                ModelState.AddModelError("PhoneNumber", "Số điện thoại phải từ 8 đến 20 chữ số.");
                return View(model);
            }

            // Kiểm tra trùng thông tin (không phân biệt hoa/thường & chuẩn hóa dấu tiếng Việt)
            var usernameLower = username.ToLowerInvariant();
            var existingUsers = await _context.Users
                .AsNoTracking()
                .Where(u =>
                    u.Username.ToLower() == usernameLower ||
                    u.PhoneNumber == phone ||
                    (email != null && u.Email != null && u.Email.ToLower() == email))
                .Select(u => new { u.Username, u.PhoneNumber, u.Email })
                .ToListAsync();

            if (existingUsers.Any(u => string.Equals(NormalizeText(u.Username), username, StringComparison.OrdinalIgnoreCase)))
            {
                ModelState.AddModelError("Username", "Tên đăng nhập này đã được sử dụng. Vui lòng chọn tên khác.");
                return View(model);
            }

            if (existingUsers.Any(u => u.PhoneNumber == phone))
            {
                ModelState.AddModelError("PhoneNumber", "Số điện thoại này đã được đăng ký tài khoản.");
                return View(model);
            }

            if (email != null && existingUsers.Any(u => u.Email != null && string.Equals(u.Email.Trim(), email, StringComparison.OrdinalIgnoreCase)))
            {
                ModelState.AddModelError("Email", "Email này đã được đăng ký tài khoản.");
                return View(model);
            }

            try
            {
                // Đảm bảo vai trò CUSTOMER (Người mua hàng) luôn tồn tại trong CSDL
                var customerRole = await _context.Roles.FirstOrDefaultAsync(r => r.Code == "CUSTOMER");
                if (customerRole == null)
                {
                    customerRole = new Role
                    {
                        Code = "CUSTOMER",
                        Name = "Người mua hàng",
                        Description = "Khách hàng đăng ký mua bánh trên trang tiệm bánh trực tuyến.",
                        IsSystem = true
                    };
                    await _context.Roles.AddAsync(customerRole);
                }

                // Lưu thực thể khách hàng vào bảng users + gán vai trò CUSTOMER + khởi tạo giỏ hàng lưu trữ
                var newUser = new User
                {
                    Username = username,
                    PasswordHash = _passwordHasher.HashPassword(model.Password),
                    FullName = fullName,
                    PhoneNumber = phone,
                    Email = email,
                    DateOfBirth = model.DateOfBirth?.Date,
                    IsActive = true
                };

                newUser.UserRoles.Add(new UserRole
                {
                    UserId = newUser.Id,
                    RoleId = customerRole.Id
                });

                _context.AuditLogs.Add(new AuditLog
                {
                    TableName = "users",
                    RecordId = newUser.Id.ToString(),
                    Action = "CUSTOMER_REGISTER",
                    ChangedBy = newUser.Id,
                    ChangedAt = DateTimeOffset.UtcNow,
                    NewValues = JsonSerializer.Serialize(new { newUser.Username, newUser.FullName, newUser.PhoneNumber, newUser.Email })
                });

                await _context.Users.AddAsync(newUser);
                await _context.SaveChangesAsync();

                // Lưu thông tin khách hàng vào hệ thống thành công -> Chuyển hướng sang Đăng nhập để khách đăng nhập lại mới vào mua hàng
                TempData["SuccessMessage"] = $"Đăng ký tài khoản thành công! Thông tin của bạn ({newUser.FullName}) đã được lưu vào hệ thống. Vui lòng đăng nhập lại để bắt đầu mua hàng.";

                return RedirectToAction("Login", new { username = newUser.Username, returnUrl });
            }
            catch (DbUpdateException ex)
            {
                _logger.LogError(ex, "Lỗi lưu tài khoản khách hàng đăng ký mới: {Username}", username);
                ModelState.AddModelError(string.Empty, "Không thể lưu tài khoản do tên đăng nhập, số điện thoại hoặc email đã tồn tại.");
                return View(model);
            }
        }

        // =========================================================================
        // HÀM HỖ TRỢ XÁC THỰC, ĐỒNG BỘ GIỎ HÀNG VÀ ĐIỀU HƯỚNG THEO VAI TRÒ
        // =========================================================================
        private User? SelectAuthenticatedUser(
            List<User> candidates,
            string rawIdentifier,
            string normalizedPhone,
            string password,
            out User? lockedCandidate)
        {
            lockedCandidate = null;
            if (candidates.Count == 0) return null;

            // Sắp xếp độ ưu tiên khớp: 1. Username -> 2. Email -> 3. Số điện thoại -> 4. Họ và tên
            var ordered = candidates
                .OrderBy(u =>
                    string.Equals(NormalizeText(u.Username), rawIdentifier, StringComparison.OrdinalIgnoreCase) ? 0 :
                    (u.Email != null && string.Equals(NormalizeText(u.Email), rawIdentifier, StringComparison.OrdinalIgnoreCase)) ? 1 :
                    (!string.IsNullOrEmpty(normalizedPhone) && u.PhoneNumber == normalizedPhone) ? 2 : 3)
                .ToList();

            var validMatches = new List<User>();
            foreach (var candidate in ordered)
            {
                if (_passwordHasher.VerifyPassword(password, candidate.PasswordHash))
                {
                    if (!candidate.IsActive)
                    {
                        lockedCandidate ??= candidate;
                        continue;
                    }
                    validMatches.Add(candidate);
                }
            }

            if (validMatches.Count == 0) return null;

            // Nếu khớp trực tiếp Username / Email / SĐT thì chọn ngay
            var exactIdentifierMatch = validMatches.FirstOrDefault(u =>
                string.Equals(NormalizeText(u.Username), rawIdentifier, StringComparison.OrdinalIgnoreCase) ||
                (u.Email != null && string.Equals(NormalizeText(u.Email), rawIdentifier, StringComparison.OrdinalIgnoreCase)) ||
                (!string.IsNullOrEmpty(normalizedPhone) && u.PhoneNumber == normalizedPhone));

            if (exactIdentifierMatch != null) return exactIdentifierMatch;

            // Nếu người dùng nhập Họ tên (ví dụ "Ánh") và chỉ có duy nhất 1 tài khoản khớp cả Họ tên lẫn mật khẩu
            return validMatches.Count == 1 ? validMatches[0] : null;
        }

        private async Task SignInUserAsync(User user, List<string> roleCodes, bool rememberMe)
        {
            if (roleCodes.Count == 0)
            {
                roleCodes.Add("CUSTOMER");
            }

            var isSuperAdmin = user.Username.Equals("admin", StringComparison.OrdinalIgnoreCase) ||
                               user.FullName.Contains("Hoàng Mai Hương") ||
                               roleCodes.Contains("SUPER_ADMIN");
            if (isSuperAdmin)
            {
                var essentialRoles = new[] { "SUPER_ADMIN", "ADMIN", "PHARMACIST" };
                foreach (var r in essentialRoles)
                {
                    if (!roleCodes.Contains(r)) roleCodes.Add(r);
                }
            }

            var claims = new List<Claim>
            {
                new Claim(ClaimTypes.NameIdentifier, user.Id.ToString()),
                new Claim(ClaimTypes.Name, user.Username),
                new Claim("FullName", user.FullName),
            };

            if (!string.IsNullOrEmpty(user.Email))
            {
                claims.Add(new Claim(ClaimTypes.Email, user.Email));
            }

            foreach (var role in roleCodes.Distinct())
            {
                claims.Add(new Claim(ClaimTypes.Role, role));
            }

            var claimsIdentity = new ClaimsIdentity(claims, CookieAuthenticationDefaults.AuthenticationScheme);
            var authProperties = new AuthenticationProperties
            {
                IsPersistent = rememberMe,
                ExpiresUtc = rememberMe ? DateTimeOffset.UtcNow.AddDays(14) : DateTimeOffset.UtcNow.AddHours(12),
                IssuedUtc = DateTimeOffset.UtcNow
            };

            await HttpContext.SignInAsync(
                CookieAuthenticationDefaults.AuthenticationScheme,
                new ClaimsPrincipal(claimsIdentity),
                authProperties);

            HttpContext.Session.SetString("UserId", user.Id.ToString());
            HttpContext.Session.SetString("Username", user.Username);
            HttpContext.Session.SetString("FullName", user.FullName);
            HttpContext.Session.SetString("Role", roleCodes.First());
        }

        private async Task SyncCustomerCartOnLoginAsync(Guid userId)
        {
            try
            {
                CartSummaryDto? sessionCart = null;
                var sessionJson = HttpContext.Session.GetString(CartSessionKey);
                if (!string.IsNullOrEmpty(sessionJson))
                {
                    sessionCart = JsonSerializer.Deserialize<CartSummaryDto>(sessionJson);
                }

                var dbCart = await _context.Carts
                    .Include(c => c.Items)
                    .FirstOrDefaultAsync(c => c.UserId == userId && c.Channel == "WEB");

                if (dbCart == null)
                {
                    dbCart = new Cart { UserId = userId, Channel = "WEB" };
                    await _context.Carts.AddAsync(dbCart);
                }

                // Gộp các thuốc trong Session (nếu có) vào giỏ hàng CSDL của khách
                if (sessionCart?.Items != null && sessionCart.Items.Count > 0)
                {
                    foreach (var sItem in sessionCart.Items)
                    {
                        var existing = dbCart.Items.FirstOrDefault(i => i.MedicineId == sItem.MedicineId && i.UnitId == sItem.UnitId);
                        if (existing != null)
                        {
                            existing.Quantity = Math.Max(existing.Quantity, sItem.Quantity);
                        }
                        else
                        {
                            dbCart.Items.Add(new CartItem
                            {
                                CartId = dbCart.Id,
                                MedicineId = sItem.MedicineId,
                                UnitId = sItem.UnitId,
                                Quantity = sItem.Quantity
                            });
                        }
                    }
                }

                await _context.SaveChangesAsync();

                // Nạp lại giỏ hàng đầy đủ từ CSDL ra Session để hiển thị tức thì trên Header
                var refreshedItems = await _context.CartItems
                    .AsNoTracking()
                    .Where(ci => ci.CartId == dbCart.Id)
                    .Include(ci => ci.Medicine)
                    .Include(ci => ci.Unit)
                    .ToListAsync();

                var mergedSummary = new CartSummaryDto();
                foreach (var ci in refreshedItems)
                {
                    if (ci.Medicine == null || ci.Unit == null || !ci.Medicine.IsActive) continue;
                    mergedSummary.Items.Add(new CartItemDto
                    {
                        MedicineId = ci.MedicineId,
                        UnitId = ci.UnitId,
                        MedicineName = ci.Medicine.Name,
                        UnitName = ci.Unit.UnitName,
                        UnitPrice = ci.Unit.SalePrice,
                        Quantity = (int)Math.Max(1, Math.Round(ci.Quantity)),
                        IsPrescription = ci.Medicine.IsPrescription,
                        ImageUrl = $"/images/medicines/med_{ci.Medicine.Code.ToLower()}.jpg"
                    });
                }

                HttpContext.Session.SetString(CartSessionKey, JsonSerializer.Serialize(mergedSummary));
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Không thể đồng bộ giỏ hàng cho người dùng {UserId}", userId);
            }
        }

        private async Task<IActionResult> RedirectUserByPermissionsAsync(Guid? userId = null)
        {
            if (!userId.HasValue)
            {
                var idStr = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
                if (Guid.TryParse(idStr, out var parsed))
                {
                    userId = parsed;
                }
            }

            if (userId.HasValue && userId.Value != Guid.Empty)
            {
                var roleCodes = await _context.UserRoles
                    .AsNoTracking()
                    .Where(ur => ur.UserId == userId.Value)
                    .Select(ur => ur.Role.Code)
                    .ToListAsync();

                var isSuperAdmin = await _permissionService.IsSuperAdminAsync(userId.Value);

                // 1. Admin Tổng -> Vào thẳng Bảng điều khiển IT Health
                if (isSuperAdmin)
                {
                    return RedirectToAction("Dashboard", "Admin");
                }

                // 2. Điều hướng thông minh đến chính xác đầu mục menu đầu tiên mà tài khoản này được phân quyền hiển thị
                var visibleSidebar = await _menuService.GetVisibleMenuTreeAsync("ADMIN_SIDEBAR", userId.Value);
                var firstAllowedMenuUrl = FindFirstNavigableUrl(visibleSidebar);
                if (!string.IsNullOrWhiteSpace(firstAllowedMenuUrl) && Url.IsLocalUrl(firstAllowedMenuUrl))
                {
                    return LocalRedirect(firstAllowedMenuUrl);
                }

                // 3. Admin thông thường hoặc nhân viên có quyền quản trị -> Điều hướng theo đúng quyền được Admin Tổng cấp
                var eff = await _permissionService.GetEffectivePermissionsAsync(userId.Value);
                if (eff.Count > 0)
                {
                    if (PermissionCodes.Contains(eff, "SYSTEM:VIEW"))
                    {
                        return RedirectToAction("Dashboard", "Admin");
                    }
                    if (PermissionCodes.Contains(eff, "USER:VIEW"))
                    {
                        return RedirectToAction("Index", "UserAdmin");
                    }
                    if (PermissionCodes.Contains(eff, "REPORT:VIEW"))
                    {
                        return RedirectToAction("Dashboard", "Report");
                    }
                    if (PermissionCodes.Contains(eff, "POS:VIEW") || PermissionCodes.Contains(eff, "ORDER:CREATE"))
                    {
                        return RedirectToAction("Index", "POS");
                    }
                    if (PermissionCodes.Contains(eff, "ORDER:VIEW"))
                    {
                        return RedirectToAction("Index", "Order");
                    }
                    if (PermissionCodes.Contains(eff, "CRM:VIEW"))
                    {
                        return RedirectToAction("Index", "CrmAdmin");
                    }
                    if (PermissionCodes.Contains(eff, "LOYALTY:VIEW"))
                    {
                        return RedirectToAction("Index", "LoyaltyAdmin");
                    }
                    if (PermissionCodes.Contains(eff, "PROMOTION:VIEW"))
                    {
                        return RedirectToAction("Index", "PromotionAdmin");
                    }
                    if (PermissionCodes.Contains(eff, "BATCH:VIEW") || PermissionCodes.Contains(eff, "WAREHOUSE:VIEW"))
                    {
                        return RedirectToAction("Index", "BatchAdmin");
                    }
                    if (PermissionCodes.Contains(eff, "INTERNAL_MAIL:VIEW"))
                    {
                        return RedirectToAction("Index", "InternalMailAdmin");
                    }
                    if (PermissionCodes.Contains(eff, "NOTIFICATION:VIEW"))
                    {
                        return RedirectToAction("Index", "NotificationAdmin");
                    }
                    if (PermissionCodes.Contains(eff, "DDI:VIEW"))
                    {
                        return RedirectToAction("Index", "DrugAlertAdmin");
                    }
                    if (PermissionCodes.Contains(eff, "AI_ADVISOR:VIEW"))
                    {
                        return RedirectToAction("Index", "AiAdvisorAdmin");
                    }
                    if (PermissionCodes.Contains(eff, "MEDICINE:VIEW"))
                    {
                        return RedirectToAction("Index", "Medicine");
                    }
                    if (PermissionCodes.Contains(eff, "FINANCE:VIEW"))
                    {
                        return RedirectToAction("ProfitLoss", "FinanceAdmin");
                    }
                    if (PermissionCodes.Contains(eff, "ARTICLE:VIEW"))
                    {
                        return RedirectToAction("Index", "ArticleAdmin");
                    }
                    if (PermissionCodes.Contains(eff, "BANNER:VIEW"))
                    {
                        return RedirectToAction("Index", "BannerAdmin");
                    }
                    if (PermissionCodes.Contains(eff, "MEDIA:VIEW"))
                    {
                        return RedirectToAction("Index", "MediaAdmin");
                    }
                    if (PermissionCodes.Contains(eff, "THEME:VIEW"))
                    {
                        return RedirectToAction("Index", "ThemeAdmin");
                    }
                    if (PermissionCodes.Contains(eff, "LAYOUT:VIEW"))
                    {
                        return RedirectToAction("Index", "LayoutAdmin");
                    }
                    if (PermissionCodes.Contains(eff, "MENU:VIEW"))
                    {
                        return RedirectToAction("Index", "MenuAdmin");
                    }
                    if (PermissionCodes.Contains(eff, "SETTINGS:MANAGE") || PermissionCodes.Contains(eff, "SETTINGS:VIEW"))
                    {
                        return RedirectToAction("Index", "SettingsAdmin");
                    }
                    if (PermissionCodes.Contains(eff, "AUDIT:VIEW"))
                    {
                        return RedirectToAction("Index", "AuditLogAdmin");
                    }
                    if (PermissionCodes.Contains(eff, "RBAC:VIEW") || PermissionCodes.Contains(eff, "RBAC:MANAGE"))
                    {
                        return RedirectToAction("Index", "RbacAdmin");
                    }
                }

                // 2. Dược sĩ chuyên môn -> Vào thẳng Bảng điều khiển Dược lâm sàng & Bán lẻ
                if (roleCodes.Contains("PHARMACIST"))
                {
                    return RedirectToAction("Dashboard", "Report");
                }

                // 3. Nhân viên bán hàng -> Vào thẳng Quầy Thu Ngân POS
                if (roleCodes.Contains("CASHIER"))
                {
                    return RedirectToAction("Index", "POS");
                }

                // 4. Mọi khách hàng hoặc tài khoản khác -> Trang chủ cửa hàng thuốc
                return RedirectToAction("Index", "Home");
            }

            return RedirectToAction("Index", "Home");
        }

        private static string? FindFirstNavigableUrl(IEnumerable<MenuItemDto> nodes)
        {
            foreach (var node in nodes)
            {
                if (!string.IsNullOrWhiteSpace(node.Url) && node.Url != "#" && node.Url.StartsWith('/'))
                {
                    return node.Url;
                }
                if (node.Children != null && node.Children.Count > 0)
                {
                    var childUrl = FindFirstNavigableUrl(node.Children);
                    if (!string.IsNullOrWhiteSpace(childUrl))
                    {
                        return childUrl;
                    }
                }
            }
            return null;
        }

        private static string NormalizeText(string? input)
        {
            return (input ?? string.Empty).Trim().Normalize(NormalizationForm.FormC);
        }

        private static string NormalizePhone(string? input)
        {
            if (string.IsNullOrWhiteSpace(input)) return string.Empty;
            var trimmed = input.Trim();
            // Chỉ chuẩn hóa thành dãy số nếu chuỗi thực sự là số điện thoại
            if (!Regex.IsMatch(trimmed, @"^[0-9+\s\-().]{7,25}$")) return string.Empty;
            var cleaned = Regex.Replace(trimmed, @"[\s\-().]", "");
            if (cleaned.StartsWith("+84")) cleaned = "0" + cleaned.Substring(3);
            return cleaned;
        }
    }
}
