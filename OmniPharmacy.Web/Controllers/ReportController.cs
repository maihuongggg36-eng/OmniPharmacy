using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using OmniPharmacy.Application.DTOs;
using OmniPharmacy.Infrastructure.Data;
using OmniPharmacy.Web.Authorization;

namespace OmniPharmacy.Web.Controllers
{
    /// <summary>
    /// Thống kê bán hàng (doanh thu, đơn hàng, hạn dùng). Thuộc nghiệp vụ nhà thuốc,
    /// dành cho người được cấp quyền REPORT:VIEW (vd: Dược sĩ) - không phải việc của Quản trị viên hệ thống.
    /// </summary>
    [Authorize]
    [HasPermission("REPORT:VIEW")]
    public class ReportController : Controller
    {
        private readonly ApplicationDbContext _context;

        public ReportController(ApplicationDbContext context)
        {
            _context = context;
        }

        // =========================================================================
        // GET: /Report/Dashboard
        // =========================================================================
        public async Task<IActionResult> Dashboard()
        {
            var now = DateTimeOffset.UtcNow;
            var todayStart = new DateTimeOffset(now.Year, now.Month, now.Day, 0, 0, 0, TimeSpan.Zero);
            var thirtyDaysFromNow = DateTime.UtcNow.Date.AddDays(30);
            var todayDate = DateTime.UtcNow.Date;

            // 1. Tổng số thuốc đang kinh doanh
            var totalMedicines = await _context.Medicines.CountAsync(m => m.IsActive);

            // 2. Đơn hàng hôm nay & Doanh thu hôm nay
            var todayOrders = await _context.Orders
                .Where(o => o.OrderDate >= todayStart)
                .ToListAsync();

            var todayOrdersCount = todayOrders.Count;
            var todayRevenue = todayOrders
                .Where(o => o.PaymentStatus == "PAID" || o.OrderStatus == "COMPLETED")
                .Sum(o => o.FinalAmount);

            // 3. Số lô thuốc sắp hết hạn trong 30 ngày (vẫn còn hàng)
            var expiringSoonBatchesCount = await _context.MedicineBatches
                .CountAsync(b => b.ExpDate <= thirtyDaysFromNow && b.ExpDate >= todayDate && b.RemainingQuantity > 0 && b.Status == "ACTIVE");

            // 4. Biểu đồ doanh thu 7 ngày gần nhất (1 query duy nhất thay vì 7 queries)
            var sevenDaysAgo = todayStart.AddDays(-6);
            var pastWeekOrders = await _context.Orders
                .AsNoTracking()
                .Where(o => o.OrderDate >= sevenDaysAgo && (o.PaymentStatus == "PAID" || o.OrderStatus == "COMPLETED"))
                .Select(o => new { o.OrderDate, o.FinalAmount })
                .ToListAsync();

            var revenueChart = new List<DailyRevenueDto>();
            for (int i = 6; i >= 0; i--)
            {
                var dayStart = todayStart.AddDays(-i);
                var dayEnd = dayStart.AddDays(1);

                var dayOrders = pastWeekOrders
                    .Where(o => o.OrderDate >= dayStart && o.OrderDate < dayEnd)
                    .ToList();

                revenueChart.Add(new DailyRevenueDto
                {
                    DateLabel = dayStart.ToString("dd/MM"),
                    Revenue = dayOrders.Sum(o => o.FinalAmount),
                    OrdersCount = dayOrders.Count
                });
            }

            // 5. Danh sách 5 đơn hàng gần nhất
            var recentOrders = await _context.Orders
                .Include(o => o.Customer)
                .OrderByDescending(o => o.OrderDate)
                .Take(5)
                .Select(o => new RecentOrderDto
                {
                    Id = o.Id,
                    OrderCode = o.OrderCode,
                    CustomerName = o.Customer != null ? o.Customer.FullName : "Khách lẻ (Tại quầy)",
                    OrderDate = o.OrderDate,
                    FinalAmount = o.FinalAmount,
                    PaymentStatus = o.PaymentStatus,
                    OrderStatus = o.OrderStatus,
                    Channel = o.Channel
                })
                .ToListAsync();

            var model = new DashboardViewModel
            {
                TotalMedicines = totalMedicines,
                TodayOrdersCount = todayOrdersCount,
                TodayRevenue = todayRevenue,
                ExpiringSoonBatchesCount = expiringSoonBatchesCount,
                RevenueChart = revenueChart,
                RecentOrders = recentOrders
            };

            return View(model);
        }
    }
}

