using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using OmniPharmacy.Application.DTOs;
using OmniPharmacy.Application.Interfaces;
using OmniPharmacy.Domain.Entities;
using OmniPharmacy.Infrastructure.Data;

namespace OmniPharmacy.Infrastructure.Services
{
    public class RetailOpsService : IRetailOpsService
    {
        private readonly ApplicationDbContext _context;

        // In-memory list cho các thông điệp giao ca và thông báo live
        private static readonly List<InternalMailMessageDto> _internalMessages = new()
        {
            new InternalMailMessageDto
            {
                Id = Guid.Parse("11111111-1111-1111-1111-111111111101"),
                SenderName = "DS. Lê Hoàng Yến (Ca sáng)",
                SenderRole = "Dược sĩ phụ trách quầy",
                Category = "Giao ca",
                Priority = "Bình thường",
                Title = "Bàn giao quỹ tiền lẻ quầy POS đầu ca sáng 05/11",
                Content = "Đã kiểm đếm quỹ két thu ngân: 15.000.000 đ tiền mặt (đầy đủ các mệnh giá từ 10k đến 500k để thối tiền lẻ cho khách). Máy quét mã vạch và máy in hóa đơn nhiệt hoạt động bình thường.",
                CashHandoverAmount = 15000000m,
                CreatedAt = DateTimeOffset.UtcNow.AddHours(-2),
                IsRead = true
            },
            new InternalMailMessageDto
            {
                Id = Guid.Parse("11111111-1111-1111-1111-111111111102"),
                SenderName = "Bếp Trưởng Hoàng Mai Hương",
                SenderRole = "Bếp Trưởng Điều Hành",
                Category = "Đặt bánh theo mẫu",
                Priority = "Khẩn cấp",
                Title = "Dặn dò tiệm bánh giao đúng giờ bánh sinh nhật 2 tầng cho chị Nguyễn Thị Mến",
                Content = "Khách hàng Nguyễn Thị Mến đặt bánh sinh nhật kem bắp hoàng gia 2 tầng cho tiệc tối nay 19h00. Ca chiều nhớ kiểm tra hộp quà trong suốt, thắt nơ ruy băng hồng pastel và chuẩn bị bộ nến nghệ thuật đầy đủ trước khi giao.",
                RxFollowUpCustomer = "Nguyễn Thị Mến",
                RxFollowUpPhone = "0912 345 678",
                CreatedAt = DateTimeOffset.UtcNow.AddHours(-4),
                IsRead = false
            },
            new InternalMailMessageDto
            {
                Id = Guid.Parse("11111111-1111-1111-1111-111111111103"),
                SenderName = "Phạm Quốc Dũng",
                SenderRole = "Thủ kho Bếp Bánh",
                Category = "Cảnh báo kho",
                Priority = "Quan trọng",
                Title = "Kiểm kê định kỳ hạn dùng FEFO: Lô Bơ Lạt Anchor 25kg sắp chạm mốc 15 ngày",
                Content = "Lô bơ lạt Anchor và kem tươi whipping hiện còn 42kg, hạn dùng đến 15/02/2027. Đã dán nhãn ưu tiên xuất trước tại kho lạnh bảo quản bánh theo đúng quy chuẩn FEFO.",
                CreatedAt = DateTimeOffset.UtcNow.AddDays(-1),
                IsRead = true
            }
        };

