using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using OmniPharmacy.Application.DTOs;
using OmniPharmacy.Application.Interfaces;
using OmniPharmacy.Infrastructure.Data;

namespace OmniPharmacy.Infrastructure.Services
{
    public class BirthdayLoyaltyService : IBirthdayLoyaltyService
    {
        private readonly ApplicationDbContext _context;

        public BirthdayLoyaltyService(ApplicationDbContext context)
        {
            _context = context;
        }

        public static decimal ComputeEffectiveSpent(decimal rawOrdersTotal)
        {
            return rawOrdersTotal > 0m ? rawOrdersTotal : 2850000m;
        }

        public static string ResolveTier(decimal totalSpent, string? tierOverride)
        {
            if (!string.IsNullOrWhiteSpace(tierOverride))
            {
                return tierOverride.Trim() switch
                {
                    "Kim Cương" or "DIAMOND" => "Kim Cương",
                    "Vàng" or "GOLD" => "Vàng",
                    "Bạc" or "SILVER" => "Bạc",
                    "Đồng" or "BRONZE" => "Đồng",
                    _ => tierOverride.Trim()
                };
            }

            return totalSpent switch
            {
                >= 5000000m => "Kim Cương",
                >= 3000000m => "Vàng",
                >= 1000000m => "Bạc",
                _ => "Đồng"
            };
        }

        public static string ToTierCode(string tier) => tier switch
        {
            "Kim Cương" => "DIAMOND",
            "Vàng" => "GOLD",
            "Bạc" => "SILVER",
            _ => "BRONZE"
        };

        public static bool IsBirthdayOnDate(DateTime? dob, DateTime date)
        {
            if (!dob.HasValue) return false;
            if (dob.Value.Month == 2 && dob.Value.Day == 29 && !DateTime.IsLeapYear(date.Year))
            {
                return date.Month == 2 && date.Day == 28;
            }
            return dob.Value.Month == date.Month && dob.Value.Day == date.Day;
        }

        public static int? ComputeDaysUntilBirthday(DateTime? dob, DateTime today)
        {
            if (!dob.HasValue) return null;
            int day = dob.Value.Day;
            int month = dob.Value.Month;
            int year = today.Year;
            if (month == 2 && day == 29 && !DateTime.IsLeapYear(year)) day = 28;

            var nextBday = new DateTime(year, month, day);
            if (nextBday < today.Date)
            {
                year++;
                day = (dob.Value.Month == 2 && dob.Value.Day == 29 && !DateTime.IsLeapYear(year)) ? 28 : dob.Value.Day;
                nextBday = new DateTime(year, month, day);
            }
            return (nextBday - today.Date).Days;
        }

