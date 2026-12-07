using System;
using System.Threading.Tasks;
using OmniPharmacy.Application.DTOs;

namespace OmniPharmacy.Application.Interfaces
{
    /// <summary>
    /// Tính toán hạng thành viên và đặc quyền ưu đãi sinh nhật tự động tại giỏ hàng / thanh toán.
    /// </summary>
    public interface IBirthdayLoyaltyService
    {
        Task<BirthdayPrivilegeDto> EvaluateForUserAsync(
            Guid? userId,
            decimal orderSubTotal,
            string? preferredChoice = null,
            Guid? preferredGiftMedicineId = null,
            Guid? preferredGiftUnitId = null);
    }
}