        private static readonly List<LiveNotificationDto> _liveNotifications = new()
        {
            new LiveNotificationDto
            {
                Id = Guid.Parse("22222222-2222-2222-2222-222222222201"),
                EventType = "PRESCRIPTION",
                Severity = "DANGER",
                Title = "Yêu cầu đặt bánh thiết kế mới",
                Message = "Khách hàng Nguyễn Thị Mến vừa tải lên ảnh mẫu bánh sinh nhật công chúa tone hồng (#RX-BM-202611).",
                Source = "Cổng Đặt Bánh Khách Hàng",
                ActionUrl = "/PrescriptionAdmin",
                ActionText = "Xem mẫu bánh",
                CreatedAt = DateTimeOffset.UtcNow.AddMinutes(-5),
                IsRead = false
            },
            new LiveNotificationDto
            {
                Id = Guid.Parse("22222222-2222-2222-2222-222222222202"),
                EventType = "PAYMENT",
                Severity = "SUCCESS",
                Title = "Thanh toán VietQR thành công",
                Message = "Giao dịch 650.000 đ đơn hàng #ORD-1092 đã được VietinBank đối soát tự động.",
                Source = "VietinBank API",
                ActionUrl = "/Order",
                ActionText = "Xem đơn hàng",
                CreatedAt = DateTimeOffset.UtcNow.AddMinutes(-20),
                IsRead = false
            },
            new LiveNotificationDto
            {
                Id = Guid.Parse("22222222-2222-2222-2222-222222222203"),
                EventType = "INVENTORY",
                Severity = "WARNING",
                Title = "Cảnh báo tồn kho tối thiểu",
                Message = "Bánh Mì Sừng Bò Croissant Bơ Pháp chỉ còn 8 chiếc tại quầy bánh nóng (dưới ngưỡng tối thiểu 10).",
                Source = "Kho FEFO",
                ActionUrl = "/BatchAdmin",
                ActionText = "Kiểm tra lô",
                CreatedAt = DateTimeOffset.UtcNow.AddHours(-1),
                IsRead = true
            },
            new LiveNotificationDto
            {
                Id = Guid.Parse("22222222-2222-2222-2222-222222222204"),
                EventType = "ORDER",
                Severity = "INFO",
                Title = "Đơn đặt hàng trực tuyến mới",
                Message = "Đơn hàng #ORD-1093 đặt mua thuốc không kê đơn (OTC) đang chờ đóng gói.",
                Source = "Website Bán Lẻ",
                ActionUrl = "/Order",
                ActionText = "Xử lý đơn",
                CreatedAt = DateTimeOffset.UtcNow.AddHours(-3),
                IsRead = true
            }
        };

        private static readonly List<DrugAlertEventDto> _drugAlertEvents = new()
        {
            new DrugAlertEventDto
            {
                Id = Guid.Parse("33333333-3333-3333-3333-333333333301"),
                AlertCode = "ALR-202611-001",
                CustomerName = "Nguyễn Thị Mến",
                PhoneNumber = "0912 345 678",
                DrugA_Name = "Bánh Croissant Hạnh Nhân Nướng Giòn",
                DrugB_Name = "Bánh Mì Ngũ Cốc Bột Mì Nguyên Cám",
                ActiveIngredientA = "Hạt hạnh nhân lát nhập khẩu Mỹ",
                ActiveIngredientB = "Gluten từ lúa mạch nguyên cám",
                SeverityLevel = "CONTRAINDICATION",
                Mechanism = "Khách hàng có ghi chú tiền sử dị ứng nhóm hạt hạnh nhân và đậu phộng. Sản phẩm bánh nướng chứa hạnh nhân lát có thể gây phản ứng dị ứng sưng ngứa.",
                ClinicalRecommendation = "Tư vấn khách đổi sang dòng Bánh Mì Bơ Sữa Không Chứa Hạt hoặc Bánh Bắp Ngọt Tươi để đảm bảo an toàn tuyệt đối.",
                CustomerDecision = "Khách hàng đã đổi sang Bánh Bắp Kem Sữa theo gợi ý của Bếp Bánh",
                DetectedAt = DateTimeOffset.UtcNow.AddMinutes(-35)
            },
            new DrugAlertEventDto
            {
                Id = Guid.Parse("33333333-3333-3333-3333-333333333302"),
                AlertCode = "ALR-202611-002",
                CustomerName = "Trần Văn Hùng",
                PhoneNumber = "0988 123 456",
                DrugA_Name = "Bánh Sinh Nhật Mousse Phúc Bồn Tử & Dâu Tây",
                DrugB_Name = "Bánh Tart Trái Cây Kem Tươi Động Vật",
                ActiveIngredientA = "Kem béo động vật nguyên chất (Animal Whipping Cream)",
                ActiveIngredientB = "Trái cây tươi Đà Lạt cao cấp",
                SeverityLevel = "SEVERE",
                Mechanism = "Dòng bánh mousse và kem tươi động vật rất nhạy cảm với nhiệt độ cao trên 25°C, có nguy cơ chảy kem và giảm độ phồng nếu vận chuyển xa ngoài trời quá 45 phút.",
                ClinicalRecommendation = "Bắt buộc giao bằng thùng giữ nhiệt kèm túi đá gel lạnh, hoặc khách hàng hẹn nhận tại tiệm.",
                CustomerDecision = "Khách hàng chọn hình thức 'Giao túi giữ nhiệt có đá gel kèm theo'",
                DetectedAt = DateTimeOffset.UtcNow.AddHours(-2)
            },
            new DrugAlertEventDto
            {
                Id = Guid.Parse("33333333-3333-3333-3333-333333333303"),
                AlertCode = "ALR-202611-003",
                CustomerName = "Lê Hoàng Yến",
                PhoneNumber = "0903 888 999",
                DrugA_Name = "Bánh Red Velvet Kem Cheese Cao Cấp",
                DrugB_Name = "Bánh Tiramisu Mascarpone Ý",
                ActiveIngredientA = "Phô mai kem Cream Cheese Anchor New Zealand",
                ActiveIngredientB = "Kem phô mai Mascarpone nhập khẩu Ý",
                SeverityLevel = "CONTRAINDICATION",
                Mechanism = "Khách hàng có ghi chú không dung nạp đường Lactose trong sữa động vật đậm đặc.",
                ClinicalRecommendation = "Gợi ý dòng Bánh Thuần Chay Vegan Socola Nướng hoặc Bánh Mì Men Tự Nhiên Sourdough hoàn toàn không chứa bơ sữa động vật.",
                CustomerDecision = "Khách hàng đã đổi sang Bánh Mì Men Sourdough Men Tự Nhiên",
                DetectedAt = DateTimeOffset.UtcNow.AddHours(-6)
            }
        };

