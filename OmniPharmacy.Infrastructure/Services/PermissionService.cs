using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using OmniPharmacy.Application.DTOs;
using OmniPharmacy.Application.Interfaces;
using OmniPharmacy.Application.Security;
using OmniPharmacy.Domain.Entities;
using OmniPharmacy.Domain.Interfaces;
using OmniPharmacy.Infrastructure.Data;

namespace OmniPharmacy.Infrastructure.Services
{
    public class PermissionService : IPermissionService
    {
        private readonly ApplicationDbContext _context;
        private readonly IUnitOfWork _unitOfWork;
        private readonly ILogger<PermissionService> _logger;

        private static readonly string[] _standardModules = new[]
        {
            // 1. Điều hành tiệm bánh (Ảnh 1)
            "REPORT", "POS", "ORDER", "PRESCRIPTION", "CRM", "LOYALTY", "PROMOTION", "BATCH", "INTERNAL_MAIL", "NOTIFICATION", "DDI", "AI_ADVISOR", "MEDICINE", "WAREHOUSE", "SUPPLIER",
            // 2. Tài chính & Kế toán (Ảnh 2)
            "FINANCE",
            // 3. CMS & Nội dung storefront (Ảnh 2)
            "ARTICLE", "BANNER", "MEDIA", "THEME", "LAYOUT", "MENU", "REVIEW", "AI_CHAT",
            // 4. Hệ thống & Bảo mật (Ảnh 3)
            "SYSTEM", "USER", "SETTINGS", "AUDIT", "RBAC"
        };

        private static readonly string[] _standardActions = new[]
        {
            "VIEW", "CREATE", "EDIT", "DELETE", "APPROVE", "EXPORT"
        };

        private static readonly Dictionary<string, string> _moduleDisplayNames = new(StringComparer.OrdinalIgnoreCase)
        {
            // Điều hành tiệm bánh
            { "REPORT", "1. Tổng Quan Tiệm Bánh" },
            { "POS", "2. Quầy Thu Ngân Bán Bánh (POS)" },
            { "ORDER", "3. Quản Lý Đơn Đặt Bánh" },
            { "PRESCRIPTION", "3B. Đặt Bánh Theo Mẫu" },
            { "CRM", "4. Khách Hàng (CRM)" },
            { "LOYALTY", "5. Thành Viên & Loyalty Điểm Thưởng" },
            { "PROMOTION", "6. Ưu Đãi & Voucher Bánh" },
            { "BATCH", "7. Kho Bánh & Hạn Dùng FEFO" },
            { "INTERNAL_MAIL", "8. Giao Ca & Hộp Thư Bếp" },
            { "NOTIFICATION", "9. Thông Báo (Live)" },
            { "DDI", "10. AI Cảnh Báo Dị Ứng & Hạn Bánh" },
            { "AI_ADVISOR", "11. Tư Vấn Chọn Bánh & AI Advisor" },
            { "MEDICINE", "12. Danh Mục Bánh Hương Cake" },
            { "WAREHOUSE", "13. Kho Nguyên Liệu & Phiếu Nhập Kho" },
            { "SUPPLIER", "14. Nhà Cung Cấp Nguyên Liệu Bánh" },

            // Tài chính & Kế toán
            { "FINANCE", "15. Tài Chính & Kế Toán (P&L, Sổ Cái, Công Nợ, COD)" },

            // CMS & Nội dung storefront
            { "ARTICLE", "16. Cẩm Nang Làm Bánh & Tin Tức" },
            { "BANNER", "17. Banner Quảng Cáo Bánh" },
            { "MEDIA", "18. Thư Viện Media Ảnh Bánh" },
            { "THEME", "19. Tùy Biến Theme & Màu Tiệm Bánh" },
            { "LAYOUT", "20. Bố Cục Trang Chủ" },
            { "MENU", "21. Cây Menu Điều Hướng" },
            { "REVIEW", "22. Đánh Giá Khách Hàng" },
            { "AI_CHAT", "23. Hội Thoại Chat AI Tư Vấn Bánh" },

            // Hệ thống & Bảo mật
            { "SYSTEM", "24. Tổng Quan Hệ Thống" },
            { "USER", "25. Quản Lý Nhân Sự & Phân Quyền" },
            { "SETTINGS", "26. Cài Đặt Hệ Thống" },
            { "AUDIT", "27. Nhật Ký Kiểm Toán" },
            { "RBAC", "28. Ma Trận Phân Quyền" }
        };

        public PermissionService(
            ApplicationDbContext context,
            IUnitOfWork unitOfWork,
            ILogger<PermissionService> logger)
        {
            _context = context;
            _unitOfWork = unitOfWork;
            _logger = logger;
        }
        public async Task<bool> IsSuperAdminAsync(Guid userId)
        {
            if (userId == Guid.Empty) return false;

            var user = await _context.Users
                .AsNoTracking()
                .Include(u => u.UserRoles)
                .ThenInclude(ur => ur.Role)
                .FirstOrDefaultAsync(u => u.Id == userId);

            if (user == null) return false;

            var isNamedSuperAdmin = string.Equals(user.Username, "admin", StringComparison.OrdinalIgnoreCase) ||
                                    (!string.IsNullOrEmpty(user.FullName) && user.FullName.Contains("Hoàng Mai Hương", StringComparison.OrdinalIgnoreCase));

            var hasSuperAdminRole = user.UserRoles != null && user.UserRoles.Any(ur => ur.Role != null && string.Equals(ur.Role.Code, "SUPER_ADMIN", StringComparison.OrdinalIgnoreCase));

            return isNamedSuperAdmin || hasSuperAdminRole;
        }

        // =========================================================================
        // 1. PRECEDENCE RESOLUTION ENGINE: THUẬT TOÁN 2 BƯỚC PHÂN GIẢI QUYỀN
        // =========================================================================
        public async Task<bool> HasPermissionAsync(Guid userId, string permissionCode)
        {
            if (userId == Guid.Empty || string.IsNullOrWhiteSpace(permissionCode))
            {
                return false;
            }

            // 1. Admin Tổng (Hoàng Mai Hương) có toàn quyền tối cao trên toàn bộ hệ thống
            if (await IsSuperAdminAsync(userId))
            {
                return true;
            }

            var effective = await GetEffectivePermissionsAsync(userId);
            var allowed = PermissionCodes.Contains(effective, permissionCode);

            _logger.LogDebug("Phân giải quyền: User {UserId}, Permission {PermissionCode} => {Allowed}", userId, permissionCode, allowed);
            return allowed;
        }