        public async Task<BirthdayPrivilegeDto> EvaluateForUserAsync(
            Guid? userId,
            decimal orderSubTotal,
            string? preferredChoice = null,
            Guid? preferredGiftMedicineId = null,
            Guid? preferredGiftUnitId = null)
        {
            if (!userId.HasValue || userId.Value == Guid.Empty)
            {
                return new BirthdayPrivilegeDto
                {
                    IsAuthenticated = false,
                    BenefitHeadline = "Đăng nhập để kiểm tra ưu đãi sinh nhật thành viên",
                    BenefitSubtext = "Hạng Bạc giảm 50K hoặc tặng bánh bất kỳ • Hạng Vàng trở lên giảm 40% đơn hàng."
                };
            }

            var user = await _context.Users
                .AsNoTracking()
                .Include(u => u.Orders)
                .FirstOrDefaultAsync(u => u.Id == userId.Value);

            if (user == null)
            {
                return new BirthdayPrivilegeDto { IsAuthenticated = false };
            }

            var today = DateTime.Now.Date;
            var rawSpent = user.Orders
                .Where(o => o.OrderStatus != "CANCELLED")
                .Sum(o => o.FinalAmount);
            var effectiveSpent = ComputeEffectiveSpent(rawSpent);
            var tier = ResolveTier(effectiveSpent, user.LoyaltyTierOverride);
            var tierCode = ToTierCode(tier);

            var isBirthdayToday = IsBirthdayOnDate(user.DateOfBirth, today);
            var alreadyClaimed = user.BirthdayRewardClaimedYear == today.Year;
            var daysUntil = ComputeDaysUntilBirthday(user.DateOfBirth, today);

            var (nextTierName, nextThreshold) = tierCode switch
            {
                "BRONZE" => ("Hạng Bạc", 1000000m),
                "SILVER" => ("Hạng Vàng", 3000000m),
                "GOLD" => ("Hạng Kim Cương", 5000000m),
                _ => ((string?)null, 0m)
            };
            var amountToNext = nextTierName != null ? Math.Max(0m, nextThreshold - effectiveSpent) : 0m;

            var result = new BirthdayPrivilegeDto
            {
                IsAuthenticated = true,
                UserId = user.Id,
                CustomerName = string.IsNullOrWhiteSpace(user.FullName) ? user.Username : user.FullName,
                Tier = tier,
                TierCode = tierCode,
                TotalSpent = effectiveSpent,
                DateOfBirth = user.DateOfBirth,
                IsBirthdayToday = isBirthdayToday,
                AlreadyClaimedThisYear = alreadyClaimed,
                ClaimedYear = user.BirthdayRewardClaimedYear,
                ClaimedAt = user.BirthdayRewardClaimedAt,
                DaysUntilBirthday = daysUntil,
                NextTierName = nextTierName,
                AmountToNextTier = amountToNext
            };

            // Hạng Đồng: chưa có đặc quyền sinh nhật
            if (tierCode == "BRONZE")
            {
                result.IsEligibleToday = false;
                result.SelectedChoice = "NONE";
                result.BenefitHeadline = "Đặc quyền sinh nhật mở khóa từ Hạng Bạc";
                result.BenefitSubtext = $"Chi tiêu thêm {amountToNext:N0} đ để lên Hạng Bạc và nhận quà sinh nhật (giảm 50K hoặc tặng bánh miễn phí).";
                return result;
            }

            // Chưa cập nhật ngày sinh
            if (!user.DateOfBirth.HasValue)
            {
                result.IsEligibleToday = false;
                result.SelectedChoice = "NONE";
                result.BenefitHeadline = tierCode == "SILVER"
                    ? "Cập nhật ngày sinh để nhận ngay 50.000đ hoặc Bánh Tặng Miễn Phí"
                    : $"Cập nhật ngày sinh để nhận ưu đãi Sinh Nhật Hạng {tier} (-40%)";
                result.BenefitSubtext = "Thêm ngày sinh nhật trong Hồ sơ cá nhân để hệ thống tự động áp dụng ưu đãi khi đặt bánh.";
                return result;
            }

            // Đã dùng 1 lần trong năm nay -> Hết hạn
            if (alreadyClaimed)
            {
                result.IsEligibleToday = false;
                result.SelectedChoice = "NONE";
                result.BenefitHeadline = $"Ưu đãi sinh nhật năm {today.Year} đã sử dụng (1/1 lần)";
                result.BenefitSubtext = user.BirthdayRewardClaimedAt.HasValue
                    ? $"Đã áp dụng lúc {user.BirthdayRewardClaimedAt.Value.ToLocalTime():dd/MM/yyyy HH:mm}. Đặc quyền đã hết hiệu lực và sẽ làm mới vào sinh nhật năm {today.Year + 1}."
                    : $"Đặc quyền sinh nhật năm {today.Year} đã hết hiệu lực và sẽ làm mới vào năm sau.";
                return result;
            }

            // Chưa tới ngày sinh nhật hôm nay
            if (!isBirthdayToday)
            {
                result.IsEligibleToday = false;
                result.SelectedChoice = "NONE";
                result.BenefitHeadline = tierCode == "SILVER"
                    ? "Quà Sinh Nhật Hạng Bạc: Giảm 50.000đ hoặc Tặng 1 bánh bất kỳ"
                    : $"Đặc Quyền Sinh Nhật Hạng {tier}: Giảm ngay 40% giá trị đơn hàng";
                result.BenefitSubtext = daysUntil.HasValue
                    ? $"Còn {daysUntil.Value} ngày nữa tới sinh nhật ({user.DateOfBirth.Value:dd/MM}) — áp dụng tự động 1 lần duy nhất tại giỏ hàng."
                    : "Áp dụng tự động 1 lần duy nhất đúng ngày sinh nhật khi đặt bánh.";
                return result;
            }

            // ĐỦ ĐIỀU KIỆN ÁP DỤNG HÔM NAY (Chưa dùng lần nào trong năm)
            result.IsEligibleToday = true;

            if (tierCode is "GOLD" or "DIAMOND")
            {
                result.SelectedChoice = "GOLD_40_PERCENT";
                result.BirthdayDiscountAmount = orderSubTotal > 0m ? Math.Round(orderSubTotal * 0.40m) : 0m;
                result.BenefitHeadline = $"Chúc Mừng Sinh Nhật Hạng {tier} • Giảm 40% Giá Trị Đơn Hàng";
                result.BenefitSubtext = "Hệ thống tự động áp dụng giảm 40% tiền bánh cho đơn hàng sinh nhật hôm nay (dùng 1 lần duy nhất).";
                return result;
            }

            // HẠNG BẠC: được chọn Giảm thẳng 50.000đ HOẶC Tặng 1 bánh bất kỳ (0đ)
            result.AvailableGiftCakes = await GetGiftCakeOptionsAsync();

            if (string.Equals(preferredChoice, "SILVER_FREE_CAKE", StringComparison.OrdinalIgnoreCase) && result.AvailableGiftCakes.Count > 0)
            {
                var gift = result.AvailableGiftCakes.FirstOrDefault(c =>
                    preferredGiftMedicineId.HasValue &&
                    c.MedicineId == preferredGiftMedicineId.Value &&
                    (!preferredGiftUnitId.HasValue || c.UnitId == preferredGiftUnitId.Value))
                    ?? result.AvailableGiftCakes.First();

                result.SelectedChoice = "SILVER_FREE_CAKE";
                result.SelectedGiftMedicineId = gift.MedicineId;
                result.SelectedGiftUnitId = gift.UnitId;
                result.SelectedGiftName = gift.MedicineName;
                result.SelectedGiftUnitName = gift.UnitName;
                result.SelectedGiftPrice = gift.OriginalPrice;
                result.SelectedGiftImageUrl = gift.ImageUrl;
                result.BirthdayDiscountAmount = 0m;
                result.BenefitHeadline = "Chúc Mừng Sinh Nhật Hạng Bạc • Tặng 1 Chiếc Bánh Miễn Phí";
                result.BenefitSubtext = $"Bạn đang chọn nhận miễn phí 1x {gift.MedicineName} ({gift.UnitName}) trị giá {gift.OriginalPrice:N0} đ kèm đơn hàng (dùng 1 lần duy nhất).";
            }
            else
            {
                result.SelectedChoice = "SILVER_50K";
                result.BirthdayDiscountAmount = orderSubTotal > 0m ? Math.Min(50000m, orderSubTotal) : 0m;
                result.BenefitHeadline = "Chúc Mừng Sinh Nhật Hạng Bạc • Giảm 50K hoặc Tặng Bánh Bất Kỳ";
                result.BenefitSubtext = "Đang áp dụng giảm thẳng 50.000 đ vào đơn hàng (hoặc bạn có thể đổi sang Tặng 1 bánh miễn phí bất kỳ).";

                if (result.AvailableGiftCakes.Count > 0)
                {
                    var previewGift = result.AvailableGiftCakes.First();
                    result.SelectedGiftMedicineId = previewGift.MedicineId;
                    result.SelectedGiftUnitId = previewGift.UnitId;
                    result.SelectedGiftName = previewGift.MedicineName;
                    result.SelectedGiftUnitName = previewGift.UnitName;
                    result.SelectedGiftPrice = previewGift.OriginalPrice;
                    result.SelectedGiftImageUrl = previewGift.ImageUrl;
                }
            }

            return result;
        }

