using System;
using System.Collections.Generic;

namespace OmniPharmacy.Application.DTOs
{
    // ==========================================
    // 1. BÁO CÁO LÃI LỖ P&L
    // ==========================================
    public class ProfitLossReportDto
    {
        public int Year { get; set; } = DateTime.UtcNow.Year;
        public decimal NetRevenue { get; set; }
        public decimal CogsAmount { get; set; }
        public decimal GrossProfit => NetRevenue - CogsAmount;
        public decimal GrossMarginPercent => NetRevenue > 0 ? Math.Round((GrossProfit / NetRevenue) * 100, 1) : 0;
        
        // Chi phí vận hành chuẩn GPP
        public decimal StaffExpenses { get; set; }
        public decimal ColdStorageGppExpenses { get; set; }
        public decimal FacilityDepreciation { get; set; }
        public decimal TotalOperatingExpenses => StaffExpenses + ColdStorageGppExpenses + FacilityDepreciation;

        public decimal NetProfit => GrossProfit - TotalOperatingExpenses;
        public decimal NetMarginPercent => NetRevenue > 0 ? Math.Round((NetProfit / NetRevenue) * 100, 1) : 0;

        public List<MonthlyFinancialMetricDto> MonthlyTrend { get; set; } = new();
    }

    public class MonthlyFinancialMetricDto
    {
        public string MonthLabel { get; set; } = string.Empty;
        public decimal Revenue { get; set; }
        public decimal Cogs { get; set; }
        public decimal NetProfit { get; set; }
    }

    // ==========================================
    // 2. SỔ CÁI TÀI CHÍNH
    // ==========================================
    public class LedgerTransactionDto
    {
        public Guid Id { get; set; } = Guid.NewGuid();
        public string TransactionCode { get; set; } = string.Empty;
        public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
        public string Description { get; set; } = string.Empty;
        public string FundType { get; set; } = "Tiền mặt"; // Tiền mặt, VietinBank VietQR, MBBank
        public string Type { get; set; } = "THU"; // THU, CHI
        public decimal Amount { get; set; }
        public decimal BalanceAfter { get; set; }
        public string CreatedBy { get; set; } = "Kế toán quầy";
        public string? ReferenceDoc { get; set; }
    }

    // ==========================================
    // 3. CÔNG NỢ NHÀ CUNG CẤP
    // ==========================================
    public class SupplierDebtDto
    {
        public Guid Id { get; set; } = Guid.NewGuid();
        public string SupplierCode { get; set; } = string.Empty;
        public string SupplierName { get; set; } = string.Empty;
        public string SpecializedProducts { get; set; } = string.Empty;
        public string ContactPhone { get; set; } = string.Empty;
        public decimal TotalPurchased { get; set; }
        public decimal TotalPaid { get; set; }
        public decimal RemainingDebt => TotalPurchased - TotalPaid;
        public DateTimeOffset DueDate { get; set; }
        public bool IsOverdue => DateTimeOffset.UtcNow > DueDate && RemainingDebt > 0;
        public int DaysRemaining => (int)(DueDate - DateTimeOffset.UtcNow).TotalDays;

        public string StatusBadgeClass => IsOverdue
            ? "bg-danger text-white"
            : (DaysRemaining <= 7 ? "bg-warning text-dark" : "bg-success-subtle text-success border border-success-subtle");

        public string StatusText => IsOverdue
            ? "Quá hạn thanh toán"
            : (DaysRemaining <= 7 ? $"Sắp đến hạn ({DaysRemaining} ngày)" : $"Trong hạn ({DaysRemaining} ngày)");
    }

    // ==========================================
    // 4. ĐỐI SOÁT COD
    // ==========================================
    public class CodShipmentDto
    {
        public Guid Id { get; set; } = Guid.NewGuid();
        public string TrackingCode { get; set; } = string.Empty;
        public string OrderCode { get; set; } = string.Empty;
        public string CustomerName { get; set; } = string.Empty;
        public string PhoneNumber { get; set; } = string.Empty;
        public string Carrier { get; set; } = "Viettel Post"; // Viettel Post, GHN Express
        public decimal CodAmount { get; set; }
        public decimal ShippingFee { get; set; }
        public decimal NetReceivable => CodAmount - ShippingFee;
        public string DeliveryStatus { get; set; } = "DELIVERED"; // DELIVERED, IN_TRANSIT
        public string CodStatus { get; set; } = "PENDING"; // PENDING, RECONCILED, DISCREPANCY
        public DateTimeOffset ShippedAt { get; set; } = DateTimeOffset.UtcNow.AddDays(-2);
        public DateTimeOffset? ReconciledAt { get; set; }
    }
}