        /// <summary>
        /// Tập quyền hiệu lực = (quyền từ tất cả Role) rồi áp dụng User Override:
        /// override is_granted = true  -> thêm quyền;
        /// override is_granted = false -> chặn tuyệt đối (ưu tiên cao nhất, thắng cả Role).
        /// Admin chỉ có đúng các quyền quản trị hệ thống (USER, MENU), không có lối tắt toàn quyền nghiệp vụ.
        /// </summary>
        public async Task<HashSet<string>> GetEffectivePermissionsAsync(Guid userId)
        {
            var effective = new HashSet<string>(StringComparer.Ordinal);
            if (userId == Guid.Empty)
            {
                return effective;
            }

            // Admin Tổng (Hoàng Mai Hương) sở hữu toàn bộ tất cả mọi quyền trong hệ thống
            if (await IsSuperAdminAsync(userId))
            {
                var allDbPerms = await _context.Permissions.AsNoTracking().ToListAsync();
                foreach (var p in allDbPerms)
                {
                    foreach (var key in PermissionCodes.KeysOf(p.Code, p.ModuleGroup, p.Action))
                    {
                        effective.Add(key);
                    }
                }
                return effective;
            }

            var rolePermissions = await _context.UserRoles
                .Where(ur => ur.UserId == userId)
                .SelectMany(ur => ur.Role.RolePermissions)
                .Select(rp => new { rp.Permission.Code, rp.Permission.ModuleGroup, rp.Permission.Action })
                .AsNoTracking()
                .ToListAsync();

            foreach (var p in rolePermissions)
            {
                foreach (var key in PermissionCodes.KeysOf(p.Code, p.ModuleGroup, p.Action))
                {
                    effective.Add(key);
                }
            }

            var overrides = await _context.UserPermissions
                .Where(up => up.UserId == userId)
                .Select(up => new { up.IsGranted, up.Permission.Code, up.Permission.ModuleGroup, up.Permission.Action })
                .AsNoTracking()
                .ToListAsync();

            // Áp dụng Granted trước, Denied sau cùng để "chặn" luôn thắng.
            foreach (var o in overrides.Where(o => o.IsGranted))
            {
                foreach (var key in PermissionCodes.KeysOf(o.Code, o.ModuleGroup, o.Action))
                {
                    effective.Add(key);
                }
            }

            foreach (var o in overrides.Where(o => !o.IsGranted))
            {
                foreach (var key in PermissionCodes.KeysOf(o.Code, o.ModuleGroup, o.Action))
                {
                    effective.Remove(key);
                }
            }

            return effective;
        }

        // =========================================================================
        // 2. LẤY MA TRẬN PHÂN QUYỀN THEO ROLE
        // =========================================================================
        public async Task<RolePermissionMatrixDto> GetRoleMatrixAsync(Guid roleId)
        {
            await SeedMissingStandardPermissionsAsync();

            var role = await _context.Roles
                .Include(r => r.RolePermissions)
                .AsNoTracking()
                .FirstOrDefaultAsync(r => r.Id == roleId);

            if (role == null)
            {
                throw new KeyNotFoundException($"Không tìm thấy vai trò có ID: {roleId}");
            }

            var assignedPermIds = new HashSet<Guid>(role.RolePermissions.Select(rp => rp.PermissionId));
            var allPermissions = await _context.Permissions.AsNoTracking().ToListAsync();
            var isSuperAdminRole = role.Code == "SUPER_ADMIN";

            var matrixDto = new RolePermissionMatrixDto
            {
                RoleId = role.Id,
                RoleCode = role.Code,
                RoleName = role.Name,
                StandardActions = _standardActions.ToList(),
                // Chỉ khóa vai trò SUPER_ADMIN để bảo vệ an toàn. Với vai trò ADMIN hoặc vai trò mới, Admin Tổng toàn quyền tùy chỉnh!
                Modules = BuildModuleRows(allPermissions, assignedPermIds, null, lockBusinessModulesOff: false, lockSystemAdminModules: isSuperAdminRole)
            };

            return matrixDto;
        }

        // =========================================================================
        // 3. LẤY MA TRẬN GHI ĐÈ QUYỀN THEO USER (USER OVERRIDE MATRIX)
        // =========================================================================
        public async Task<UserOverrideMatrixDto> GetUserOverrideMatrixAsync(Guid userId)
        {
            await SeedMissingStandardPermissionsAsync();

            var user = await _context.Users
                .Include(u => u.UserRoles)
                    .ThenInclude(ur => ur.Role)
                        .ThenInclude(r => r.RolePermissions)
                .Include(u => u.UserPermissions)
                .AsNoTracking()
                .FirstOrDefaultAsync(u => u.Id == userId);

            if (user == null)
            {
                throw new KeyNotFoundException($"Không tìm thấy người dùng có ID: {userId}");
            }

            var roleCodes = user.UserRoles.Select(ur => ur.Role.Code).ToList();
            var isTargetSuperAdmin = await IsSuperAdminAsync(userId);

            var rolePermIds = new HashSet<Guid>(
                user.UserRoles.SelectMany(ur => ur.Role.RolePermissions).Select(rp => rp.PermissionId));

            var userOverridesDict = user.UserPermissions.ToDictionary(up => up.PermissionId, up => up.IsGranted);
            var allPermissions = await _context.Permissions.AsNoTracking().ToListAsync();

            var matrixDto = new UserOverrideMatrixDto
            {
                UserId = user.Id,
                Username = user.Username,
                FullName = user.FullName,
                UserRoles = user.UserRoles.Select(ur => ur.Role.Name).ToList(),
                StandardActions = _standardActions.ToList(),
                // Chỉ khóa bảo vệ Admin Tổng Hoàng Mai Hương. Đối với các admin khác (như Quyên), Admin Tổng có toàn quyền cấp thêm hoặc chặn bất kỳ quyền nào!
                Modules = BuildModuleRows(
                    allPermissions,
                    rolePermIds,
                    userOverridesDict,
                    lockBusinessModulesOff: false,
                    lockSystemAdminModules: isTargetSuperAdmin)
            };

            return matrixDto;
        }

