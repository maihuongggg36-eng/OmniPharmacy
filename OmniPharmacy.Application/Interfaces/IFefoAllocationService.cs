using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using OmniPharmacy.Application.DTOs;

namespace OmniPharmacy.Application.Interfaces
{
    public interface IFefoAllocationService
    {
        /// <summary>
        /// Phân bổ tồn kho theo thuật toán FEFO với Khóa bi quan (Pessimistic Locking UPDLOCK, ROWLOCK)
        /// Tự động tách dòng (Line Splitting) nếu 1 lô không đủ số lượng.
        /// </summary>
        Task<List<AllocatedBatchResultDto>> AllocateStockAsync(Guid medicineId, int requestedBaseQty);

        /// <summary>
        /// Giải phóng số lượng đã giữ chỗ (Reserved Quantity) khi hủy giỏ hàng hoặc đơn hết hạn
        /// </summary>
        Task ReleaseReservationAsync(List<AllocatedBatchResultDto> allocations);

        /// <summary>
        /// Thực trừ tồn kho chính thức (Remaining Quantity & Reserved Quantity) khi đơn hoàn tất thanh toán/xuất kho
        /// </summary>
        Task CommitStockDeductionAsync(Guid orderId);

        /// <summary>
        /// Lấy dữ liệu ma trận giám sát FEFO toàn kho theo chuẩn GPP
        /// </summary>
        Task<FefoMatrixSummaryDto> GetFefoMatrixAsync(string? searchTerm = null, string? status = null, string? severity = null);

        /// <summary>
        /// Khóa lô cách ly khẩn cấp (Quarantine) do nghi ngờ chất lượng hoặc có lệnh thu hồi
        /// </summary>
        Task<bool> QuarantineBatchAsync(Guid batchId, string? reason, Guid updatedBy);

        /// <summary>
        /// Khôi phục trạng thái hoạt động bình thường (ACTIVE) cho lô sau kiểm định
        /// </summary>
        Task<bool> ActivateBatchAsync(Guid batchId, Guid updatedBy);

        /// <summary>
        /// Lập phiếu xuất hủy GPP đối với lô đã hết hạn hoặc hư hỏng
        /// </summary>
        Task<bool> DisposeExpiredBatchAsync(Guid batchId, string reason, Guid updatedBy);

        /// <summary>
        /// Thiết lập chính sách giảm giá kích cầu xả hàng cho lô cận hạn (30 - 90 ngày)
        /// </summary>
        Task<bool> ApplyNearExpiryDiscountAsync(Guid batchId, decimal discountPercent, Guid updatedBy);
    }
}
