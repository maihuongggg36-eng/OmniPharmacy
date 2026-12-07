using System;
using System.Collections.Generic;
using System.Linq;
using System.Net.Mail;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using OmniPharmacy.Application.DTOs;
using OmniPharmacy.Application.Interfaces;
using OmniPharmacy.Application.Security;
using OmniPharmacy.Domain.Entities;
using OmniPharmacy.Infrastructure.Data;

namespace OmniPharmacy.Infrastructure.Services
{
    public class UserAdminService : IUserAdminService
    {
        private const string AdminRoleCode = "ADMIN";
        private const int MinPasswordLength = 6;

        private static readonly Regex UsernameRegex = new(@"^[\p{L}\p{N}._-]{2,50}$", RegexOptions.Compiled);
        private static readonly Regex PhoneRegex = new(@"^[0-9+\s\-().]{8,20}$", RegexOptions.Compiled);

        private readonly ApplicationDbContext _context;
        private readonly IPasswordHasherService _passwordHasher;
        private readonly IPermissionService _permissionService;
        private readonly IMenuService _menuService;
        private readonly ILogger<UserAdminService> _logger;

        public UserAdminService(
            ApplicationDbContext context,
            IPasswordHasherService passwordHasher,
            IPermissionService permissionService,
            IMenuService menuService,
            ILogger<UserAdminService> logger)
        {
            _context = context;
            _passwordHasher = passwordHasher;
            _permissionService = permissionService;
            _menuService = menuService;
            _logger = logger;
        }

        // =========================================================================
        // 1. DANH SÁCH / TÌM KIẾM
        // =========================================================================
        public async Task<PagedResult<UserListItemDto>> SearchAsync(string? keyword, string? roleCode, bool? isActive, int page, int pageSize, string? accountGroup = null)
        {
            page = Math.Max(1, page);
            pageSize = Math.Clamp(pageSize, 5, 100);

            var query = _context.Users.AsNoTracking().AsQueryable();

            if (!string.IsNullOrWhiteSpace(keyword))
            {
                var kw = keyword.Trim().ToLower();
                query = query.Where(u =>
                    u.Username.ToLower().Contains(kw) ||
                    u.FullName.ToLower().Contains(kw) ||
                    u.PhoneNumber.Contains(kw) ||
                    (u.Email != null && u.Email.ToLower().Contains(kw)));
            }

            if (!string.IsNullOrWhiteSpace(roleCode))
            {
                query = query.Where(u => u.UserRoles.Any(ur => ur.Role.Code == roleCode));
            }

            if (isActive.HasValue)
            {
                query = query.Where(u => u.IsActive == isActive.Value);
            }

            // Tách riêng nhóm Quản trị viên (ADMIN) và Khách hàng (CUSTOMER)
            if (string.Equals(accountGroup, "ADMIN", StringComparison.OrdinalIgnoreCase))
            {
                query = query.Where(u => u.UserRoles.Any(ur => ur.Role.Code != "CUSTOMER"));
            }
            else if (string.Equals(accountGroup, "CUSTOMER", StringComparison.OrdinalIgnoreCase))
            {
                query = query.Where(u => u.UserRoles.All(ur => ur.Role.Code == "CUSTOMER") || !u.UserRoles.Any());
            }

            var total = await query.CountAsync();

            var items = await query
                .OrderByDescending(u => u.CreatedAt)
                .ThenBy(u => u.Username)
                .Skip((page - 1) * pageSize)
                .Take(pageSize)
                .Select(u => new UserListItemDto
                {
                    Id = u.Id,
                    Username = u.Username,
                    FullName = u.FullName,
                    Email = u.Email,
                    PhoneNumber = u.PhoneNumber,
                    PharmacistLicenseNo = u.PharmacistLicenseNo,
                    IsActive = u.IsActive,
                    CreatedAt = u.CreatedAt,
                    RoleIds = u.UserRoles.Select(ur => ur.RoleId).ToList(),
                    RoleCodes = u.UserRoles.Select(ur => ur.Role.Code).ToList(),
                    RoleNames = u.UserRoles.Select(ur => ur.Role.Name).ToList()
                })
                .ToListAsync();

            return new PagedResult<UserListItemDto>
            {
                Items = items,
                Page = page,
                PageSize = pageSize,
                TotalItems = total
            };
        }