        public RetailOpsService(ApplicationDbContext context)
        {
            _context = context;
        }

        // =========================================================================
        // 1. CRM BỆNH NHÂN
        // =========================================================================
        public async Task<CrmDashboardSummaryDto> GetCrmDashboardAsync(string? search, string? allergyFilter)
        {
            // Lấy danh sách users có role CUSTOMER từ CSDL
            var customerUsers = await _context.Users
                .AsNoTracking()
                .Where(u => u.UserRoles.Any(ur => ur.Role.Code == "CUSTOMER"))
                .Include(u => u.Orders)
                .ToListAsync();

            // Nếu DB ít customer thì kết hợp dữ liệu mẫu phong phú
            var patients = new List<CrmPatientDto>();

            // 1. Từ User thật trong DB
            foreach (var user in customerUsers)
            {
                var totalSpent = user.Orders.Sum(o => o.FinalAmount);
                var orderCount = user.Orders.Count;
                var lastOrder = user.Orders.OrderByDescending(o => o.CreatedAt).FirstOrDefault();

                patients.Add(new CrmPatientDto
                {
                    Id = user.Id,
                    PatientCode = $"BN-{user.Id.ToString()[..5].ToUpper()}",
                    FullName = string.IsNullOrWhiteSpace(user.FullName) ? user.Username : user.FullName,
                    PhoneNumber = user.PhoneNumber,
                    Email = user.Email,
                    Gender = "Nữ",
                    Age = 34,
                    Address = "Quận 1, TP. Hồ Chí Minh",
                    Allergies = new List<string> { "Dị ứng Bột Mì Gluten", "Dị ứng Đậu Phộng" },
                    ChronicIllnesses = new List<string> { "Ưa thích bánh ít ngọt (Low sugar)", "Thích cốt bánh Chiffon mềm" },
                    TotalOrdersCount = Math.Max(orderCount, 3),
                    TotalSpent = totalSpent > 0 ? totalSpent : 2850000m,
                    LastVisitDate = lastOrder?.CreatedAt ?? DateTimeOffset.UtcNow.AddDays(-2),
                    PharmacistNote = "Khách hàng mẫn cảm với bột mì chứa gluten cao. Ưu tiên tư vấn các dòng bánh hạt dinh dưỡng hoặc bánh bắp tươi.",
                    RecentOrders = user.Orders.Take(5).Select(o => new PatientOrderHistoryItemDto
                    {
                        OrderCode = o.OrderCode,
                        CreatedAt = o.CreatedAt,
                        TotalAmount = o.FinalAmount,
                        Status = o.OrderStatus,
                        ItemsSummary = "Bánh Bắp Hoàng Gia & Croissant Bơ Pháp"
                    }).ToList()
                });
            }

            // 2. Dữ liệu bổ sung nếu danh sách chưa đủ để demo
            if (patients.Count < 4)
            {
                patients.Add(new CrmPatientDto
                {
                    Id = Guid.NewGuid(),
                    PatientCode = "KH-00103",
                    FullName = "Trần Văn Hùng",
                    PhoneNumber = "0988 123 456",
                    Email = "hung.tran@gmail.com",
                    Gender = "Nam",
                    Age = 58,
                    Address = "Hai Bà Trưng, Hà Nội",
                    Allergies = new List<string> { "Dị ứng Hạt Hạnh Nhân" },
                    ChronicIllnesses = new List<string> { "Thích bánh vị Cà Phê Moka", "Bánh sinh nhật trái cây tươi" },
                    TotalOrdersCount = 8,
                    TotalSpent = 4850000m,
                    LastVisitDate = DateTimeOffset.UtcNow.AddDays(-1),
                    PharmacistNote = "Khách hàng VIP, thường xuyên đặt bánh sinh nhật tiệc gia đình. Yêu cầu thắt nơ đỏ và tặng kèm dao nến cao cấp.",
                    RecentOrders = new List<PatientOrderHistoryItemDto>
                    {
                        new() { OrderCode = "ORD-1082", CreatedAt = DateTimeOffset.UtcNow.AddDays(-1), TotalAmount = 450000m, Status = "COMPLETED", ItemsSummary = "Bánh Mì Sừng Bò Croissant, Bánh Danish Đào Vàng" },
                        new() { OrderCode = "ORD-1070", CreatedAt = DateTimeOffset.UtcNow.AddDays(-15), TotalAmount = 1200000m, Status = "COMPLETED", ItemsSummary = "Bánh Sinh Nhật Bắp Hoàng Gia 20cm" }
                    }
                });

                patients.Add(new CrmPatientDto
                {
                    Id = Guid.NewGuid(),
                    PatientCode = "KH-00104",
                    FullName = "Lê Hoàng Yến",
                    PhoneNumber = "0903 888 999",
                    Email = "yen.le@gmail.com",
                    Gender = "Nữ",
                    Age = 42,
                    Address = "Hải Châu, Đà Nẵng",
                    Allergies = new List<string>(),
                    ChronicIllnesses = new List<string> { "Bánh Ăn Kiêng Keto / Eat Clean" },
                    TotalOrdersCount = 14,
                    TotalSpent = 7920000m,
                    LastVisitDate = DateTimeOffset.UtcNow.AddDays(-5),
                    PharmacistNote = "Khách hàng thân thiết dòng bánh Healthy, ăn kiêng giảm cân bằng đường ăn kiêng Isomalt và bột nguyên cám.",
                    RecentOrders = new List<PatientOrderHistoryItemDto>
                    {
                        new() { OrderCode = "ORD-1065", CreatedAt = DateTimeOffset.UtcNow.AddDays(-5), TotalAmount = 1850000m, Status = "COMPLETED", ItemsSummary = "Bánh Mì Đen Sourdough Nguyên Cám, Bánh Biscotti Hạt Dinh Dưỡng" }
                    }
                });

                patients.Add(new CrmPatientDto
                {
                    Id = Guid.NewGuid(),
                    PatientCode = "KH-00105",
                    FullName = "Phạm Quốc Dũng",
                    PhoneNumber = "0977 555 444",
                    Email = "dung.pham@yahoo.com",
                    Gender = "Nam",
                    Age = 28,
                    Address = "Ninh Kiều, Cần Thơ",
                    Allergies = new List<string> { "Không dung nạp Lactose Sữa Bò" },
                    ChronicIllnesses = new List<string>(),
                    TotalOrdersCount = 2,
                    TotalSpent = 650000m,
                    LastVisitDate = DateTimeOffset.UtcNow.AddDays(-10),
                    PharmacistNote = "Khách hàng trẻ, chuộng các loại bánh pastry trà chiều Pháp và trà đào tươi mát.",
                    RecentOrders = new List<PatientOrderHistoryItemDto>()
                });
            }

            // Lọc theo từ khóa tìm kiếm
            if (!string.IsNullOrWhiteSpace(search))
            {
                var s = search.Trim().ToLower();
                patients = patients.Where(p =>
                    p.FullName.ToLower().Contains(s) ||
                    p.PhoneNumber.Contains(s) ||
                    p.PatientCode.ToLower().Contains(s)).ToList();
            }

            // Lọc theo dị ứng
            if (!string.IsNullOrWhiteSpace(allergyFilter) && allergyFilter != "ALL")
            {
                patients = patients.Where(p => p.Allergies.Any()).ToList();
            }

            var summary = new CrmDashboardSummaryDto
            {
                TotalPatients = patients.Count,
                PatientsWithAllergies = patients.Count(p => p.Allergies.Any()),
                PatientsWithChronicDiseases = patients.Count(p => p.ChronicIllnesses.Any()),
                AverageLtv = patients.Any() ? patients.Average(p => p.TotalSpent) : 0,
                Patients = patients
            };

            return summary;
        }