        // =========================================================================
        // 4. CẬP NHẬT MA TRẬN QUYỀN CHO ROLE
        // =========================================================================
        public async Task UpdateRolePermissionsAsync(Guid roleId, List<Guid> permissionIds, Guid updatedBy)
        {
            var role = await _context.Roles
                .Include(r => r.RolePermissions)
                .FirstOrDefaultAsync(r => r.Id == roleId);

            if (role == null)
            {
                throw new KeyNotFoundException($"Không tìm thấy vai trò có ID: {roleId}");
            }

            if (role.IsSystem && role.Code == "SUPER_ADMIN")
            {
                throw new InvalidOperationException("Không thể chỉnh sửa ma trận quyền của vai trò SUPER_ADMIN.");
            }

            var currentPermIds = role.RolePermissions.Select(rp => rp.PermissionId).ToList();
            var newPermIds = (permissionIds ?? new List<Guid>()).Distinct().ToList();

            // Bỏ quy tắc ép cứng tất cả systemPermIds vào ADMIN, để Admin Tổng có thể tùy chỉnh quyền cho các vai trò Admin cấp dưới.

            // Xóa những quyền bị bỏ chọn
            var toRemove = role.RolePermissions.Where(rp => !newPermIds.Contains(rp.PermissionId)).ToList();
            foreach (var item in toRemove)
            {
                _context.RolePermissions.Remove(item);
            }

            // Thêm những quyền mới được tích chọn
            var toAdd = newPermIds.Where(id => !currentPermIds.Contains(id)).ToList();
            foreach (var permId in toAdd)
            {
                _context.RolePermissions.Add(new RolePermission
                {
                    RoleId = role.Id,
                    PermissionId = permId,
                    CreatedAt = DateTimeOffset.UtcNow
                });
            }

            // Ghi vết kiểm toán (Audit Trail)
            var auditLog = new AuditLog
            {
                TableName = "role_permissions",
                RecordId = role.Id.ToString(),
                Action = "UPDATE_ROLE_PERMISSIONS",
                ChangedBy = updatedBy == Guid.Empty ? null : updatedBy,
                ChangedAt = DateTimeOffset.UtcNow,
                OldValues = JsonSerializer.Serialize(new { RoleCode = role.Code, PermissionCount = currentPermIds.Count }),
                NewValues = JsonSerializer.Serialize(new { RoleCode = role.Code, PermissionCount = newPermIds.Count, Added = toAdd.Count, Removed = toRemove.Count })
            };

            await _context.AuditLogs.AddAsync(auditLog);
            await _unitOfWork.CommitAsync();

            _logger.LogInformation("Cập nhật quyền thành công cho Role {RoleCode}: Thêm {AddCount}, Xóa {RemoveCount}",
                role.Code, toAdd.Count, toRemove.Count);
        }

        // =========================================================================
        // 5. THIẾT LẬP GHI ĐÈ QUYỀN CÁ NHÂN (USER OVERRIDE)
        // =========================================================================
        public async Task SetUserPermissionOverrideAsync(Guid userId, Guid permissionId, bool isGranted, Guid grantedBy)
        {
            await BatchSetUserPermissionOverridesAsync(userId, new List<UserOverrideItemRequest>
            {
                new()
                {
                    PermissionId = permissionId,
                    State = isGranted ? OverrideState.Granted : OverrideState.Denied
                }
            }, grantedBy);
        }

        // =========================================================================
        // 6. XÓA BẢN GHI GHI ĐÈ (TRẢ VỀ TRẠNG THÁI KẾ THỪA TỪ ROLE)
        // =========================================================================
        public async Task ResetUserPermissionOverrideAsync(Guid userId, Guid permissionId)
        {
            var existing = await _context.UserPermissions
                .FirstOrDefaultAsync(up => up.UserId == userId && up.PermissionId == permissionId);

            if (existing != null)
            {
                _context.UserPermissions.Remove(existing);
                await _unitOfWork.CommitAsync();
            }
        }

        // =========================================================================
        // 7. CẬP NHẬT HÀNG LOẠT GHI ĐÈ QUYỀN CHO USER (BATCH OVERRIDE)
        // =========================================================================
        public async Task BatchSetUserPermissionOverridesAsync(Guid userId, List<UserOverrideItemRequest> overrides, Guid grantedBy)
        {
            overrides ??= new List<UserOverrideItemRequest>();

            var userRoleCodes = await _context.UserRoles
                .Where(ur => ur.UserId == userId)
                .Select(ur => ur.Role.Code)
                .ToListAsync();

            var hasAdminRole = userRoleCodes.Contains("ADMIN");
            var isPureAdminUser = hasAdminRole && userRoleCodes.All(c => c == "ADMIN");

            var allPerms = await _context.Permissions.AsNoTracking().ToListAsync();
            var permById = allPerms.ToDictionary(p => p.Id);

            var isTargetSuperAdmin = await IsSuperAdminAsync(userId);
            if (isTargetSuperAdmin)
            {
                var deniedSystem = overrides.Any(o =>
                    o.State == OverrideState.Denied &&
                    permById.TryGetValue(o.PermissionId, out var p) &&
                    PermissionCodes.IsSystemModule(p.ModuleGroup));

                if (deniedSystem)
                {
                    throw new InvalidOperationException("Không thể chặn quyền quản trị hệ thống của tài khoản Admin tổng (Hoàng Mai Hương).");
                }
            }

            var currentOverrides = await _context.UserPermissions
                .Where(up => up.UserId == userId)
                .ToListAsync();

            foreach (var req in overrides)
            {
                // Dọn các bản ghi override trùng khóa tương đương (vd: MEDICINE.UPDATE vs MEDICINE:EDIT) nếu có
                if (permById.TryGetValue(req.PermissionId, out var targetPerm))
                {
                    var eqKeys = PermissionCodes.KeysOf(targetPerm.Code, targetPerm.ModuleGroup, targetPerm.Action).ToHashSet();
                    var duplicateSiblings = currentOverrides
                        .Where(o => o.PermissionId != req.PermissionId &&
                                    permById.TryGetValue(o.PermissionId, out var op) &&
                                    PermissionCodes.KeysOf(op.Code, op.ModuleGroup, op.Action).Any(eqKeys.Contains))
                        .ToList();

                    foreach (var dup in duplicateSiblings)
                    {
                        _context.UserPermissions.Remove(dup);
                        currentOverrides.Remove(dup);
                    }
                }

                var existing = currentOverrides.FirstOrDefault(o => o.PermissionId == req.PermissionId);

                switch (req.State)
                {
                    case OverrideState.Inherited:
                        if (existing != null)
                        {
                            _context.UserPermissions.Remove(existing);
                        }
                        break;

                    case OverrideState.Granted:
                        if (existing != null)
                        {
                            existing.IsGranted = true;
                            existing.AssignedAt = DateTimeOffset.UtcNow;
                        }
                        else
                        {
                            _context.UserPermissions.Add(new UserPermission
                            {
                                UserId = userId,
                                PermissionId = req.PermissionId,
                                IsGranted = true,
                                AssignedAt = DateTimeOffset.UtcNow
                            });
                        }
                        break;

                    case OverrideState.Denied:
                        if (existing != null)
                        {
                            existing.IsGranted = false;
                            existing.AssignedAt = DateTimeOffset.UtcNow;
                        }
                        else
                        {
                            _context.UserPermissions.Add(new UserPermission
                            {
                                UserId = userId,
                                PermissionId = req.PermissionId,
                                IsGranted = false,
                                AssignedAt = DateTimeOffset.UtcNow
                            });
                        }
                        break;
                }
            }

            var auditLog = new AuditLog
            {
                TableName = "user_permissions",
                RecordId = userId.ToString(),
                Action = "BATCH_UPDATE_USER_OVERRIDES",
                ChangedBy = grantedBy == Guid.Empty ? null : grantedBy,
                ChangedAt = DateTimeOffset.UtcNow,
                NewValues = JsonSerializer.Serialize(new { UserId = userId, TotalOverridesSubmitted = overrides.Count })
            };

            await _context.AuditLogs.AddAsync(auditLog);
            await _unitOfWork.CommitAsync();
        }