        private async Task<List<GiftCakeOptionDto>> GetGiftCakeOptionsAsync()
        {
            var nowUtc = DateTime.UtcNow;
            var cakes = await _context.Medicines
                .AsNoTracking()
                .Where(m => m.IsActive && m.Units.Any() && m.Batches.Any(b => b.Status == "ACTIVE" && b.ExpDate > nowUtc && b.RemainingQuantity > 0))
                .Include(m => m.Category)
                .Include(m => m.Units)
                .Include(m => m.Batches)
                .OrderBy(m => m.Name)
                .ToListAsync();

            var options = new List<GiftCakeOptionDto>();
            foreach (var cake in cakes)
            {
                var unit = cake.Units.FirstOrDefault(u => u.IsBaseUnit)
                    ?? cake.Units.OrderBy(u => u.ConversionRate).First();

                var availBase = cake.Batches
                    .Where(b => b.Status == "ACTIVE" && b.ExpDate > nowUtc && b.RemainingQuantity > 0)
                    .Sum(b => b.RemainingQuantity);
                var conv = unit.ConversionRate > 0 ? unit.ConversionRate : 1m;
                if (Math.Floor(availBase / conv) < 1m) continue;

                options.Add(new GiftCakeOptionDto
                {
                    MedicineId = cake.Id,
                    UnitId = unit.Id,
                    MedicineName = cake.Name,
                    UnitName = unit.UnitName,
                    CategoryName = cake.Category?.Name ?? string.Empty,
                    OriginalPrice = unit.SalePrice,
                    ImageUrl = !string.IsNullOrWhiteSpace(cake.ImageUrl) ? cake.ImageUrl : "/images/medicines/medicine-default.svg"
                });
            }
            return options;
        }
    }
}