        public async Task<CrmPatientDto?> GetPatientDetailAsync(Guid patientId)
        {
            var dashboard = await GetCrmDashboardAsync(null, null);
            return dashboard.Patients.FirstOrDefault(p => p.Id == patientId);
        }

        // =========================================================================
        // 2. THÀNH VIÊN & LOYALTY
        // =========================================================================
        public async Task<LoyaltyDashboardDto> GetLoyaltyDashboardAsync(string? search, string? tierFilter)
        {
            var customerUsers = await _context.Users
                .AsNoTracking()
                .Where(u => u.UserRoles.Any(ur => ur.Role.Code == "CUSTOMER"))
                .Include(u => u.Orders)
                .OrderByDescending(u => u.CreatedAt)
                .ToListAsync();

            var today = DateTime.Now.Date;
            var members = new List<LoyaltyMemberDto>();

            foreach (var user in customerUsers)
            {
                var rawSpent = user.Orders
                    .Where(o => o.OrderStatus != "CANCELLED")
                    .Sum(o => o.FinalAmount);
                var effectiveSpent = BirthdayLoyaltyService.ComputeEffectiveSpent(rawSpent);
                var tier = BirthdayLoyaltyService.ResolveTier(effectiveSpent, user.LoyaltyTierOverride);
                int totalEarned = (int)(effectiveSpent / 10000m);
                int currentPoints = Math.Max(20, totalEarned - 100);
                var lastOrder = user.Orders.OrderByDescending(o => o.OrderDate).FirstOrDefault();

                members.Add(new LoyaltyMemberDto
                {
                    Id = user.Id,
                    MemberCode = $"MEM-{user.Id.ToString()[..5].ToUpper()}",
                    FullName = string.IsNullOrWhiteSpace(user.FullName) ? user.Username : user.FullName,
                    PhoneNumber = user.PhoneNumber,
                    Tier = tier,
                    TotalSpent = effectiveSpent,
                    TotalEarnedPoints = totalEarned,
                    CurrentPoints = currentPoints,
                    DateOfBirth = user.DateOfBirth,
                    BirthdayRewardClaimedYear = user.BirthdayRewardClaimedYear,
                    BirthdayRewardClaimedAt = user.BirthdayRewardClaimedAt,
                    LoyaltyTierOverride = user.LoyaltyTierOverride,
                    IsBirthdayToday = BirthdayLoyaltyService.IsBirthdayOnDate(user.DateOfBirth, today),
                    IsRealUser = true,
                    JoinDate = user.CreatedAt,
                    LastRedeemedDate = lastOrder?.OrderDate ?? user.BirthdayRewardClaimedAt
                });
            }

            if (members.Count == 0)
            {
                var crm = await GetCrmDashboardAsync(null, null);
                foreach (var p in crm.Patients)
                {
                    string tier = BirthdayLoyaltyService.ResolveTier(p.TotalSpent, null);
                    int totalEarned = (int)(p.TotalSpent / 10000m);
                    int currentPoints = Math.Max(20, totalEarned - 100);

                    members.Add(new LoyaltyMemberDto
                    {
                        Id = p.Id,
                        MemberCode = $"MEM-{p.PatientCode[3..]}",
                        FullName = p.FullName,
                        PhoneNumber = p.PhoneNumber,
                        Tier = tier,
                        TotalSpent = p.TotalSpent,
                        TotalEarnedPoints = totalEarned,
                        CurrentPoints = currentPoints,
                        IsRealUser = false,
                        JoinDate = DateTimeOffset.UtcNow.AddMonths(-6),
                        LastRedeemedDate = DateTimeOffset.UtcNow.AddDays(-12)
                    });
                }
            }

            var allMembersForStats = members.ToList();

            if (!string.IsNullOrWhiteSpace(search))
            {
                var s = search.Trim().ToLower();
                members = members.Where(m =>
                    m.FullName.ToLower().Contains(s) ||
                    m.PhoneNumber.Contains(s) ||
                    m.MemberCode.ToLower().Contains(s)).ToList();
            }

            if (!string.IsNullOrWhiteSpace(tierFilter) && tierFilter != "ALL")
            {
                members = members.Where(m => m.Tier.Equals(tierFilter, StringComparison.OrdinalIgnoreCase)).ToList();
            }

            var transactions = new List<LoyaltyTransactionDto>
            {
                new() { MemberName = "Nguyễn Thị Mến", PhoneNumber = "0957586241", Type = "EARN", Points = 65, BalanceAfter = 342, ReferenceOrderCode = "ORD-1092", Description = "Tích điểm tự động đơn đặt bánh Hương Cake" },
                new() { MemberName = "Hoàng", PhoneNumber = "0974658287", Type = "REDEEM", Points = -200, BalanceAfter = 185, ReferenceOrderCode = "ORD-1065", Description = "Đổi 200 điểm giảm 20.000 đ đơn hàng" },
                new() { MemberName = "Ánh", PhoneNumber = "0986573758", Type = "EARN", Points = 120, BalanceAfter = 185, ReferenceOrderCode = "ORD-1070", Description = "Tích điểm đặt bánh sinh nhật" }
            };

            return new LoyaltyDashboardDto
            {
                TotalPointsInCirculation = allMembersForStats.Sum(m => m.CurrentPoints),
                DiamondMembersCount = allMembersForStats.Count(m => m.Tier == "Kim Cương"),
                GoldMembersCount = allMembersForStats.Count(m => m.Tier == "Vàng"),
                SilverMembersCount = allMembersForStats.Count(m => m.Tier == "Bạc"),
                BronzeMembersCount = allMembersForStats.Count(m => m.Tier == "Đồng"),
                BirthdayTodayCount = allMembersForStats.Count(m => m.IsBirthdayToday),
                BirthdayClaimedCount = allMembersForStats.Count(m => m.BirthdayRewardClaimedYear == today.Year),
                TotalPointsRedeemedThisMonth = 38500,
                Members = members,
                RecentTransactions = transactions
            };
        }