        // =========================================================================
        // 8. TIỆN ÍCH LẤY ROLES VÀ USERS (BAO GỒM DƯỢC SĨ, BÁN HÀNG, NGƯỜI MUA HÀNG)
        // =========================================================================
        public async Task<List<RoleOptionDto>> GetAllRolesAsync()
        {
            var roles = await _context.Roles
                .AsNoTracking()
                .Select(r => new RoleOptionDto
                {
                    Id = r.Id,
                    Code = r.Code,
                    Name = r.Name,
                    Description = r.Description,
                    IsSystem = r.IsSystem,
                    UserCount = r.UserRoles.Count,
                    AssignedModules = r.RolePermissions.Select(rp => rp.Permission.ModuleGroup).Distinct().ToList()
                })
                .ToListAsync();

            foreach (var r in roles)
            {
                if (string.IsNullOrWhiteSpace(r.Description))
                {
                    r.Description = r.Code switch
                    {
                        "ADMIN" => "Quản trị hệ thống: tài khoản, phân quyền và menu (không tham gia nghiệp vụ bán bánh lẻ)",
                        "PHARMACIST" => "Bếp trưởng / Thợ làm bánh chính: quản lý công thức bánh, chất lượng bánh tươi và duyệt đơn theo mẫu",
                        "CASHIER" => "Nhân viên bán bánh tại quầy POS: phục vụ khách hàng và xuất hóa đơn bánh",
                        "CUSTOMER" => "Khách hàng mua sắm online trên website tiệm bánh, đặt bánh sinh nhật theo yêu cầu",
                        "STORE_MANAGER" => "Quản lý tiệm bánh: điều phối hoạt động kinh doanh và doanh thu tiệm bánh",
                        "WAREHOUSE_STAFF" => "Quản lý kho nguyên liệu: kiểm soát nhập xuất bột mì, bơ sữa và số lô HSD (FEFO)",
                        _ => "Vai trò người dùng trong hệ thống"
                    };
                }
            }

            return roles
                .OrderBy(r => r.Code switch
                {
                    "PHARMACIST" => 0,
                    "CASHIER" => 1,
                    "CUSTOMER" => 2,
                    "ADMIN" => 3,
                    _ => 4
                })
                .ThenBy(r => r.Name)
                .ToList();
        }

        public async Task<AdminOperationResult> CreateRoleAsync(CreateRoleRequest request, Guid actorId)
        {
            if (request == null) return AdminOperationResult.Fail("Dữ liệu vai trò không hợp lệ.");

            var rawCode = (request.Code ?? string.Empty).Trim().ToUpperInvariant();
            var rawName = (request.Name ?? string.Empty).Trim();
            var desc = string.IsNullOrWhiteSpace(request.Description) ? null : request.Description.Trim();

            if (string.IsNullOrWhiteSpace(rawCode))
            {
                return AdminOperationResult.Fail("Mã vai trò không được để trống.");
            }

            if (!System.Text.RegularExpressions.Regex.IsMatch(rawCode, @"^[A-Z0-9_]{2,30}$"))
            {
                return AdminOperationResult.Fail("Mã vai trò chỉ gồm 2-30 ký tự chữ cái viết hoa, số và dấu gạch dưới (VD: DOCTOR, BRANCH_MANAGER).");
            }

            if (string.IsNullOrWhiteSpace(rawName))
            {
                return AdminOperationResult.Fail("Tên vai trò không được để trống.");
            }

            var codeExists = await _context.Roles.AnyAsync(r => r.Code == rawCode);
            if (codeExists)
            {
                return AdminOperationResult.Fail($"Mã vai trò '{rawCode}' đã tồn tại trong hệ thống.");
            }

            var newRole = new Role
            {
                Code = rawCode,
                Name = rawName,
                Description = desc,
                IsSystem = false
            };

            await _context.Roles.AddAsync(newRole);

            if (request.AssignedModules != null && request.AssignedModules.Count > 0)
            {
                var modSet = request.AssignedModules
                    .Where(m => !string.IsNullOrWhiteSpace(m))
                    .Select(m => m.Trim().ToUpperInvariant())
                    .ToHashSet();

                var perms = await _context.Permissions
                    .Where(p => modSet.Contains(p.ModuleGroup.ToUpper()))
                    .ToListAsync();

                foreach (var p in perms)
                {
                    _context.RolePermissions.Add(new RolePermission
                    {
                        RoleId = newRole.Id,
                        PermissionId = p.Id,
                        CreatedAt = DateTimeOffset.UtcNow
                    });
                }
            }

            _context.AuditLogs.Add(new AuditLog
            {
                TableName = "roles",
                RecordId = newRole.Id.ToString(),
                Action = "CREATE_ROLE",
                ChangedBy = actorId,
                ChangedAt = DateTimeOffset.UtcNow,
                NewValues = JsonSerializer.Serialize(new { newRole.Code, newRole.Name, newRole.Description })
            });

            await _context.SaveChangesAsync();
            return AdminOperationResult.Ok($"Đã tạo vai trò mới '{newRole.Name}' ({newRole.Code}) thành công.", newRole.Id);
        }

