using System;
using System.Collections.Generic;
using System.Data;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using OmniPharmacy.Application.DTOs;
using OmniPharmacy.Application.Interfaces;
using OmniPharmacy.Domain.Entities;
using OmniPharmacy.Domain.Exceptions;
using OmniPharmacy.Infrastructure.Data;

namespace OmniPharmacy.Infrastructure.Services
{
    public class FefoAllocationService : IFefoAllocationService
    {
        private readonly ApplicationDbContext _context;
        private readonly ILogger<FefoAllocationService> _logger;

        public FefoAllocationService(
            ApplicationDbContext context,
            ILogger<FefoAllocationService> logger)
        {
            _context = context;
            _logger = logger;
        }

        // =========================================================================
        // 1. THUẬT TOÁN PHÂN BỔ LÔ FEFO VỚI PESSIMISTIC LOCKING (UPDLOCK, ROWLOCK)
        // =========================================================================
        public async Task<List<AllocatedBatchResultDto>> AllocateStockAsync(Guid medicineId, int requestedBaseQty)
        {
            if (requestedBaseQty <= 0)
            {
                throw new ArgumentException("Số lượng yêu cầu phân bổ phải lớn hơn 0.", nameof(requestedBaseQty));
            }

            // Mở Database Transaction với mức cô lập ReadCommitted kết hợp UPDLOCK + ROWLOCK
            using var transaction = await _context.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted);

            try
            {
                // Khóa bi quan (Pessimistic Locking) các dòng lô hợp lệ của thuốc:
                // - Status = 'ACTIVE'
                // - Hạn sử dụng > Hiện tại + 30 ngày (Quy định GPP không xuất bán lẻ lô cận hạn dưới 30 ngày)
                // - Sắp xếp First Expired, First Out (exp_date ASC, mfg_date ASC)
                var batches = await _context.MedicineBatches
                    .FromSqlRaw(@"
                        SELECT * FROM medicine_batches WITH (UPDLOCK, ROWLOCK)
                        WHERE medicine_id = {0}
                          AND status IN ('ACTIVE', 'NEAR_EXPIRY')
                          AND exp_date > DATEADD(day, 30, GETDATE())", medicineId)
                    .Include(b => b.Medicine)
                    .OrderBy(b => b.ExpDate)
                    .ThenBy(b => b.MfgDate)
                    .ToListAsync();

                decimal remainingNeeded = requestedBaseQty;
                var allocations = new List<AllocatedBatchResultDto>();

                foreach (var batch in batches)
                {
                    // Tồn khả dụng = Tồn thực tế - Lượng đang bị giữ chỗ (Reserved)
                    decimal availInBatch = Math.Max(0, batch.RemainingQuantity - batch.ReservedQuantity);
                    if (availInBatch <= 0)
                    {
                        continue;
                    }

                    // Kỹ thuật Tách dòng (Line Splitting): Nếu lô không đủ, cắt hết khả dụng của lô này
                    decimal toAllocate = Math.Min(remainingNeeded, availInBatch);

                    // Tăng số lượng giữ chỗ (Hold / Reserved)
                    batch.ReservedQuantity += toAllocate;
                    remainingNeeded -= toAllocate;

                    allocations.Add(new AllocatedBatchResultDto
                    {
                        BatchId = batch.Id,
                        BatchNumber = batch.BatchNumber,
                        MedicineId = batch.MedicineId,
                        MedicineName = batch.Medicine?.Name ?? "Thuốc",
                        AllocatedQuantity = toAllocate,
                        ExpDate = batch.ExpDate,
                        MfgDate = batch.MfgDate,
                        PurchasePrice = batch.PurchasePrice
                    });

                    _logger.LogInformation("FEFO Allocated: Thuốc {MedId} -> Lô {BatchNo}, Số lượng: {Qty}, HSD: {ExpDate:dd/MM/yyyy}",
                        medicineId, batch.BatchNumber, toAllocate, batch.ExpDate);

                    if (remainingNeeded <= 0)
                    {
                        break;
                    }
                }

                // Nếu duyệt hết tất cả các lô khả dụng mà vẫn không đủ số lượng yêu cầu
                if (remainingNeeded > 0)
                {
                    await transaction.RollbackAsync();
                    int satisfied = (int)(requestedBaseQty - remainingNeeded);
                    var medName = batches.FirstOrDefault()?.Medicine?.Name ?? medicineId.ToString();
                    
                    _logger.LogWarning("FEFO Insufficient Stock: Thuốc {MedName} cần {Req} nhưng chỉ đáp ứng được {Avail} theo chuẩn FEFO.",
                        medName, requestedBaseQty, satisfied);

                    throw new InsufficientStockException(
                        $"Không đủ tồn kho khả dụng theo thuật toán FEFO cho sản phẩm '{medName}'. Số lượng yêu cầu: {requestedBaseQty} (Base Unit), Khả dụng thực tế còn lại: {satisfied}.",
                        medicineId, requestedBaseQty, satisfied);
                }

                // Lưu các thay đổi reserved_quantity vào DB
                await _context.SaveChangesAsync();
                await transaction.CommitAsync();

                return allocations;
            }
            catch (Exception ex)
            {
                await transaction.RollbackAsync();
                if (ex is InsufficientStockException) throw;
                _logger.LogError(ex, "Lỗi xảy ra trong quá trình phân bổ FEFO cho thuốc {MedicineId}", medicineId);
                throw;
            }
        }