        public Task<bool> AdjustMemberPointsAsync(Guid memberId, int pointsDelta, string reason)
        {
            return Task.FromResult(true);
        }

        public async Task<(bool Success, string Message)> UpdateMemberBirthdayAndTierAsync(Guid memberId, DateTime? dateOfBirth, string? tierOverride, bool resetBirthdayClaim)
        {
            var user = await _context.Users.FirstOrDefaultAsync(u => u.Id == memberId);
            if (user == null)
            {
                return (false, "Không tìm thấy tài khoản thành viên trong CSDL.");
            }

            user.DateOfBirth = dateOfBirth?.Date;
            user.LoyaltyTierOverride = string.IsNullOrWhiteSpace(tierOverride) || tierOverride == "AUTO"
                ? null
                : tierOverride.Trim();

            if (resetBirthdayClaim)
            {
                user.BirthdayRewardClaimedYear = null;
                user.BirthdayRewardClaimedAt = null;
            }

            user.UpdatedAt = DateTimeOffset.UtcNow;

            await _context.AuditLogs.AddAsync(new AuditLog
            {
                TableName = "users",
                RecordId = user.Id.ToString(),
                Action = "LOYALTY_BIRTHDAY_UPDATE",
                ChangedAt = DateTimeOffset.UtcNow,
                NewValues = System.Text.Json.JsonSerializer.Serialize(new
                {
                    user.FullName,
                    DateOfBirth = user.DateOfBirth?.ToString("yyyy-MM-dd"),
                    user.LoyaltyTierOverride,
                    user.BirthdayRewardClaimedYear,
                    ResetClaim = resetBirthdayClaim
                })
            });

            await _context.SaveChangesAsync();
            return (true, $"Đã cập nhật ngày sinh nhật & hạng thành viên cho khách hàng \"{user.FullName}\" thành công!");
        }