        public async Task<AdminOperationResult> UpdateRoleAsync(UpdateRoleRequest request, Guid actorId)
        {
            if (request == null || request.Id == Guid.Empty)
            {
                return AdminOperationResult.Fail("Dữ liệu vai trò không hợp lệ.");
            }

            var role = await _context.Roles.FirstOrDefaultAsync(r => r.Id == request.Id);
            if (role == null)
            {
                return AdminOperationResult.Fail("Không tìm thấy vai trò cần chỉnh sửa.");
            }

            var rawCode = (request.Code ?? string.Empty).Trim().ToUpperInvariant();
            var rawName = (request.Name ?? string.Empty).Trim();

            if (string.IsNullOrWhiteSpace(rawCode))
            {
                return AdminOperationResult.Fail("Mã vai trò không được để trống.");
            }

            if (!System.Text.RegularExpressions.Regex.IsMatch(rawCode, @"^[A-Z0-9_]{2,30}$"))
            {
                return AdminOperationResult.Fail("Mã vai trò chỉ gồm 2-30 ký tự chữ cái in hoa, số và gạch dưới (VD: PHARMACIST, CASHIER).");
            }

            if (string.IsNullOrWhiteSpace(rawName))
            {
                return AdminOperationResult.Fail("Tên vai trò không được để trống.");
            }

            if (rawCode != role.Code)
            {
                var duplicateCode = await _context.Roles.AnyAsync(r => r.Id != role.Id && r.Code == rawCode);
                if (duplicateCode)
                {
                    return AdminOperationResult.Fail($"Mã vai trò '{rawCode}' đã được sử dụng bởi một vai trò khác.");
                }
            }

            var oldValues = JsonSerializer.Serialize(new { role.Code, role.Name, role.Description });

            role.Code = rawCode;
            role.Name = rawName;
            role.Description = string.IsNullOrWhiteSpace(request.Description) ? null : request.Description.Trim();
            role.UpdatedAt = DateTimeOffset.UtcNow;

            // Đồng bộ phân quyền các module cho vai trò này nếu được cung cấp (vd: Admin cấp quyền BANNER cho Dược sĩ)
            if (request.AssignedModules != null)
            {
                var requestedModules = request.AssignedModules
                    .Where(m => !string.IsNullOrWhiteSpace(m))
                    .Select(m => m.Trim().ToUpperInvariant())
                    .ToHashSet();

                // Nếu là ADMIN, luôn bảo toàn các module hệ thống cốt lõi
                if (role.Code == "ADMIN")
                {
                    requestedModules.Add("USER");
                    requestedModules.Add("MENU");
                    requestedModules.Add("BANNER");
                }

                var allPermissions = await _context.Permissions.ToListAsync();
                var currentRolePerms = await _context.RolePermissions
                    .Where(rp => rp.RoleId == role.Id)
                    .Include(rp => rp.Permission)
                    .ToListAsync();

                // Xác định danh sách Permission Id thuộc các module được chọn
                var targetPermIds = allPermissions
                    .Where(p => requestedModules.Contains(p.ModuleGroup.ToUpperInvariant()))
                    .Select(p => p.Id)
                    .ToHashSet();

                // Xóa những quyền thuộc các module không được chọn
                var toRemove = currentRolePerms
                    .Where(rp => !targetPermIds.Contains(rp.PermissionId))
                    .ToList();

                foreach (var rp in toRemove)
                {
                    _context.RolePermissions.Remove(rp);
                }

                // Thêm những quyền mới thuộc các module vừa được chọn
                var currentPermIdSet = currentRolePerms.Select(rp => rp.PermissionId).ToHashSet();
                var toAdd = targetPermIds
                    .Where(pid => !currentPermIdSet.Contains(pid))
                    .ToList();

                foreach (var pid in toAdd)
                {
                    _context.RolePermissions.Add(new RolePermission
                    {
                        RoleId = role.Id,
                        PermissionId = pid,
                        CreatedAt = DateTimeOffset.UtcNow
                    });
                }
            }

            _context.AuditLogs.Add(new AuditLog
            {
                TableName = "roles",
                RecordId = role.Id.ToString(),
                Action = "UPDATE_ROLE",
                ChangedBy = actorId,
                ChangedAt = DateTimeOffset.UtcNow,
                OldValues = oldValues,
                NewValues = JsonSerializer.Serialize(new { role.Code, role.Name, role.Description })
            });

            await _context.SaveChangesAsync();
            return AdminOperationResult.Ok($"Đã cập nhật thông tin vai trò '{role.Name}' ({role.Code}) thành công.", role.Id);
        }

        public async Task<AdminOperationResult> DeleteRoleAsync(Guid roleId, Guid actorId, bool force = false)
        {
            if (roleId == Guid.Empty)
            {
                return AdminOperationResult.Fail("Mã định danh vai trò không hợp lệ.");
            }

            var role = await _context.Roles
                .Include(r => r.UserRoles)
                .Include(r => r.RolePermissions)
                .FirstOrDefaultAsync(r => r.Id == roleId);

            if (role == null)
            {
                return AdminOperationResult.Fail("Không tìm thấy vai trò cần xóa.");
            }

            // Admin (chủ hệ thống) được xóa mọi vai trò, trừ ADMIN (tránh tự khóa hệ thống) và CUSTOMER (đăng ký khách hàng phụ thuộc vai trò này)
            var protectedRoleCodes = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
            {
                "ADMIN", "CUSTOMER"
            };

            if (protectedRoleCodes.Contains(role.Code))
            {
                return AdminOperationResult.Fail($"Vai trò '{role.Name}' ({role.Code}) là vai trò nền tảng của hệ thống nên được bảo vệ, không thể xóa (bạn vẫn có thể sửa tên, mô tả và quyền).");
            }

            if (role.UserRoles.Count > 0)
            {
                if (!force)
                {
                    return AdminOperationResult.Fail($"Vai trò '{role.Name}' đang có {role.UserRoles.Count} tài khoản được gán. Hãy xác nhận xóa để gỡ vai trò này khỏi các tài khoản đó.");
                }

                _context.UserRoles.RemoveRange(role.UserRoles);
            }

            _context.RolePermissions.RemoveRange(role.RolePermissions);
            _context.Roles.Remove(role);

            _context.AuditLogs.Add(new AuditLog
            {
                TableName = "roles",
                RecordId = role.Id.ToString(),
                Action = "DELETE_ROLE",
                ChangedBy = actorId,
                ChangedAt = DateTimeOffset.UtcNow,
                OldValues = JsonSerializer.Serialize(new { role.Code, role.Name, role.Description })
            });

            await _context.SaveChangesAsync();
            return AdminOperationResult.Ok($"Đã xóa vai trò '{role.Name}' ({role.Code}) thành công.");
        }

        public async Task<List<UserOptionDto>> GetStaffUsersAsync()
        {
            var users = await _context.Users
                .Include(u => u.UserRoles)
                    .ThenInclude(ur => ur.Role)
                .Where(u => u.IsActive)
                .AsNoTracking()
                .Select(u => new
                {
                    u.Id,
                    u.Username,
                    u.FullName,
                    u.Email,
                    u.PhoneNumber,
                    RoleCodes = u.UserRoles.Select(ur => ur.Role.Code).ToList(),
                    RoleNames = u.UserRoles.Select(ur => ur.Role.Name).ToList()
                })
                .ToListAsync();

            return users
                .OrderBy(u => u.RoleCodes.Contains("PHARMACIST") ? 0
                            : u.RoleCodes.Contains("CASHIER") ? 1
                            : u.RoleCodes.Contains("CUSTOMER") ? 2
                            : u.RoleCodes.Contains("ADMIN") ? 3 : 4)
                .ThenBy(u => u.FullName)
                .Select(u => new UserOptionDto
                {
                    Id = u.Id,
                    Username = u.Username,
                    FullName = u.FullName,
                    Email = u.Email,
                    PhoneNumber = u.PhoneNumber,
                    Roles = u.RoleNames
                })
                .ToList();
        }