        // =========================================================================
        // 1B. XEM HỒ SƠ CHI TIẾT TỪNG CÁ NHÂN USER
        // =========================================================================
        public async Task<UserDetailDto?> GetDetailAsync(Guid userId)
        {
            if (userId == Guid.Empty) return null;

            var user = await _context.Users
                .AsNoTracking()
                .Include(u => u.UserRoles).ThenInclude(ur => ur.Role)
                .Include(u => u.UserPermissions).ThenInclude(up => up.Permission)
                .FirstOrDefaultAsync(u => u.Id == userId);

            if (user == null) return null;

            var effectiveSet = await _permissionService.GetEffectivePermissionsAsync(user.Id);
            var canonicalPerms = effectiveSet
                .Where(k => k.Contains(':'))
                .OrderBy(k => k)
                .ToList();

            var customerOrders = await _context.Orders.AsNoTracking().CountAsync(o => o.CustomerId == user.Id);
            var createdOrders = await _context.Orders.AsNoTracking().CountAsync(o => o.CreatorId == user.Id);
            var createdReceipts = await _context.WarehouseReceipts.AsNoTracking().CountAsync(r => r.CreatedBy == user.Id);

            var idStr = user.Id.ToString();
            var recentAudits = await _context.AuditLogs
                .AsNoTracking()
                .Where(a => a.RecordId == idStr || a.ChangedBy == user.Id)
                .OrderByDescending(a => a.ChangedAt)
                .Take(6)
                .Select(a => new SystemAuditEntryDto
                {
                    ChangedAt = a.ChangedAt,
                    Action = a.Action,
                    TableName = a.TableName,
                    ActorName = a.User != null ? a.User.FullName : "Hệ thống"
                })
                .ToListAsync();

            return new UserDetailDto
            {
                Id = user.Id,
                Username = user.Username,
                FullName = user.FullName,
                Email = user.Email,
                PhoneNumber = user.PhoneNumber,
                PharmacistLicenseNo = user.PharmacistLicenseNo,
                DateOfBirth = user.DateOfBirth,
                BirthdayRewardClaimedYear = user.BirthdayRewardClaimedYear,
                BirthdayRewardClaimedAt = user.BirthdayRewardClaimedAt,
                LoyaltyTierOverride = user.LoyaltyTierOverride,
                IsActive = user.IsActive,
                CreatedAt = user.CreatedAt,
                UpdatedAt = user.UpdatedAt,
                Roles = user.UserRoles
                    .OrderBy(ur => ur.Role.Name)
                    .Select(ur => new UserRoleDetailItemDto
                    {
                        RoleId = ur.RoleId,
                        Code = ur.Role.Code,
                        Name = ur.Role.Name,
                        Description = ur.Role.Description
                    })
                    .ToList(),
                Overrides = user.UserPermissions
                    .OrderBy(up => up.Permission.ModuleGroup)
                    .ThenBy(up => up.Permission.Code)
                    .Select(up => new UserPermissionOverrideItemDto
                    {
                        Code = up.Permission.Code,
                        Name = up.Permission.Description ?? up.Permission.Code,
                        ModuleGroup = up.Permission.ModuleGroup,
                        IsGranted = up.IsGranted,
                        AssignedAt = up.AssignedAt
                    })
                    .ToList(),
                EffectivePermissions = canonicalPerms,
                EffectivePermissionCount = canonicalPerms.Count,
                CustomerOrderCount = customerOrders,
                CreatedOrderCount = createdOrders,
                WarehouseReceiptCount = createdReceipts,
                RecentAudits = recentAudits
            };
        }

        // =========================================================================
        // 1C. LẤY & LƯU PHÂN QUYỀN TRỰC TIẾP CHO TÀI KHOẢN (ADMIN / USER)
        // =========================================================================
        public async Task<UserPermissionSummaryDto?> GetUserPermissionsAsync(Guid userId)
        {
            if (userId == Guid.Empty) return null;

            var user = await _context.Users
                .Include(u => u.UserRoles).ThenInclude(ur => ur.Role)
                .Include(u => u.UserPermissions).ThenInclude(up => up.Permission)
                .AsNoTracking()
                .FirstOrDefaultAsync(u => u.Id == userId);

            if (user == null) return null;

            var isSuperAdmin = await _permissionService.IsSuperAdminAsync(userId);
            var effectiveSet = await _permissionService.GetEffectivePermissionsAsync(userId);
            var allRoles = await _permissionService.GetAllRolesAsync();
            var allModules = await _permissionService.GetPermissionCatalogAsync();
            var adminMenuTree = await _menuService.GetMenuTreeAsync(MenuAdminService.AdminSidebarCode);

            var userMenuRules = await _context.UserMenuItems
                .AsNoTracking()
                .Where(um => um.UserId == userId)
                .ToListAsync();

            var hasCustomMenuAssignments = userMenuRules.Count > 0;
            List<Guid> allowedMenuItemIds;
            if (hasCustomMenuAssignments)
            {
                allowedMenuItemIds = userMenuRules.Where(um => um.IsAllowed).Select(um => um.MenuItemId).ToList();
            }
            else
            {
                var visibleTree = await _menuService.GetVisibleMenuTreeAsync(MenuAdminService.AdminSidebarCode, userId);
                allowedMenuItemIds = CollectNavigableMenuItemIds(visibleTree);
            }

            var roleIds = user.UserRoles.Select(ur => ur.RoleId).ToList();
            var roleNames = user.UserRoles.Select(ur => ur.Role.Name).ToList();
            var roleCodes = user.UserRoles.Select(ur => ur.Role.Code).ToList();

            var assignedModules = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var r in user.UserRoles.Select(ur => ur.Role))
            {
                var rPerms = await _context.RolePermissions
                    .Include(rp => rp.Permission)
                    .Where(rp => rp.RoleId == r.Id)
                    .Select(rp => rp.Permission.ModuleGroup)
                    .ToListAsync();
                foreach (var m in rPerms) assignedModules.Add(m);
            }
            foreach (var up in user.UserPermissions.Where(p => p.IsGranted))
            {
                if (up.Permission != null) assignedModules.Add(up.Permission.ModuleGroup);
            }