        // =========================================================================
        // 2. GIẢI PHÓNG TỒN GIỮ CHỖ (RELEASE RESERVATION)
        // =========================================================================
        public async Task ReleaseReservationAsync(List<AllocatedBatchResultDto> allocations)
        {
            if (allocations == null || !allocations.Any()) return;

            using var transaction = await _context.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted);
            try
            {
                foreach (var alloc in allocations)
                {
                    var batch = await _context.MedicineBatches
                        .FromSqlRaw("SELECT * FROM medicine_batches WITH (UPDLOCK, ROWLOCK) WHERE id = {0}", alloc.BatchId)
                        .FirstOrDefaultAsync();

                    if (batch != null)
                    {
                        batch.ReservedQuantity = Math.Max(0, batch.ReservedQuantity - alloc.AllocatedQuantity);
                        _logger.LogInformation("Release Reservation: Lô {BatchNo} hoàn trả {Qty}", batch.BatchNumber, alloc.AllocatedQuantity);
                    }
                }

                await _context.SaveChangesAsync();
                await transaction.CommitAsync();
            }
            catch (Exception ex)
            {
                await transaction.RollbackAsync();
                _logger.LogError(ex, "Lỗi khi hoàn trả reserved stock cho allocations");
                throw;
            }
        }

        // =========================================================================
        // 3. THỰC TRỪ TỒN KHO KHI XUẤT HÀNG / THANH TOÁN HOÀN TẤT
        // =========================================================================
        public async Task CommitStockDeductionAsync(Guid orderId)
        {
            var order = await _context.Orders
                .Include(o => o.Items)
                    .ThenInclude(i => i.Unit)
                .FirstOrDefaultAsync(o => o.Id == orderId);

            if (order == null || !order.Items.Any())
            {
                _logger.LogWarning("Không tìm thấy đơn hàng {OrderId} để trừ kho", orderId);
                return;
            }

            using var transaction = await _context.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted);
            try
            {
                foreach (var item in order.Items)
                {
                    var batch = await _context.MedicineBatches
                        .FromSqlRaw("SELECT * FROM medicine_batches WITH (UPDLOCK, ROWLOCK) WHERE id = {0}", item.BatchId)
                        .FirstOrDefaultAsync();

                    if (batch != null)
                    {
                        decimal convRate = item.Unit?.ConversionRate ?? 1.0000m;
                        decimal deductBaseQty = item.Quantity * convRate;

                        batch.RemainingQuantity = Math.Max(0, batch.RemainingQuantity - deductBaseQty);
                        batch.ReservedQuantity = Math.Max(0, batch.ReservedQuantity - deductBaseQty);

                        if (batch.RemainingQuantity == 0)
                        {
                            batch.Status = "OUT_OF_STOCK";
                        }

                        // Ghi vết kiểm toán (Audit Trail)
                        _context.AuditLogs.Add(new AuditLog
                        {
                            TableName = "medicine_batches",
                            RecordId = batch.Id.ToString(),
                            Action = "FEFO_STOCK_DEDUCTED",
                            ChangedBy = order.CreatorId ?? order.CustomerId,
                            ChangedAt = DateTimeOffset.UtcNow,
                            NewValues = $"Trừ {deductBaseQty} Base Unit cho đơn hàng {order.OrderCode}. Tồn thực tế còn: {batch.RemainingQuantity}"
                        });
                    }
                }

                await _context.SaveChangesAsync();
                await transaction.CommitAsync();
                _logger.LogInformation("Đã hoàn tất trừ kho FEFO cho đơn hàng {OrderCode} ({OrderId})", order.OrderCode, orderId);
            }
            catch (Exception ex)
            {
                await transaction.RollbackAsync();
                _logger.LogError(ex, "Lỗi khi thực trừ tồn kho cho đơn hàng {OrderId}", orderId);
                throw;
            }
        }

        // =========================================================================
        // 4. MA TRẬN GIÁM SÁT FEFO TOÀN KHO THEO CHUẨN GPP
        // =========================================================================
        public async Task<FefoMatrixSummaryDto> GetFefoMatrixAsync(string? searchTerm = null, string? status = null, string? severity = null)
        {
            var query = _context.MedicineBatches
                .AsNoTracking()
                .Include(b => b.Medicine)
                    .ThenInclude(m => m.Category)
                .Include(b => b.Medicine)
                    .ThenInclude(m => m.Units)
                .AsQueryable();

            if (!string.IsNullOrWhiteSpace(searchTerm))
            {
                var kw = searchTerm.Trim().ToLower();
                query = query.Where(b => b.BatchNumber.ToLower().Contains(kw) ||
                                         b.Medicine.Name.ToLower().Contains(kw) ||
                                         b.Medicine.Code.ToLower().Contains(kw) ||
                                         b.Medicine.ActiveIngredient.ToLower().Contains(kw));
            }

            if (!string.IsNullOrWhiteSpace(status))
            {
                query = query.Where(b => b.Status == status);
            }

            var allBatches = await query
                .OrderBy(b => b.ExpDate)
                .ThenBy(b => b.MfgDate)
                .ToListAsync();

            var today = DateTime.UtcNow.Date;
            var dtos = allBatches.Select(b =>
            {
                var baseUnit = b.Medicine.Units.FirstOrDefault(u => u.IsBaseUnit)?.UnitName ?? "Viên";
                var daysRemaining = (int)(b.ExpDate.Date - today).TotalDays;

                return new BatchDetailDto
                {
                    Id = b.Id,
                    MedicineId = b.MedicineId,
                    MedicineCode = b.Medicine.Code,
                    MedicineName = b.Medicine.Name,
                    ActiveIngredient = b.Medicine.ActiveIngredient,
                    CategoryName = b.Medicine.Category?.Name ?? "Dược phẩm",
                    BatchNumber = b.BatchNumber,
                    MfgDate = b.MfgDate,
                    ExpDate = b.ExpDate,
                    InitialQuantity = b.InitialQuantity,
                    RemainingQuantity = b.RemainingQuantity,
                    ReservedQuantity = b.ReservedQuantity,
                    PurchasePrice = b.PurchasePrice,
                    Status = b.Status,
                    BaseUnitName = baseUnit
                };
            }).ToList();

            // Lọc theo severity nếu có
            if (!string.IsNullOrWhiteSpace(severity))
            {
                dtos = dtos.Where(d => d.ExpirySeverity.Equals(severity, StringComparison.OrdinalIgnoreCase)).ToList();
            }

            var summary = new FefoMatrixSummaryDto
            {
                TotalBatches = dtos.Count,
                CriticalNearExpiryCount = dtos.Count(d => d.ExpirySeverity == "CRITICAL"),
                WarningMediumExpiryCount = dtos.Count(d => d.ExpirySeverity == "WARNING"),
                SafeCount = dtos.Count(d => d.ExpirySeverity == "SAFE"),
                ExpiredCount = dtos.Count(d => d.ExpirySeverity == "EXPIRED"),
                QuarantinedCount = dtos.Count(d => d.Status == "QUARANTINE"),
                TotalActualQuantity = dtos.Sum(d => d.RemainingQuantity),
                TotalReservedQuantity = dtos.Sum(d => d.ReservedQuantity),
                TotalAvailableQuantity = dtos.Sum(d => d.AvailableQuantity),
                Batches = dtos
            };

            return summary;
        }

        // =========================================================================
        // 5. CÁC THAO TÁC QUẢN TRỊ LÔ: CÁCH LY, KÍCH HOẠT, XUẤT HỦY, GIẢM GIÁ
        // =========================================================================
        public async Task<bool> QuarantineBatchAsync(Guid batchId, string? reason, Guid updatedBy)
        {
            var batch = await _context.MedicineBatches.FirstOrDefaultAsync(b => b.Id == batchId);
            if (batch == null) return false;

            var oldStatus = batch.Status;
            batch.Status = "QUARANTINE";

            _context.AuditLogs.Add(new AuditLog
            {
                TableName = "medicine_batches",
                RecordId = batch.Id.ToString(),
                Action = "BATCH_QUARANTINE",
                ChangedBy = updatedBy,
                ChangedAt = DateTimeOffset.UtcNow,
                OldValues = $"Status={oldStatus}",
                NewValues = $"Status=QUARANTINE. Lý do: {reason ?? "Nghi ngờ chất lượng / Lệnh thu hồi GPP"}"
            });

            await _context.SaveChangesAsync();
            _logger.LogWarning("Lô {BatchNo} đã bị chuyển sang diện CÁCH LY (QUARANTINE) bởi {User}", batch.BatchNumber, updatedBy);
            return true;
        }

        public async Task<bool> ActivateBatchAsync(Guid batchId, Guid updatedBy)
        {
            var batch = await _context.MedicineBatches.FirstOrDefaultAsync(b => b.Id == batchId);
            if (batch == null) return false;

            var oldStatus = batch.Status;
            batch.Status = "ACTIVE";

            _context.AuditLogs.Add(new AuditLog
            {
                TableName = "medicine_batches",
                RecordId = batch.Id.ToString(),
                Action = "BATCH_ACTIVATE",
                ChangedBy = updatedBy,
                ChangedAt = DateTimeOffset.UtcNow,
                OldValues = $"Status={oldStatus}",
                NewValues = "Status=ACTIVE. Đã kiểm nghiệm đạt tiêu chuẩn lưu hành GPP."
            });

            await _context.SaveChangesAsync();
            return true;
        }

        public async Task<bool> DisposeExpiredBatchAsync(Guid batchId, string reason, Guid updatedBy)
        {
            var batch = await _context.MedicineBatches.FirstOrDefaultAsync(b => b.Id == batchId);
            if (batch == null) return false;

            var oldQty = batch.RemainingQuantity;
            batch.Status = "DISPOSED";
            batch.RemainingQuantity = 0;
            batch.ReservedQuantity = 0;

            _context.AuditLogs.Add(new AuditLog
            {
                TableName = "medicine_batches",
                RecordId = batch.Id.ToString(),
                Action = "BATCH_DISPOSED_GPP",
                ChangedBy = updatedBy,
                ChangedAt = DateTimeOffset.UtcNow,
                OldValues = $"Status={batch.Status}, RemainingQty={oldQty}",
                NewValues = $"Status=DISPOSED, RemainingQty=0. Lý do xuất hủy: {reason}"
            });

            await _context.SaveChangesAsync();
            _logger.LogWarning("Lô {BatchNo} đã lập biên bản XUẤT HỦY GPP bởi {User}. Lý do: {Reason}", batch.BatchNumber, updatedBy, reason);
            return true;
        }

        public async Task<bool> ApplyNearExpiryDiscountAsync(Guid batchId, decimal discountPercent, Guid updatedBy)
        {
            var batch = await _context.MedicineBatches.FirstOrDefaultAsync(b => b.Id == batchId);
            if (batch == null) return false;

            _context.AuditLogs.Add(new AuditLog
            {
                TableName = "medicine_batches",
                RecordId = batch.Id.ToString(),
                Action = "BATCH_NEAR_EXPIRY_DISCOUNT",
                ChangedBy = updatedBy,
                ChangedAt = DateTimeOffset.UtcNow,
                NewValues = $"Áp dụng chiết khấu cận hạn {discountPercent}% cho Lô {batch.BatchNumber}"
            });

            await _context.SaveChangesAsync();
            return true;
        }
    }
}