        // =========================================================================
        // 9. SEED DỮ LIỆU ĐỦ 10 MODULE X 6 ACTION NẾU CHƯA CÓ
        // =========================================================================
        public async Task SeedMissingStandardPermissionsAsync()
        {
            var existing = await _context.Permissions
                .AsNoTracking()
                .Select(p => new { p.Code, p.ModuleGroup, p.Action })
                .ToListAsync();

            var toAdd = BuildMissingStandardPermissions(existing.Select(p => (p.Code, p.ModuleGroup, p.Action)));

            if (toAdd.Any())
            {
                await _context.Permissions.AddRangeAsync(toAdd);
                await _unitOfWork.CommitAsync();
                _logger.LogInformation("Đã khởi tạo bổ sung {Count} quyền chuẩn trong hệ thống.", toAdd.Count);
            }
        }

        // =========================================================================
        // 10. QUẢN LÝ DANH MỤC NỘI DUNG QUYỀN (THÊM / SỬA / XÓA) DÀNH CHO ADMIN
        // =========================================================================
        private const string ModuleNameSeparator = " — ";

        private static readonly Dictionary<string, string> _actionLabels = new(StringComparer.OrdinalIgnoreCase)
        {
            { "VIEW", "Xem" }, { "CREATE", "Thêm" }, { "EDIT", "Sửa" },
            { "DELETE", "Xóa" }, { "APPROVE", "Duyệt" }, { "EXPORT", "Xuất dữ liệu" }
        };

        private static string ExtractModuleDisplayName(IEnumerable<Permission> modulePerms, string moduleGroup)
        {
            var sample = modulePerms
                .Select(p => p.Description)
                .FirstOrDefault(d => !string.IsNullOrWhiteSpace(d) && d!.Contains(ModuleNameSeparator));

            if (sample != null)
            {
                return sample.Substring(0, sample.IndexOf(ModuleNameSeparator, StringComparison.Ordinal)).Trim();
            }

            return $"Phân Hệ: {moduleGroup}";
        }

        private static string NormalizeModuleCode(string? raw) => (raw ?? string.Empty).Trim().ToUpperInvariant();

        public async Task<List<PermissionModuleDto>> GetPermissionCatalogAsync()
        {
            await SeedMissingStandardPermissionsAsync();

            var perms = await _context.Permissions.AsNoTracking().ToListAsync();
            var roleCounts = await _context.RolePermissions.AsNoTracking()
                .GroupBy(rp => rp.PermissionId)
                .Select(g => new { PermissionId = g.Key, Count = g.Count() })
                .ToDictionaryAsync(x => x.PermissionId, x => x.Count);

            var modules = perms
                .GroupBy(p => p.ModuleGroup.ToUpperInvariant())
                .OrderBy(g => GetModuleSortOrder(g.Key))
                .ThenBy(g => g.Key)
                .Select(g =>
                {
                    var isStd = _standardModules.Contains(g.Key);
                    return new PermissionModuleDto
                    {
                        ModuleGroup = g.Key,
                        IsStandard = isStd,
                        DisplayName = _moduleDisplayNames.TryGetValue(g.Key, out var n) ? n : ExtractModuleDisplayName(g, g.Key),
                        Permissions = g
                            .OrderBy(p => Array.IndexOf(_standardActions, p.Action.ToUpperInvariant()) < 0 ? 99 : Array.IndexOf(_standardActions, p.Action.ToUpperInvariant()))
                            .ThenBy(p => p.Code)
                            .Select(p => new PermissionItemDto
                            {
                                Id = p.Id,
                                Code = p.Code,
                                Action = p.Action,
                                Description = p.Description,
                                RoleCount = roleCounts.TryGetValue(p.Id, out var c) ? c : 0
                            })
                            .ToList()
                    };
                })
                .ToList();

            return modules;
        }

        public async Task<AdminOperationResult> CreatePermissionModuleAsync(SavePermissionModuleRequest request, Guid actorId)
        {
            var code = NormalizeModuleCode(request?.ModuleGroup);
            var displayName = (request?.DisplayName ?? string.Empty).Trim();

            if (!System.Text.RegularExpressions.Regex.IsMatch(code, @"^[A-Z][A-Z0-9_]{1,29}$"))
            {
                return AdminOperationResult.Fail("Mã phân hệ gồm 2-30 ký tự chữ in hoa, số, gạch dưới và phải bắt đầu bằng chữ cái (VD: PROMOTION).");
            }

            if (string.IsNullOrWhiteSpace(displayName))
            {
                return AdminOperationResult.Fail("Vui lòng nhập tên hiển thị của phân hệ.");
            }

            if (displayName.Contains(ModuleNameSeparator))
            {
                return AdminOperationResult.Fail("Tên phân hệ không được chứa ký tự '—'.");
            }

            if (await _context.Permissions.AnyAsync(p => p.ModuleGroup.ToUpper() == code))
            {
                return AdminOperationResult.Fail($"Phân hệ '{code}' đã tồn tại.");
            }

            foreach (var act in _standardActions)
            {
                _context.Permissions.Add(new Permission
                {
                    Id = Guid.NewGuid(),
                    Code = $"{code}:{act}",
                    ModuleGroup = code,
                    Action = act,
                    Description = $"{displayName}{ModuleNameSeparator}{_actionLabels[act]}",
                    CreatedAt = DateTimeOffset.UtcNow
                });
            }

            _context.AuditLogs.Add(new AuditLog
            {
                TableName = "permissions",
                RecordId = code,
                Action = "CREATE_PERMISSION_MODULE",
                ChangedBy = actorId == Guid.Empty ? null : actorId,
                ChangedAt = DateTimeOffset.UtcNow,
                NewValues = JsonSerializer.Serialize(new { Module = code, DisplayName = displayName })
            });

            await _context.SaveChangesAsync();
            return AdminOperationResult.Ok($"Đã thêm phân hệ quyền '{displayName}' ({code}) với đủ 6 hành động chuẩn.");
        }

        public async Task<AdminOperationResult> RenamePermissionModuleAsync(SavePermissionModuleRequest request, Guid actorId)
        {
            var code = NormalizeModuleCode(request?.ModuleGroup);
            var displayName = (request?.DisplayName ?? string.Empty).Trim();

            if (string.IsNullOrWhiteSpace(displayName))
            {
                return AdminOperationResult.Fail("Tên hiển thị không được để trống.");
            }

            if (displayName.Contains(ModuleNameSeparator))
            {
                return AdminOperationResult.Fail("Tên phân hệ không được chứa ký tự '—'.");
            }

            if (_standardModules.Contains(code))
            {
                return AdminOperationResult.Fail("Phân hệ chuẩn của hệ thống có tên cố định. Bạn có thể sửa mô tả từng quyền bên trong.");
            }

            var perms = await _context.Permissions.Where(p => p.ModuleGroup.ToUpper() == code).ToListAsync();
            if (perms.Count == 0)
            {
                return AdminOperationResult.Fail("Không tìm thấy phân hệ quyền.");
            }

            foreach (var p in perms)
            {
                var label = _actionLabels.TryGetValue(p.Action, out var l) ? l : p.Action;
                p.Description = $"{displayName}{ModuleNameSeparator}{label}";
            }

            _context.AuditLogs.Add(new AuditLog
            {
                TableName = "permissions",
                RecordId = code,
                Action = "RENAME_PERMISSION_MODULE",
                ChangedBy = actorId == Guid.Empty ? null : actorId,
                ChangedAt = DateTimeOffset.UtcNow,
                NewValues = JsonSerializer.Serialize(new { Module = code, DisplayName = displayName })
            });

            await _context.SaveChangesAsync();
            return AdminOperationResult.Ok($"Đã đổi tên phân hệ '{code}' thành '{displayName}'.");
        }