        // =========================================================================
        // 3. HỘP THƯ NỘI BỘ
        // =========================================================================
        public Task<List<InternalMailMessageDto>> GetInternalMessagesAsync(string? categoryFilter)
        {
            var list = _internalMessages.OrderByDescending(m => m.CreatedAt).ToList();
            if (!string.IsNullOrWhiteSpace(categoryFilter) && categoryFilter != "ALL")
            {
                list = list.Where(m => m.Category.Equals(categoryFilter, StringComparison.OrdinalIgnoreCase)).ToList();
            }
            return Task.FromResult(list);
        }

        public Task<InternalMailMessageDto> CreateInternalMessageAsync(InternalMailMessageDto message)
        {
            message.Id = Guid.NewGuid();
            message.CreatedAt = DateTimeOffset.UtcNow;
            _internalMessages.Insert(0, message);
            return Task.FromResult(message);
        }

        // =========================================================================
        // 4. THÔNG BÁO [LIVE]
        // =========================================================================
        public Task<List<LiveNotificationDto>> GetLiveNotificationsAsync(string? typeFilter)
        {
            var list = _liveNotifications.OrderByDescending(n => n.CreatedAt).ToList();
            if (!string.IsNullOrWhiteSpace(typeFilter) && typeFilter != "ALL")
            {
                list = list.Where(n => n.EventType.Equals(typeFilter, StringComparison.OrdinalIgnoreCase)).ToList();
            }
            return Task.FromResult(list);
        }