            return new UserPermissionSummaryDto
            {
                UserId = user.Id,
                Username = user.Username,
                FullName = user.FullName,
                IsSuperAdmin = isSuperAdmin,
                RoleIds = roleIds,
                RoleNames = roleNames,
                RoleCodes = roleCodes,
                AssignedModules = assignedModules.ToList(),
                EffectivePermissions = effectiveSet.ToList(),
                AllRoles = allRoles,
                AllModules = allModules,
                HasCustomMenuAssignments = hasCustomMenuAssignments,
                AllowedMenuItemIds = allowedMenuItemIds,
                AdminMenuTree = adminMenuTree
            };
        }

        private static List<Guid> CollectNavigableMenuItemIds(IEnumerable<MenuItemDto> nodes)
        {
            var ids = new List<Guid>();
            foreach (var node in nodes)
            {
                if (node.Url != "#")
                {
                    ids.Add(node.Id);
                }
                if (node.Children != null && node.Children.Count > 0)
                {
                    ids.AddRange(CollectNavigableMenuItemIds(node.Children));
                }
            }
            return ids;
        }

        public async Task<AdminOperationResult> SaveUserPermissionsAsync(SaveUserPermissionsRequest request, Guid actorId)
        {
            if (request == null || request.UserId == Guid.Empty)
                return AdminOperationResult.Fail("Dữ liệu không hợp lệ.");

            var user = await _context.Users
                .Include(u => u.UserRoles)
                .Include(u => u.UserPermissions)
                .FirstOrDefaultAsync(u => u.Id == request.UserId);

            if (user == null)
                return AdminOperationResult.Fail("Không tìm thấy người dùng.");

            // Không cho phép tài khoản khác hạ quyền Admin Tổng
            var isSuper = await _permissionService.IsSuperAdminAsync(user.Id);
            if (isSuper && actorId != user.Id)
            {
                return AdminOperationResult.Fail("Không thể chỉnh sửa quyền hạn của Admin Tổng tối cao.");
            }

            // 1. Cập nhật Roles
            if (request.RoleIds != null && request.RoleIds.Count > 0)
            {
                _context.UserRoles.RemoveRange(user.UserRoles);
                foreach (var rid in request.RoleIds.Distinct())
                {
                    user.UserRoles.Add(new UserRole { UserId = user.Id, RoleId = rid });
                }
            }

            // 2. Cập nhật phân quyền theo từng đầu mục Menu của Super Admin (ưu tiên chính xác từng đầu mục)
            if (request.AssignedMenuItemIds != null)
            {
                await ApplyMenuItemAndPermissionAssignmentsAsync(user, request.AssignedMenuItemIds, isCreate: false);
            }
            else if (request.AssignedModules != null)
            {
                _context.UserPermissions.RemoveRange(user.UserPermissions);

                var allDbPerms = await _context.Permissions.ToListAsync();

                // Các quyền thuộc phân hệ được Super Admin tích chọn -> CẤP QUYỀN (IsGranted = true)
                var grantedPerms = allDbPerms
                    .Where(p => request.AssignedModules.Contains(p.ModuleGroup, StringComparer.OrdinalIgnoreCase))
                    .ToList();

                foreach (var perm in grantedPerms)
                {
                    user.UserPermissions.Add(new UserPermission
                    {
                        UserId = user.Id,
                        PermissionId = perm.Id,
                        IsGranted = true,
                        AssignedAt = DateTimeOffset.UtcNow
                    });
                }

                // Các quyền KHÔNG thuộc phân hệ được chọn -> CHẶN TUYỆT ĐỐI (IsGranted = false)
                // Đảm bảo dù tài khoản có Role ADMIN hay gì, các phân hệ không được tích chọn đều bị ẩn khỏi menu 100%!
                var deniedPerms = allDbPerms
                    .Where(p => !request.AssignedModules.Contains(p.ModuleGroup, StringComparer.OrdinalIgnoreCase))
                    .ToList();

                foreach (var perm in deniedPerms)
                {
                    user.UserPermissions.Add(new UserPermission
                    {
                        UserId = user.Id,
                        PermissionId = perm.Id,
                        IsGranted = false,
                        AssignedAt = DateTimeOffset.UtcNow
                    });
                }
            }

            await _context.SaveChangesAsync();

            // Ghi audit log
            AddAudit("UPDATE_PERMISSIONS", user.Id, actorId, null, new
            {
                Roles = request.RoleIds,
                Modules = request.AssignedModules,
                MenuItems = request.AssignedMenuItemIds
            });
            await _context.SaveChangesAsync();

            return AdminOperationResult.Ok("Phân quyền hiển thị menu và quyền truy cập thành công!");
        }