        public async Task<AdminOperationResult> DeletePermissionModuleAsync(string moduleGroup, Guid actorId)
        {
            var code = NormalizeModuleCode(moduleGroup);

            if (_standardModules.Contains(code))
            {
                return AdminOperationResult.Fail($"Phân hệ '{code}' là phân hệ chuẩn của hệ thống (các chức năng đang chạy phụ thuộc vào nó) nên không thể xóa. Bạn có thể bỏ tích quyền khỏi vai trò hoặc xóa từng quyền lẻ.");
            }

            var perms = await _context.Permissions.Where(p => p.ModuleGroup.ToUpper() == code).ToListAsync();
            if (perms.Count == 0)
            {
                return AdminOperationResult.Fail("Không tìm thấy phân hệ quyền.");
            }

            var ids = perms.Select(p => p.Id).ToList();
            _context.RolePermissions.RemoveRange(await _context.RolePermissions.Where(rp => ids.Contains(rp.PermissionId)).ToListAsync());
            _context.UserPermissions.RemoveRange(await _context.UserPermissions.Where(up => ids.Contains(up.PermissionId)).ToListAsync());
            _context.Permissions.RemoveRange(perms);

            _context.AuditLogs.Add(new AuditLog
            {
                TableName = "permissions",
                RecordId = code,
                Action = "DELETE_PERMISSION_MODULE",
                ChangedBy = actorId == Guid.Empty ? null : actorId,
                ChangedAt = DateTimeOffset.UtcNow,
                OldValues = JsonSerializer.Serialize(new { Module = code, Count = perms.Count })
            });

            await _context.SaveChangesAsync();
            return AdminOperationResult.Ok($"Đã xóa phân hệ quyền '{code}' cùng {perms.Count} quyền bên trong.");
        }

        public async Task<AdminOperationResult> AddPermissionActionAsync(AddPermissionActionRequest request, Guid actorId)
        {
            var module = NormalizeModuleCode(request?.ModuleGroup);
            var action = (request?.Action ?? string.Empty).Trim().ToUpperInvariant();

            if (!_standardActions.Contains(action))
            {
                return AdminOperationResult.Fail("Hành động phải thuộc: " + string.Join(", ", _standardActions) + ".");
            }

            var modulePerms = await _context.Permissions.Where(p => p.ModuleGroup.ToUpper() == module).ToListAsync();
            if (modulePerms.Count == 0)
            {
                return AdminOperationResult.Fail("Không tìm thấy phân hệ quyền.");
            }

            var targetKey = $"{module}:{action}";
            if (modulePerms.Any(p => PermissionCodes.KeysOf(p.Code, p.ModuleGroup, p.Action).Contains(targetKey)))
            {
                return AdminOperationResult.Fail($"Quyền {targetKey} đã tồn tại.");
            }

            var display = _moduleDisplayNames.TryGetValue(module, out var n) ? n : ExtractModuleDisplayName(modulePerms, module);
            var desc = string.IsNullOrWhiteSpace(request!.Description)
                ? (_standardModules.Contains(module) ? $"Quyền thực hiện {action} trên phân hệ {module}" : $"{display}{ModuleNameSeparator}{_actionLabels[action]}")
                : request.Description.Trim();

            _context.Permissions.Add(new Permission
            {
                Id = Guid.NewGuid(),
                Code = targetKey,
                ModuleGroup = module,
                Action = action,
                Description = desc,
                CreatedAt = DateTimeOffset.UtcNow
            });

            _context.AuditLogs.Add(new AuditLog
            {
                TableName = "permissions",
                RecordId = targetKey,
                Action = "CREATE_PERMISSION",
                ChangedBy = actorId == Guid.Empty ? null : actorId,
                ChangedAt = DateTimeOffset.UtcNow,
                NewValues = JsonSerializer.Serialize(new { Code = targetKey, Description = desc })
            });

            await _context.SaveChangesAsync();
            return AdminOperationResult.Ok($"Đã thêm quyền {targetKey}.");
        }

        public async Task<AdminOperationResult> UpdatePermissionAsync(UpdatePermissionRequest request, Guid actorId)
        {
            var perm = await _context.Permissions.FirstOrDefaultAsync(p => p.Id == request.PermissionId);
            if (perm == null)
            {
                return AdminOperationResult.Fail("Không tìm thấy quyền cần sửa.");
            }

            var newDesc = string.IsNullOrWhiteSpace(request.Description) ? null : request.Description.Trim();
            if (newDesc != null && newDesc.Length > 255)
            {
                return AdminOperationResult.Fail("Mô tả quyền tối đa 255 ký tự.");
            }

            var oldDesc = perm.Description;
            perm.Description = newDesc;

            _context.AuditLogs.Add(new AuditLog
            {
                TableName = "permissions",
                RecordId = perm.Id.ToString(),
                Action = "UPDATE_PERMISSION",
                ChangedBy = actorId == Guid.Empty ? null : actorId,
                ChangedAt = DateTimeOffset.UtcNow,
                OldValues = JsonSerializer.Serialize(new { perm.Code, Description = oldDesc }),
                NewValues = JsonSerializer.Serialize(new { perm.Code, Description = newDesc })
            });

            await _context.SaveChangesAsync();
            return AdminOperationResult.Ok($"Đã cập nhật mô tả quyền {perm.Code}.");
        }