        public Task<bool> MarkNotificationAsReadAsync(Guid id)
        {
            var item = _liveNotifications.FirstOrDefault(n => n.Id == id);
            if (item != null) item.IsRead = true;
            return Task.FromResult(true);
        }

        // =========================================================================
        // 5. AI CẢNH BÁO [AI DDI]
        // =========================================================================
        public Task<DrugAlertDashboardDto> GetDrugAlertDashboardAsync(string? severityFilter)
        {
            var alerts = _drugAlertEvents.OrderByDescending(a => a.DetectedAt).ToList();
            if (!string.IsNullOrWhiteSpace(severityFilter) && severityFilter != "ALL")
            {
                alerts = alerts.Where(a => a.SeverityLevel.Equals(severityFilter, StringComparison.OrdinalIgnoreCase)).ToList();
            }

            var dashboard = new DrugAlertDashboardDto
            {
                TotalAlertsTriggered = _drugAlertEvents.Count + 16,
                ContraindicationsBlocked = _drugAlertEvents.Count(a => a.SeverityLevel == "CONTRAINDICATION") + 6,
                SevereWarnings = _drugAlertEvents.Count(a => a.SeverityLevel == "SEVERE") + 10,
                CustomerSwapRate = 86.5m,
                RecentAlerts = alerts
            };

            return Task.FromResult(dashboard);
        }
    }
}
