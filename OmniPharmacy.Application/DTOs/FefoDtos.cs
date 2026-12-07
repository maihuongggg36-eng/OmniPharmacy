using System;
using System.Collections.Generic;

namespace OmniPharmacy.Application.DTOs
{
    public class AllocatedBatchResultDto
    {
        public Guid BatchId { get; set; }
        public string BatchNumber { get; set; } = string.Empty;
        public Guid MedicineId { get; set; }
        public string MedicineName { get; set; } = string.Empty;
        public decimal AllocatedQuantity { get; set; }
        public DateTime ExpDate { get; set; }
        public DateTime MfgDate { get; set; }
        public decimal PurchasePrice { get; set; }
        public int DaysUntilExpiry => (int)(ExpDate.Date - DateTime.UtcNow.Date).TotalDays;
    }

    public class BatchDetailDto
    {
        public Guid Id { get; set; }
        public Guid MedicineId { get; set; }
        public string MedicineCode { get; set; } = string.Empty;
        public string MedicineName { get; set; } = string.Empty;
        public string ActiveIngredient { get; set; } = string.Empty;
        public string CategoryName { get; set; } = string.Empty;
        public string BatchNumber { get; set; } = string.Empty;
        public DateTime MfgDate { get; set; }
        public DateTime ExpDate { get; set; }
        public int DaysRemaining => (int)(ExpDate.Date - DateTime.UtcNow.Date).TotalDays;
        public decimal InitialQuantity { get; set; }
        public decimal RemainingQuantity { get; set; }
        public decimal ReservedQuantity { get; set; }
        public decimal AvailableQuantity => Math.Max(0, RemainingQuantity - ReservedQuantity);
        public decimal PurchasePrice { get; set; }
        public string Status { get; set; } = "ACTIVE";
        public string BaseUnitName { get; set; } = "Viên";
        public decimal DiscountPercent { get; set; } = 0.00m;

        public string ExpirySeverity
        {
            get
            {
                if (Status == "EXPIRED" || DaysRemaining <= 0) return "EXPIRED";
                if (Status == "QUARANTINE") return "QUARANTINE";
                if (DaysRemaining <= 90) return "CRITICAL"; // Đỏ < 3 tháng
                if (DaysRemaining <= 180) return "WARNING"; // Vàng 3-6 tháng
                return "SAFE"; // Xanh an toàn > 6 tháng
            }
        }
    }

    public class FefoMatrixSummaryDto
    {
        public int TotalBatches { get; set; }
        public int CriticalNearExpiryCount { get; set; } // < 90 ngày (Đỏ)
        public int WarningMediumExpiryCount { get; set; } // 90 - 180 ngày (Vàng)
        public int SafeCount { get; set; } // > 180 ngày (Xanh an toàn)
        public int ExpiredCount { get; set; } // Hết hạn (Đen/Đỏ)
        public int QuarantinedCount { get; set; } // Cách ly (Cam)
        public decimal TotalActualQuantity { get; set; }
        public decimal TotalReservedQuantity { get; set; }
        public decimal TotalAvailableQuantity { get; set; }
        public List<BatchDetailDto> Batches { get; set; } = new();
    }

    public class BatchActionRequest
    {
        public Guid BatchId { get; set; }
        public string? Reason { get; set; }
        public decimal DiscountPercent { get; set; }
    }
}
