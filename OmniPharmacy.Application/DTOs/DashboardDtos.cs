using System;
using System.Collections.Generic;

namespace OmniPharmacy.Application.DTOs
{
    public class DashboardViewModel
    {
        public int TotalMedicines { get; set; }
        public int TodayOrdersCount { get; set; }
        public decimal TodayRevenue { get; set; }
        public int ExpiringSoonBatchesCount { get; set; }
        public int LowStockCount { get; set; }
        public List<DailyRevenueDto> RevenueChart { get; set; } = new();
        public List<RecentOrderDto> RecentOrders { get; set; } = new();
    }

    public class DailyRevenueDto
    {
        public string DateLabel { get; set; } = string.Empty;
        public decimal Revenue { get; set; }
        public int OrdersCount { get; set; }
    }

    public class RecentOrderDto
    {
        public Guid Id { get; set; }
        public string OrderCode { get; set; } = string.Empty;
        public string CustomerName { get; set; } = string.Empty;
        public DateTimeOffset OrderDate { get; set; }
        public decimal FinalAmount { get; set; }
        public string PaymentStatus { get; set; } = string.Empty;
        public string OrderStatus { get; set; } = string.Empty;
        public string Channel { get; set; } = string.Empty;
    }
}