        private async Task ApplyMenuItemAndPermissionAssignmentsAsync(User user, List<Guid> selectedMenuItemIds, bool isCreate)
        {
            var sidebarItems = await _context.MenuItems
                .AsNoTracking()
                .Where(mi => mi.Menu.Code == MenuAdminService.AdminSidebarCode && mi.IsActive)
                .ToListAsync();

            if (!isCreate)
            {
                var existingMenus = await _context.UserMenuItems
                    .Where(um => um.UserId == user.Id)
                    .ToListAsync();
                if (existingMenus.Count > 0)
                {
                    _context.UserMenuItems.RemoveRange(existingMenus);
                }
                _context.UserPermissions.RemoveRange(user.UserPermissions);
            }

            var selectedSet = (selectedMenuItemIds ?? new List<Guid>()).ToHashSet();

            // 1. Lưu quyền hiển thị từng đầu mục menu chính xác 100%
            foreach (var mi in sidebarItems)
            {
                user.UserMenuItems.Add(new UserMenuItem
                {
                    UserId = user.Id,
                    MenuItemId = mi.Id,
                    IsAllowed = selectedSet.Contains(mi.Id),
                    AssignedAt = DateTimeOffset.UtcNow
                });
            }

            // 2. Đồng bộ quyền truy cập Controller/API tương ứng với các đầu mục menu được chọn
            var selectedItems = sidebarItems
                .Where(mi => selectedSet.Contains(mi.Id) && mi.Url != "#")
                .ToList();

            var grantedModuleActions = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var grantedWholeModules = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            foreach (var item in selectedItems)
            {
                var req = MenuService.ResolveRequiredPermissionStatic(item.RequiredPermission, item.Url);
                if (string.IsNullOrWhiteSpace(req)) continue;

                var tokens = req.Split(new[] { ',', ';' }, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
                foreach (var token in tokens)
                {
                    var norm = PermissionCodes.Normalize(token);
                    if (norm.StartsWith("ROLE:")) continue;

                    var parts = norm.Split(':');
                    if (parts.Length == 2)
                    {
                        var mod = parts[0];
                        var act = parts[1];

                        if (mod == "DOCUMENT")
                        {
                            grantedModuleActions.Add($"{mod}:{act}");
                        }
                        else if (mod == "USER" && item.Url.Contains("/Customers", StringComparison.OrdinalIgnoreCase))
                        {
                            // Mục Khách Hàng (/UserAdmin/Customers) chỉ cấp USER:VIEW chứ không cấp quyền thêm/xóa Admin
                            grantedModuleActions.Add("USER:VIEW");
                        }
                        else
                        {
                            grantedWholeModules.Add(mod);
                        }
                    }
                    else if (!string.IsNullOrWhiteSpace(norm))
                    {
                        grantedWholeModules.Add(norm);
                    }
                }
            }

            // Quầy Thu Ngân (POS) sử dụng quyền ORDER:CREATE trên POSController
            if (grantedWholeModules.Contains("POS"))
            {
                grantedModuleActions.Add("ORDER:CREATE");
            }

            var allDbPerms = await _context.Permissions.ToListAsync();
            foreach (var perm in allDbPerms)
            {
                bool isPermGranted = grantedWholeModules.Contains(perm.ModuleGroup) ||
                                     PermissionCodes.KeysOf(perm.Code, perm.ModuleGroup, perm.Action)
                                         .Any(k => grantedModuleActions.Contains(k));

                user.UserPermissions.Add(new UserPermission
                {
                    UserId = user.Id,
                    PermissionId = perm.Id,
                    IsGranted = isPermGranted,
                    AssignedAt = DateTimeOffset.UtcNow
                });
            }
        }

        // =========================================================================
        // 2. CẤP TÀI KHOẢN MỚI
        // =========================================================================
        public async Task<AdminOperationResult> CreateAsync(CreateUserRequest request, Guid actorId)
        {
            if (request == null) return AdminOperationResult.Fail("Dữ liệu không hợp lệ.");

            var username = (request.Username ?? string.Empty).Trim();
            var fullName = (request.FullName ?? string.Empty).Trim();
            var phone = (request.PhoneNumber ?? string.Empty).Trim();
            var email = string.IsNullOrWhiteSpace(request.Email) ? null : request.Email.Trim();
            var license = string.IsNullOrWhiteSpace(request.PharmacistLicenseNo) ? null : request.PharmacistLicenseNo.Trim();

            var error = ValidateProfile(username, fullName, phone, email, license, requireUsername: true);
            if (error != null) return AdminOperationResult.Fail(error);

            var passwordError = ValidatePassword(request.Password);
            if (passwordError != null) return AdminOperationResult.Fail(passwordError);

            var roles = await ResolveRolesAsync(request.RoleIds);
            if (roles.Count == 0) return AdminOperationResult.Fail("Vui lòng chọn ít nhất một vai trò cho tài khoản.");

            var duplicate = await FindDuplicateAsync(null, username, phone, email);
            if (duplicate != null) return AdminOperationResult.Fail(duplicate);

            var user = new User
            {
                Username = username,
                PasswordHash = _passwordHasher.HashPassword(request.Password),
                FullName = fullName,
                PhoneNumber = phone,
                Email = email,
                PharmacistLicenseNo = license,
                IsActive = true
            };

            foreach (var role in roles)
            {
                user.UserRoles.Add(new UserRole { UserId = user.Id, RoleId = role.Id });
            }

            // Phân quyền đầu mục menu & phân hệ ngay khi tạo mới tài khoản
            if (request.AssignedMenuItemIds != null)
            {
                await ApplyMenuItemAndPermissionAssignmentsAsync(user, request.AssignedMenuItemIds, isCreate: true);
            }
            else if (request.AssignedModules != null && request.AssignedModules.Count > 0)
            {
                var allDbPerms = await _context.Permissions.ToListAsync();
                var grantedPerms = allDbPerms
                    .Where(p => request.AssignedModules.Contains(p.ModuleGroup, StringComparer.OrdinalIgnoreCase))
                    .ToList();

                foreach (var perm in grantedPerms)
                {
                    user.UserPermissions.Add(new UserPermission
                    {
                        UserId = user.Id,
                        PermissionId = perm.Id,
                        IsGranted = true,
                        AssignedAt = DateTimeOffset.UtcNow
                    });
                }

                var deniedPerms = allDbPerms
                    .Where(p => !request.AssignedModules.Contains(p.ModuleGroup, StringComparer.OrdinalIgnoreCase))
                    .ToList();

                foreach (var perm in deniedPerms)
                {
                    user.UserPermissions.Add(new UserPermission
                    {
                        UserId = user.Id,
                        PermissionId = perm.Id,
                        IsGranted = false,
                        AssignedAt = DateTimeOffset.UtcNow
                    });
                }
            }

            await _context.Users.AddAsync(user);
            AddAudit("USER_CREATE", user.Id, actorId, null,
                new { user.Username, user.FullName, Roles = roles.Select(r => r.Code) });

            return await SaveAsync(AdminOperationResult.Ok($"Đã cấp tài khoản '{username}' thành công.", user.Id));
        }

        // =========================================================================
        // 3. SỬA THÔNG TIN & VAI TRÒ
        // =========================================================================
        public async Task<AdminOperationResult> UpdateAsync(UpdateUserRequest request, Guid actorId)
        {
            if (request == null) return AdminOperationResult.Fail("Dữ liệu không hợp lệ.");

            var user = await _context.Users
                .Include(u => u.UserRoles).ThenInclude(ur => ur.Role)
                .Include(u => u.UserPermissions)
                .FirstOrDefaultAsync(u => u.Id == request.Id);
            if (user == null) return AdminOperationResult.Fail("Không tìm thấy tài khoản.");

            var targetUsername = string.IsNullOrWhiteSpace(request.Username) ? user.Username : request.Username.Trim();
            var usernameChanged = !string.Equals(targetUsername, user.Username, StringComparison.OrdinalIgnoreCase);

            var fullName = (request.FullName ?? string.Empty).Trim();
            var phone = (request.PhoneNumber ?? string.Empty).Trim();
            var email = string.IsNullOrWhiteSpace(request.Email) ? null : request.Email.Trim();
            var license = string.IsNullOrWhiteSpace(request.PharmacistLicenseNo) ? null : request.PharmacistLicenseNo.Trim();

            var error = ValidateProfile(targetUsername, fullName, phone, email, license, requireUsername: true);
            if (error != null) return AdminOperationResult.Fail(error);

            var newRoles = await ResolveRolesAsync(request.RoleIds);
            if (newRoles.Count == 0) return AdminOperationResult.Fail("Vui lòng chọn ít nhất một vai trò cho tài khoản.");

            var duplicate = await FindDuplicateAsync(user.Id, usernameChanged ? targetUsername : null, phone, email);
            if (duplicate != null) return AdminOperationResult.Fail(duplicate);

            var isTargetSuperAdmin = user.Username.Equals("admin", StringComparison.OrdinalIgnoreCase) ||
                                     user.FullName.Contains("Hoàng Mai Hương") ||
                                     user.UserRoles.Any(ur => ur.Role.Code == "SUPER_ADMIN");

            var wasAdmin = user.UserRoles.Any(ur => ur.Role.Code == AdminRoleCode || ur.Role.Code == "SUPER_ADMIN");
            var willBeAdmin = newRoles.Any(r => r.Code == AdminRoleCode || r.Code == "SUPER_ADMIN");
            if (wasAdmin && !willBeAdmin)
            {
                if (isTargetSuperAdmin)
                {
                    return AdminOperationResult.Fail("Tài khoản Hoàng Mai Hương là Admin tổng, không thể gỡ vai trò Quản trị viên.");
                }

                if (user.Id == actorId)
                {
                    return AdminOperationResult.Fail("Bạn không thể tự gỡ vai trò Quản trị viên của chính mình.");
                }

                if (await IsLastActiveAdminAsync(user.Id))
                {
                    return AdminOperationResult.Fail("Đây là Quản trị viên cuối cùng đang hoạt động, không thể gỡ vai trò Quản trị viên.");
                }
            }

            var oldRoleCodes = user.UserRoles.Select(ur => ur.Role.Code).OrderBy(c => c).ToList();

            user.Username = targetUsername;
            user.FullName = fullName;
            user.PhoneNumber = phone;
            user.Email = email;
            user.PharmacistLicenseNo = license;

            // Đồng bộ danh sách vai trò
            var newRoleIds = newRoles.Select(r => r.Id).ToHashSet();
            foreach (var ur in user.UserRoles.Where(ur => !newRoleIds.Contains(ur.RoleId)).ToList())
            {
                _context.UserRoles.Remove(ur);
            }

            var existingRoleIds = user.UserRoles.Select(ur => ur.RoleId).ToHashSet();
            foreach (var role in newRoles.Where(r => !existingRoleIds.Contains(r.Id)))
            {
                _context.UserRoles.Add(new UserRole { UserId = user.Id, RoleId = role.Id });
            }

            if (request.AssignedMenuItemIds != null && !isTargetSuperAdmin)
            {
                await ApplyMenuItemAndPermissionAssignmentsAsync(user, request.AssignedMenuItemIds, isCreate: false);
            }

            AddAudit("USER_UPDATE", user.Id, actorId,
                new { Roles = oldRoleCodes },
                new { user.FullName, Roles = newRoles.Select(r => r.Code).OrderBy(c => c) });

            return await SaveAsync(AdminOperationResult.Ok($"Đã cập nhật tài khoản '{user.Username}'.", user.Id));
        }

        // =========================================================================
        // 4. CẤP / ĐẶT LẠI MẬT KHẨU
        // =========================================================================
        public async Task<AdminOperationResult> ResetPasswordAsync(Guid userId, string newPassword, Guid actorId)
        {
            var passwordError = ValidatePassword(newPassword);
            if (passwordError != null) return AdminOperationResult.Fail(passwordError);

            var user = await _context.Users.FirstOrDefaultAsync(u => u.Id == userId);
            if (user == null) return AdminOperationResult.Fail("Không tìm thấy tài khoản.");

            user.PasswordHash = _passwordHasher.HashPassword(newPassword);

            // Không ghi mật khẩu vào nhật ký
            AddAudit("USER_RESET_PASSWORD", user.Id, actorId, null, new { user.Username });

            return await SaveAsync(AdminOperationResult.Ok($"Đã đặt lại mật khẩu cho '{user.Username}'.", user.Id));
        }

        // =========================================================================
        // 5. KHÓA / MỞ KHÓA
        // =========================================================================
        public async Task<AdminOperationResult> SetActiveAsync(Guid userId, bool isActive, Guid actorId)
        {
            var user = await _context.Users.FirstOrDefaultAsync(u => u.Id == userId);
            if (user == null) return AdminOperationResult.Fail("Không tìm thấy tài khoản.");

            if (!isActive)
            {
                if (user.Id == actorId)
                {
                    return AdminOperationResult.Fail("Bạn không thể tự khóa tài khoản của chính mình.");
                }

                var isTargetSuperAdmin = user.Username.Equals("admin", StringComparison.OrdinalIgnoreCase) ||
                                         user.FullName.Contains("Hoàng Mai Hương") ||
                                         user.UserRoles.Any(ur => ur.Role.Code == "SUPER_ADMIN");
                if (isTargetSuperAdmin)
                {
                    return AdminOperationResult.Fail("Tài khoản Hoàng Mai Hương là Admin tổng, không thể bị khóa.");
                }

                if (await IsLastActiveAdminAsync(user.Id))
                {
                    return AdminOperationResult.Fail("Đây là Quản trị viên cuối cùng đang hoạt động, không thể khóa.");
                }
            }

            user.IsActive = isActive;
            AddAudit(isActive ? "USER_UNLOCK" : "USER_LOCK", user.Id, actorId, null, new { user.Username, IsActive = isActive });

            return await SaveAsync(AdminOperationResult.Ok(
                isActive ? $"Đã mở khóa tài khoản '{user.Username}'." : $"Đã khóa tài khoản '{user.Username}'.", user.Id));
        }

        // =========================================================================
        // 6. XÓA TÀI KHOẢN (ADMIN TỔNG CÓ QUYỀN XÓA TÀI KHOẢN ADMIN KHÁC)
        // =========================================================================
        public async Task<AdminOperationResult> DeleteAsync(Guid userId, Guid actorId)
        {
            var user = await _context.Users
                .Include(u => u.UserRoles).ThenInclude(ur => ur.Role)
                .Include(u => u.UserPermissions)
                .FirstOrDefaultAsync(u => u.Id == userId);

            if (user == null) return AdminOperationResult.Fail("Không tìm thấy tài khoản cần xóa.");

            if (user.Id == actorId)
            {
                return AdminOperationResult.Fail("Bạn không thể tự xóa tài khoản của chính mình.");
            }

            // Bảo vệ an toàn tuyệt đối cho Admin tổng Hoàng Mai Hương
            var isTargetSuperAdmin = user.Username.Equals("admin", StringComparison.OrdinalIgnoreCase) ||
                                     user.FullName.Contains("Hoàng Mai Hương") ||
                                     user.UserRoles.Any(ur => ur.Role.Code == "SUPER_ADMIN");
            if (isTargetSuperAdmin)
            {
                return AdminOperationResult.Fail("Tài khoản Hoàng Mai Hương là Admin tổng, không thể bị xóa.");
            }

            var isAdminUser = user.UserRoles.Any(ur => ur.Role.Code == AdminRoleCode || ur.Role.Code == "SUPER_ADMIN");
            if (isAdminUser && !await _context.Users.AnyAsync(u => u.Id != user.Id && u.IsActive && u.UserRoles.Any(ur => ur.Role.Code == AdminRoleCode || ur.Role.Code == "SUPER_ADMIN")))
            {
                return AdminOperationResult.Fail("Không thể xóa Quản trị viên cuối cùng của hệ thống.");
            }

            var username = user.Username;
            var fullName = user.FullName;

            // 1. Dọn dẹp giỏ hàng của người dùng
            var carts = await _context.Carts
                .Include(c => c.Items)
                .Where(c => c.UserId == userId)
                .ToListAsync();
            if (carts.Count > 0)
            {
                foreach (var cart in carts)
                {
                    _context.CartItems.RemoveRange(cart.Items);
                }
                _context.Carts.RemoveRange(carts);
            }

            // 2. Gỡ liên kết khóa ngoại với các bảng chứng từ giao dịch để không vi phạm ràng buộc dữ liệu
            var customerOrders = await _context.Orders.Where(o => o.CustomerId == userId).ToListAsync();
            foreach (var o in customerOrders)
            {
                o.CustomerId = null;
            }

            var creatorOrders = await _context.Orders.Where(o => o.CreatorId == userId).ToListAsync();
            foreach (var o in creatorOrders)
            {
                o.CreatorId = actorId;
            }

            var receipts = await _context.WarehouseReceipts.Where(r => r.CreatedBy == userId).ToListAsync();
            foreach (var r in receipts)
            {
                r.CreatedBy = actorId;
            }

            var presSubmissions = await _context.PrescriptionSubmissions
                .Where(p => p.CustomerId == userId || p.AssignedPharmacistId == userId)
                .ToListAsync();
            foreach (var p in presSubmissions)
            {
                if (p.CustomerId == userId) p.CustomerId = null;
                if (p.AssignedPharmacistId == userId) p.AssignedPharmacistId = actorId;
            }

            var auditLogs = await _context.AuditLogs.Where(a => a.ChangedBy == userId).ToListAsync();
            foreach (var a in auditLogs)
            {
                a.ChangedBy = null;
            }

            // 3. Xóa các quyền, menu được gán và vai trò trực thuộc của người dùng
            var menuLinks = await _context.UserMenuItems.Where(um => um.UserId == userId).ToListAsync();
            if (menuLinks.Count > 0)
            {
                _context.UserMenuItems.RemoveRange(menuLinks);
            }
            _context.UserPermissions.RemoveRange(user.UserPermissions);
            _context.UserRoles.RemoveRange(user.UserRoles);

            // 4. Xóa vĩnh viễn thực thể người dùng khỏi bảng users
            _context.Users.Remove(user);

            // 5. Ghi nhật ký hệ thống hành động xóa người dùng
            AddAudit("USER_DELETE", user.Id, actorId, new { Username = username, FullName = fullName }, null);

            await _context.SaveChangesAsync();
            return AdminOperationResult.Ok($"Đã xóa vĩnh viễn tài khoản '{username}' ({fullName}) khỏi hệ thống.");
        }

        // =========================================================================
        // 6B. CÁ NHÂN TỰ CẬP NHẬT THÔNG TIN & ĐỔI MẬT KHẨU
        // =========================================================================
        public async Task<AdminOperationResult> UpdateOwnProfileAsync(Guid userId, SelfUpdateProfileRequest request)
        {
            if (request == null) return AdminOperationResult.Fail("Dữ liệu không hợp lệ.");

            var user = await _context.Users.FirstOrDefaultAsync(u => u.Id == userId);
            if (user == null) return AdminOperationResult.Fail("Không tìm thấy tài khoản.");

            var fullName = (request.FullName ?? string.Empty).Trim();
            var phone = (request.PhoneNumber ?? string.Empty).Trim();
            var email = string.IsNullOrWhiteSpace(request.Email) ? null : request.Email.Trim();

            var error = ValidateProfile(user.Username, fullName, phone, email, user.PharmacistLicenseNo, requireUsername: false);
            if (error != null) return AdminOperationResult.Fail(error);

            var duplicate = await FindDuplicateAsync(user.Id, null, phone, email);
            if (duplicate != null) return AdminOperationResult.Fail(duplicate);

            user.FullName = fullName;
            user.PhoneNumber = phone;
            user.Email = email;
            user.DateOfBirth = request.DateOfBirth?.Date;
            user.UpdatedAt = DateTimeOffset.UtcNow;

            AddAudit("USER_SELF_UPDATE", user.Id, user.Id, null, new { user.FullName, user.PhoneNumber, user.Email, DateOfBirth = user.DateOfBirth?.ToString("yyyy-MM-dd") });
            return await SaveAsync(AdminOperationResult.Ok("Đã cập nhật thông tin cá nhân thành công.", user.Id));
        }

        public async Task<AdminOperationResult> ChangeOwnPasswordAsync(Guid userId, SelfChangePasswordRequest request)
        {
            if (request == null) return AdminOperationResult.Fail("Dữ liệu không hợp lệ.");

            var user = await _context.Users.FirstOrDefaultAsync(u => u.Id == userId);
            if (user == null) return AdminOperationResult.Fail("Không tìm thấy tài khoản.");

            if (string.IsNullOrEmpty(request.CurrentPassword) || !_passwordHasher.VerifyPassword(request.CurrentPassword, user.PasswordHash))
            {
                return AdminOperationResult.Fail("Mật khẩu hiện tại không chính xác.");
            }

            var passwordError = ValidatePassword(request.NewPassword);
            if (passwordError != null) return AdminOperationResult.Fail(passwordError);

            if (!string.Equals(request.NewPassword, request.ConfirmPassword, StringComparison.Ordinal))
            {
                return AdminOperationResult.Fail("Mật khẩu xác nhận không khớp với mật khẩu mới.");
            }

            user.PasswordHash = _passwordHasher.HashPassword(request.NewPassword);
            user.UpdatedAt = DateTimeOffset.UtcNow;

            AddAudit("USER_SELF_CHANGE_PASSWORD", user.Id, user.Id, null, new { user.Username });
            return await SaveAsync(AdminOperationResult.Ok("Đã đổi mật khẩu cá nhân thành công.", user.Id));
        }

        // =========================================================================
        // 7. TỔNG QUAN HỆ THỐNG
        // =========================================================================
        public async Task<SystemDashboardViewModel> GetSystemOverviewAsync()
        {
            var model = new SystemDashboardViewModel
            {
                TotalUsers = await _context.Users.CountAsync(),
                ActiveUsers = await _context.Users.CountAsync(u => u.IsActive),
                TotalMenuItems = await _context.MenuItems.CountAsync(mi => mi.Menu.Code != "MAIN_MENU")
            };
            model.LockedUsers = model.TotalUsers - model.ActiveUsers;

            model.UsersByRole = await _context.Roles
                .AsNoTracking()
                .OrderBy(r => r.Name)
                .Select(r => new RoleUserCountDto
                {
                    RoleCode = r.Code,
                    RoleName = r.Name,
                    UserCount = r.UserRoles.Count
                })
                .ToListAsync();

            model.RecentUsers = (await SearchAsync(null, null, null, 1, 5)).Items;

            model.RecentAudit = await _context.AuditLogs
                .AsNoTracking()
                .OrderByDescending(a => a.ChangedAt)
                .Take(8)
                .Select(a => new SystemAuditEntryDto
                {
                    ChangedAt = a.ChangedAt,
                    Action = a.Action,
                    TableName = a.TableName,
                    ActorName = a.User != null ? a.User.FullName : "Hệ thống"
                })
                .ToListAsync();

            return model;
        }

        // =========================================================================
        // HÀM HỖ TRỢ
        // =========================================================================
        private static string? ValidateProfile(string username, string fullName, string phone, string? email, string? license, bool requireUsername)
        {
            if (requireUsername && !UsernameRegex.IsMatch(username))
            {
                return "Tên đăng nhập phải từ 3-50 ký tự, chỉ gồm chữ cái, số và các ký tự . _ -";
            }

            if (string.IsNullOrWhiteSpace(fullName) || fullName.Length > 150)
            {
                return "Họ và tên không được để trống và tối đa 150 ký tự.";
            }

            if (!PhoneRegex.IsMatch(phone))
            {
                return "Số điện thoại không hợp lệ.";
            }

            if (email != null)
            {
                if (email.Length > 255) return "Email tối đa 255 ký tự.";
                try
                {
                    if (new MailAddress(email).Address != email) return "Email không đúng định dạng.";
                }
                catch (FormatException)
                {
                    return "Email không đúng định dạng.";
                }
            }

            if (license != null && license.Length > 50)
            {
                return "Số chứng chỉ hành nghề tối đa 50 ký tự.";
            }

            return null;
        }

        private static string? ValidatePassword(string? password)
        {
            if (string.IsNullOrEmpty(password) || password.Length < MinPasswordLength)
            {
                return $"Mật khẩu phải có tối thiểu {MinPasswordLength} ký tự.";
            }

            if (password.Length > 100)
            {
                return "Mật khẩu tối đa 100 ký tự.";
            }

            return null;
        }

        private async Task<List<Role>> ResolveRolesAsync(IEnumerable<Guid>? roleIds)
        {
            var ids = (roleIds ?? Enumerable.Empty<Guid>()).Distinct().ToList();
            if (ids.Count == 0) return new List<Role>();
            return await _context.Roles.Where(r => ids.Contains(r.Id)).ToListAsync();
        }

        private async Task<string?> FindDuplicateAsync(Guid? excludeUserId, string? username, string phone, string? email)
        {
            if (username != null)
            {
                var lower = username.ToLower();
                if (await _context.Users.AnyAsync(u => u.Username.ToLower() == lower))
                    return "Tên đăng nhập này đã được sử dụng.";
            }

            if (await _context.Users.AnyAsync(u => u.PhoneNumber == phone && (excludeUserId == null || u.Id != excludeUserId)))
                return "Số điện thoại này đã thuộc về một tài khoản khác.";

            if (email != null)
            {
                var lowerEmail = email.ToLower();
                if (await _context.Users.AnyAsync(u => u.Email != null && u.Email.ToLower() == lowerEmail
                                                       && (excludeUserId == null || u.Id != excludeUserId)))
                    return "Email này đã thuộc về một tài khoản khác.";
            }

            return null;
        }

        /// <summary>Tài khoản này có phải là Quản trị viên đang hoạt động duy nhất còn lại hay không.</summary>
        private async Task<bool> IsLastActiveAdminAsync(Guid userId)
        {
            var isActiveAdmin = await _context.Users
                .AnyAsync(u => u.Id == userId && u.IsActive && u.UserRoles.Any(ur => ur.Role.Code == AdminRoleCode));
            if (!isActiveAdmin) return false;

            var otherActiveAdmin = await _context.Users
                .AnyAsync(u => u.Id != userId && u.IsActive && u.UserRoles.Any(ur => ur.Role.Code == AdminRoleCode));
            return !otherActiveAdmin;
        }

        private void AddAudit(string action, Guid recordId, Guid actorId, object? oldValues, object? newValues)
        {
            _context.AuditLogs.Add(new AuditLog
            {
                TableName = "users",
                RecordId = recordId.ToString(),
                Action = action,
                ChangedBy = actorId == Guid.Empty ? null : actorId,
                ChangedAt = DateTimeOffset.UtcNow,
                OldValues = oldValues == null ? null : JsonSerializer.Serialize(oldValues),
                NewValues = newValues == null ? null : JsonSerializer.Serialize(newValues)
            });
        }

        private async Task<AdminOperationResult> SaveAsync(AdminOperationResult onSuccess)
        {
            try
            {
                await _context.SaveChangesAsync();
                return onSuccess;
            }
            catch (DbUpdateException ex)
            {
                _logger.LogError(ex, "Lỗi lưu dữ liệu quản trị người dùng.");
                return AdminOperationResult.Fail("Không thể lưu thay đổi (dữ liệu bị trùng hoặc đang được sử dụng).");
            }
        }
    }
}
