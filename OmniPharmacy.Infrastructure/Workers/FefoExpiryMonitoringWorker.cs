using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using OmniPharmacy.Domain.Entities;
using OmniPharmacy.Infrastructure.Data;

namespace OmniPharmacy.Infrastructure.Workers
{
    public class FefoExpiryMonitoringWorker : BackgroundService
    {
        private readonly IServiceScopeFactory _scopeFactory;
        private readonly ILogger<FefoExpiryMonitoringWorker> _logger;
        private readonly TimeSpan _checkInterval = TimeSpan.FromHours(12);

        public FefoExpiryMonitoringWorker(
            IServiceScopeFactory scopeFactory,
            ILogger<FefoExpiryMonitoringWorker> logger)
        {
            _scopeFactory = scopeFactory;
            _logger = logger;
        }

        protected override async Task ExecuteAsync(CancellationToken stoppingToken)
        {
            _logger.LogInformation("FefoExpiryMonitoringWorker đã khởi động. Chu kỳ quét hạn dùng: {Interval} giờ.", _checkInterval.TotalHours);

            // Chờ 10 giây sau khi ứng dụng khởi chạy xong trước khi quét lần đầu
            await Task.Delay(TimeSpan.FromSeconds(10), stoppingToken);

            while (!stoppingToken.IsCancellationRequested)
            {
                try
                {
                    await ScanAndCategorizeBatchesAsync(stoppingToken);
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex, "Lỗi xảy ra trong quá trình quét hạn dùng lô dược phẩm FEFO.");
                }

                // Chờ chu kỳ kế tiếp
                await Task.Delay(_checkInterval, stoppingToken);
            }
        }

        private async Task ScanAndCategorizeBatchesAsync(CancellationToken stoppingToken)
        {
            using var scope = _scopeFactory.CreateScope();
            var context = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();

            var today = DateTime.UtcNow.Date;
            var ninetyDaysAhead = today.AddDays(90);

            _logger.LogInformation("FefoExpiryMonitoringWorker đang thực hiện kiểm tra hạn dùng lô dược phẩm tại {Time}...", DateTimeOffset.UtcNow);

            // 1. Quét các lô ĐÃ HẾT HẠN (ExpDate <= today) và chưa được đánh dấu EXPIRED/DISPOSED
            var expiredBatches = await context.MedicineBatches
                .Where(b => b.ExpDate <= today && b.Status != "EXPIRED" && b.Status != "DISPOSED")
                .Include(b => b.Medicine)
                .ToListAsync(stoppingToken);

            if (expiredBatches.Any())
            {
                foreach (var batch in expiredBatches)
                {
                    var oldStatus = batch.Status;
                    batch.Status = "EXPIRED";

                    _logger.LogWarning("CẢNH BÁO GPP: Lô {BatchNo} (Thuốc: {MedName}) đã HẾT HẠN vào {ExpDate:dd/MM/yyyy}. Đã tự động chuyển trạng thái EXPIRED và khóa xuất kho.",
                        batch.BatchNumber, batch.Medicine?.Name ?? "Chưa rõ", batch.ExpDate);

                    context.AuditLogs.Add(new AuditLog
                    {
                        TableName = "medicine_batches",
                        RecordId = batch.Id.ToString(),
                        Action = "AUTO_FEFO_EXPIRED_LOCK",
                        ChangedAt = DateTimeOffset.UtcNow,
                        OldValues = $"Status={oldStatus}",
                        NewValues = $"Status=EXPIRED. Đã hết hạn {batch.ExpDate:dd/MM/yyyy}. Khóa xuất kho tự động bởi FefoExpiryMonitoringWorker."
                    });
                }
            }

            // 2. Quét các lô CẬN HẠN DƯỚI 90 NGÀY (today < ExpDate <= 90 ngày) và đang là ACTIVE
            var nearExpiryBatches = await context.MedicineBatches
                .Where(b => b.ExpDate > today && b.ExpDate <= ninetyDaysAhead && b.Status == "ACTIVE")
                .Include(b => b.Medicine)
                .ToListAsync(stoppingToken);

            if (nearExpiryBatches.Any())
            {
                foreach (var batch in nearExpiryBatches)
                {
                    batch.Status = "NEAR_EXPIRY";
                    int daysLeft = (int)(batch.ExpDate.Date - today).TotalDays;

                    _logger.LogInformation("CẢNH BÁO CẬN HẠN: Lô {BatchNo} (Thuốc: {MedName}) còn {Days} ngày sử dụng (HSD: {ExpDate:dd/MM/yyyy}). Chuyển sang NEAR_EXPIRY.",
                        batch.BatchNumber, batch.Medicine?.Name ?? "Chưa rõ", daysLeft, batch.ExpDate);

                    context.AuditLogs.Add(new AuditLog
                    {
                        TableName = "medicine_batches",
                        RecordId = batch.Id.ToString(),
                        Action = "AUTO_FEFO_NEAR_EXPIRY_FLAG",
                        ChangedAt = DateTimeOffset.UtcNow,
                        OldValues = "Status=ACTIVE",
                        NewValues = $"Status=NEAR_EXPIRY. Còn {daysLeft} ngày sử dụng ({batch.ExpDate:dd/MM/yyyy})."
                    });
                }
            }

            if (expiredBatches.Any() || nearExpiryBatches.Any())
            {
                await context.SaveChangesAsync(stoppingToken);
                _logger.LogInformation("FefoExpiryMonitoringWorker: Đã cập nhật {ExpiredCount} lô hết hạn và {NearCount} lô cận hạn.",
                    expiredBatches.Count, nearExpiryBatches.Count);
            }
            else
            {
                _logger.LogInformation("FefoExpiryMonitoringWorker: Tất cả các lô dược phẩm đều đang trong trạng thái phân loại chuẩn GPP.");
            }
        }
    }
}