        public async Task<AdminOperationResult> DeletePermissionAsync(Guid permissionId, Guid actorId)
        {
            var perm = await _context.Permissions.FirstOrDefaultAsync(p => p.Id == permissionId);
            if (perm == null)
            {
                return AdminOperationResult.Fail("Không tìm thấy quyền cần xóa.");
            }

            // Quyền thuộc phân hệ chuẩn được hệ thống tự khôi phục nên xóa không có tác dụng; hướng dẫn Admin bỏ tích khỏi vai trò
            var key = PermissionCodes.Build(perm.ModuleGroup, perm.Action);
            if (_standardModules.Contains(perm.ModuleGroup.ToUpperInvariant()) && _standardActions.Contains(perm.Action.ToUpperInvariant()))
            {
                return AdminOperationResult.Fail($"Quyền {key} thuộc phân hệ chuẩn nên hệ thống luôn giữ lại. Để thu hồi quyền này, hãy bỏ tích trong ma trận của vai trò/tài khoản. (Phân hệ do bạn tự thêm thì xóa được.)");
            }

            _context.RolePermissions.RemoveRange(await _context.RolePermissions.Where(rp => rp.PermissionId == permissionId).ToListAsync());
            _context.UserPermissions.RemoveRange(await _context.UserPermissions.Where(up => up.PermissionId == permissionId).ToListAsync());
            _context.Permissions.Remove(perm);

            _context.AuditLogs.Add(new AuditLog
            {
                TableName = "permissions",
                RecordId = perm.Id.ToString(),
                Action = "DELETE_PERMISSION",
                ChangedBy = actorId == Guid.Empty ? null : actorId,
                ChangedAt = DateTimeOffset.UtcNow,
                OldValues = JsonSerializer.Serialize(new { perm.Code, perm.Description })
            });

            await _context.SaveChangesAsync();
            return AdminOperationResult.Ok($"Đã xóa quyền {perm.Code} (đã gỡ khỏi mọi vai trò và ghi đè cá nhân).");
        }

        internal static IReadOnlyList<string> StandardModules => _standardModules;

        /// <summary>
        /// Sinh danh sách quyền chuẩn (module x action) còn thiếu. So khớp theo khóa chuẩn hóa nên không tạo trùng
        /// với quyền đã seed theo kiểu cũ (vd: MEDICINE.UPDATE tương đương MEDICINE:EDIT, WAREHOUSE.IMPORT tương đương WAREHOUSE:CREATE).
        /// </summary>
        internal static List<Permission> BuildMissingStandardPermissions(IEnumerable<(string Code, string ModuleGroup, string Action)> existing)
        {
            var existingKeys = new HashSet<string>(StringComparer.Ordinal);
            foreach (var p in existing)
            {
                foreach (var key in PermissionCodes.KeysOf(p.Code, p.ModuleGroup, p.Action))
                {
                    existingKeys.Add(key);
                }
            }

            var toAdd = new List<Permission>();
            foreach (var module in _standardModules)
            {
                foreach (var action in _standardActions)
                {
                    var code = $"{module}:{action}";
                    if (existingKeys.Contains(code))
                    {
                        continue;
                    }

                    toAdd.Add(new Permission
                    {
                        Id = Guid.NewGuid(),
                        Code = code,
                        ModuleGroup = module,
                        Action = action,
                        Description = $"{(_moduleDisplayNames.TryGetValue(module, out var modLab) ? modLab : module)} — {(_actionLabels.TryGetValue(action, out var actLab) ? actLab : action)}",
                        CreatedAt = DateTimeOffset.UtcNow
                    });
                    foreach (var key in PermissionCodes.Expand(code))
                    {
                        existingKeys.Add(key);
                    }
                }
            }

            return toAdd;
        }

        // =========================================================================
        // HÀM HỖ TRỢ XÂY DỰNG DÒNG MA TRẬN DTO
        // =========================================================================
        private static List<ModulePermissionRowDto> BuildModuleRows(
            List<Permission> allPermissions,
            HashSet<Guid> assignedPermIds,
            Dictionary<Guid, bool>? userOverridesDict,
            bool lockBusinessModulesOff,
            bool lockSystemAdminModules)
        {
            var rows = new List<ModulePermissionRowDto>();

            var modulesInDb = allPermissions
                .Select(p => p.ModuleGroup.ToUpper())
                .Distinct()
                .OrderBy(m => GetModuleSortOrder(m))
                .ToList();

            var sortedModules = _standardModules
                .Concat(modulesInDb.Except(_standardModules))
                .Distinct()
                .ToList();

            foreach (var mod in sortedModules)
            {
                var modPerms = allPermissions.Where(p => p.ModuleGroup.Equals(mod, StringComparison.OrdinalIgnoreCase)).ToList();
                var displayName = _moduleDisplayNames.TryGetValue(mod, out var name) ? name : ExtractModuleDisplayName(modPerms, mod);
                var isSystemMod = PermissionCodes.IsSystemModule(mod);

                var row = new ModulePermissionRowDto
                {
                    ModuleGroup = mod,
                    ModuleDisplayName = displayName
                };

                foreach (var act in _standardActions)
                {
                    var targetKey = $"{mod}:{act}";
                    var matchingPerms = modPerms
                        .Where(p => PermissionCodes.KeysOf(p.Code, p.ModuleGroup, p.Action).Contains(targetKey))
                        .ToList();

                    if (matchingPerms.Count == 0)
                    {
                        row.Actions[act] = null;
                        continue;
                    }

                    // Ưu tiên bản ghi đang có override cá nhân hoặc đang được gán trong Role
                    var perm = matchingPerms.FirstOrDefault(p => userOverridesDict != null && userOverridesDict.ContainsKey(p.Id))
                               ?? matchingPerms.FirstOrDefault(p => assignedPermIds.Contains(p.Id))
                               ?? matchingPerms[0];

                    var isRoleAssigned = matchingPerms.Any(p => assignedPermIds.Contains(p.Id));

                    bool isLocked = false;
                    string? lockReason = null;
                    if (isSystemMod && lockSystemAdminModules)
                    {
                        isLocked = true;
                        lockReason = "Quyền quản trị hệ thống cốt lõi của Quản trị viên (không thể gỡ/chặn).";
                    }
                    else if (!isSystemMod && lockBusinessModulesOff)
                    {
                        isLocked = true;
                        lockReason = "Quản trị viên chỉ quản trị hệ thống, không tham gia nghiệp vụ bán bánh lẻ.";
                    }

                    var cell = new PermissionCellDto
                    {
                        PermissionId = perm.Id,
                        PermissionCode = perm.Code,
                        Action = act,
                        Description = perm.Description ?? string.Empty,
                        IsAssigned = isRoleAssigned,
                        InheritedFromRole = isRoleAssigned,
                        IsLocked = isLocked,
                        LockReason = lockReason
                    };

                    if (userOverridesDict != null)
                    {
                        var matchedOverride = matchingPerms.FirstOrDefault(p => userOverridesDict.ContainsKey(p.Id));
                        if (matchedOverride != null)
                        {
                            var isGranted = userOverridesDict[matchedOverride.Id];
                            cell.OverrideState = isGranted ? OverrideState.Granted : OverrideState.Denied;
                            cell.EffectivePermission = isGranted;
                        }
                        else
                        {
                            cell.OverrideState = OverrideState.Inherited;
                            cell.EffectivePermission = isRoleAssigned;
                        }
                    }
                    else
                    {
                        cell.EffectivePermission = isRoleAssigned;
                    }

                    row.Actions[act] = cell;
                }

                rows.Add(row);
            }

            return rows;
        }

        private static int GetModuleSortOrder(string module)
        {
            var idx = Array.IndexOf(_standardModules, module.ToUpper());
            return idx >= 0 ? idx : 999;
        }
    }
}
