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
    public class FinanceAdminService : IFinanceAdminService
    {
        private readonly ApplicationDbContext _context;

        // In-memory data persistence for financial demo
        private static readonly List<SupplierDebtDto> _supplierDebts = new()
        {
            new SupplierDebtDto
            {
                Id = Guid.Parse("44444444-4444-4444-4444-444444444401"),
                SupplierCode = "SUPP-FONTERRA",
                SupplierName = "Công Ty TNHH Fonterra Brands Việt Nam",
                SpecializedProducts = "Bơ lạt Anchor 25kg, Cream Cheese Anchor New Zealand, Kem sữa tươi whipping",
                ContactPhone = "028 3824 5100",
                TotalPurchased = 55000000m,
                TotalPaid = 35000000m,
                DueDate = DateTimeOffset.UtcNow.AddDays(10)
            },
            new SupplierDebtDto
            {
                Id = Guid.Parse("44444444-4444-4444-4444-444444444402"),
                SupplierCode = "SUPP-PURATOS",
                SupplierName = "Công Ty TNHH Puratos Grand-Place Việt Nam",
                SpecializedProducts = "Socola nguyên chất Chocolante 70%, Men bánh mì Puratos, Bột trộn sẵn Muffin",
                ContactPhone = "028 3829 8526",
                TotalPurchased = 42000000m,
                TotalPaid = 25500000m,
                DueDate = DateTimeOffset.UtcNow.AddDays(15)
            },
            new SupplierDebtDto
            {
                Id = Guid.Parse("44444444-4444-4444-4444-444444444403"),
                SupplierCode = "SUPP-ELLEVIRE",
                SupplierName = "Tập Đoàn Savencia Fromage & Dairy Pháp",
                SpecializedProducts = "Bơ động vật Elle & Vire lát bánh mì, Kem béo động vật Excellence 35.1% Fat",
                ContactPhone = "028 3865 0258",
                TotalPurchased = 18000000m,
                TotalPaid = 6000000m,
                DueDate = DateTimeOffset.UtcNow.AddDays(3) // Sắp đến hạn
            },
            new SupplierDebtDto
            {
                Id = Guid.Parse("44444444-4444-4444-4444-444444444404"),
                SupplierCode = "SUPP-CALLEBAUT",
                SupplierName = "Barry Callebaut Thụy Sĩ & Bỉ",
                SpecializedProducts = "Socola hạt nút Callebaut 54.5%, Bột Cacao hảo hạng Bỉ, Kẹo đường trang trí",
                ContactPhone = "0277 3851 941",
                TotalPurchased = 28500000m,
                TotalPaid = 28500000m,
                DueDate = DateTimeOffset.UtcNow.AddDays(25) // Đã trả hết
            }
        };

        private static readonly List<CodShipmentDto> _codShipments = new()
        {
            new CodShipmentDto
            {
                Id = Guid.Parse("55555555-5555-5555-5555-555555555501"),
                TrackingCode = "VTP-849201934",
                OrderCode = "ORD-1088",
                CustomerName = "Nguyễn Thị Mến",
                PhoneNumber = "0912 345 678",
                Carrier = "Viettel Post",
                CodAmount = 650000m,
                ShippingFee = 32000m,
                DeliveryStatus = "DELIVERED",
                CodStatus = "RECONCILED",
                ShippedAt = DateTimeOffset.UtcNow.AddDays(-3),
                ReconciledAt = DateTimeOffset.UtcNow.AddDays(-1)
            },
            new CodShipmentDto
            {
                Id = Guid.Parse("55555555-5555-5555-5555-555555555502"),
                TrackingCode = "GHN-602938471",
                OrderCode = "ORD-1089",
                CustomerName = "Trần Văn Hùng",
                PhoneNumber = "0988 123 456",
                Carrier = "GHN Express",
                CodAmount = 1450000m,
                ShippingFee = 45000m,
                DeliveryStatus = "DELIVERED",
                CodStatus = "PENDING",
                ShippedAt = DateTimeOffset.UtcNow.AddDays(-2)
            },
            new CodShipmentDto
            {
                Id = Guid.Parse("55555555-5555-5555-5555-555555555503"),
                TrackingCode = "VTP-849201980",
                OrderCode = "ORD-1090",
                CustomerName = "Lê Hoàng Yến",
                PhoneNumber = "0903 888 999",
                Carrier = "Viettel Post",
                CodAmount = 380000m,
                ShippingFee = 28000m,
                DeliveryStatus = "IN_TRANSIT",
                CodStatus = "PENDING",
                ShippedAt = DateTimeOffset.UtcNow.AddDays(-1)
            },
            new CodShipmentDto
            {
                Id = Guid.Parse("55555555-5555-5555-5555-555555555504"),
                TrackingCode = "GHN-602938512",
                OrderCode = "ORD-1091",
                CustomerName = "Phạm Quốc Dũng",
                PhoneNumber = "0977 555 444",
                Carrier = "GHN Express",
                CodAmount = 720000m,
                ShippingFee = 35000m,
                DeliveryStatus = "DELIVERED",
                CodStatus = "PENDING",
                ShippedAt = DateTimeOffset.UtcNow.AddDays(-2)
            },
            new CodShipmentDto
            {
                Id = Guid.Parse("55555555-5555-5555-5555-555555555505"),
                TrackingCode = "VTP-849202005",
                OrderCode = "ORD-1093",
                CustomerName = "Đỗ Thị Lan",
                PhoneNumber = "0934 112 233",
                Carrier = "Viettel Post",
                CodAmount = 520000m,
                ShippingFee = 30000m,
                DeliveryStatus = "DELIVERED",
                CodStatus = "PENDING",
                ShippedAt = DateTimeOffset.UtcNow.AddDays(-1)
            }
        };

        private static readonly List<LedgerTransactionDto> _ledgerTransactions = new()
        {
            new LedgerTransactionDto
            {
                Id = Guid.Parse("66666666-6666-6666-6666-666666666601"),
                TransactionCode = "PT-202611-0042",
                CreatedAt = DateTimeOffset.UtcNow.AddHours(-1),
                Description = "Thu tiền mặt bán lẻ quầy POS ca sáng #ORD-1095",
                FundType = "Tiền mặt",
                Type = "THU",
                Amount = 450000m,
                BalanceAfter = 15450000m,
                CreatedBy = "Thu ngân quầy 1",
                ReferenceDoc = "Hóa đơn POS #1095"
            },
            new LedgerTransactionDto
            {
                Id = Guid.Parse("66666666-6666-6666-6666-666666666602"),
                TransactionCode = "PT-202611-0041",
                CreatedAt = DateTimeOffset.UtcNow.AddHours(-2),
                Description = "Thanh toán VietQR chuyển khoản đơn trực tuyến #ORD-1094",
                FundType = "VietinBank VietQR",
                Type = "THU",
                Amount = 1250000m,
                BalanceAfter = 79900000m,
                CreatedBy = "Hệ thống VietinBank",
                ReferenceDoc = "FT261105991823"
            },
            new LedgerTransactionDto
            {
                Id = Guid.Parse("66666666-6666-6666-6666-666666666603"),
                TransactionCode = "PC-202611-0020",
                CreatedAt = DateTimeOffset.UtcNow.AddHours(-5),
                Description = "Thanh toán công nợ đợt 1 tiền thuốc Dược Hậu Giang (DHG)",
                FundType = "VietinBank VietQR",
                Type = "CHI",
                Amount = 15000000m,
                BalanceAfter = 78650000m,
                CreatedBy = "Kế toán trưởng",
                ReferenceDoc = "UNC-DHG-20261105"
            },
            new LedgerTransactionDto
            {
                Id = Guid.Parse("66666666-6666-6666-6666-666666666604"),
                TransactionCode = "PC-202611-0019",
                CreatedAt = DateTimeOffset.UtcNow.AddDays(-1),
                Description = "Chi tiền điện máy lạnh kho thuốc chuẩn GPP tháng 10/2026",
                FundType = "Tiền mặt",
                Type = "CHI",
                Amount = 3800000m,
                BalanceAfter = 15000000m,
                CreatedBy = "Quản lý nhà thuốc",
                ReferenceDoc = "HĐ Điện Lực #EVN-8941"
            },
            new LedgerTransactionDto
            {
                Id = Guid.Parse("66666666-6666-6666-6666-666666666605"),
                TransactionCode = "PT-202611-0040",
                CreatedAt = DateTimeOffset.UtcNow.AddDays(-1),
                Description = "Đối soát tiền COD từ Viettel Post tuần 44 #ORD-1088",
                FundType = "VietinBank VietQR",
                Type = "THU",
                Amount = 618000m,
                BalanceAfter = 93650000m,
                CreatedBy = "Hệ thống ViettelPost",
                ReferenceDoc = "VTP-849201934"
            },
            new LedgerTransactionDto
            {
                Id = Guid.Parse("66666666-6666-6666-6666-666666666606"),
                TransactionCode = "PT-202611-0039",
                CreatedAt = DateTimeOffset.UtcNow.AddDays(-2),
                Description = "Thu tiền mặt bán lẻ quầy POS #ORD-1087",
                FundType = "Tiền mặt",
                Type = "THU",
                Amount = 890000m,
                BalanceAfter = 18800000m,
                CreatedBy = "Thu ngân quầy 2",
                ReferenceDoc = "Hóa đơn POS #1087"
            },
            new LedgerTransactionDto
            {
                Id = Guid.Parse("66666666-6666-6666-6666-666666666607"),
                TransactionCode = "PC-202611-0018",
                CreatedAt = DateTimeOffset.UtcNow.AddDays(-2),
                Description = "Thanh toán tiền thuốc nhập kho Sanofi-Aventis Việt Nam",
                FundType = "VietinBank VietQR",
                Type = "CHI",
                Amount = 10000000m,
                BalanceAfter = 93032000m,
                CreatedBy = "Kế toán trưởng",
                ReferenceDoc = "UNC-SANOFI-8891"
            },
            new LedgerTransactionDto
            {
                Id = Guid.Parse("66666666-6666-6666-6666-666666666608"),
                TransactionCode = "PT-202611-0038",
                CreatedAt = DateTimeOffset.UtcNow.AddDays(-3),
                Description = "Khách hàng quét mã VietQR quầy thu ngân #ORD-1085",
                FundType = "VietinBank VietQR",
                Type = "THU",
                Amount = 2150000m,
                BalanceAfter = 103032000m,
                CreatedBy = "Hệ thống VietinBank",
                ReferenceDoc = "FT261103112284"
            },
            new LedgerTransactionDto
            {
                Id = Guid.Parse("66666666-6666-6666-6666-666666666609"),
                TransactionCode = "PC-202611-0017",
                CreatedAt = DateTimeOffset.UtcNow.AddDays(-4),
                Description = "Chi tiền mua vật tư tiêu hao GPP (Túi đựng thuốc phân liều, cồn 70 độ)",
                FundType = "Tiền mặt",
                Type = "CHI",
                Amount = 650000m,
                BalanceAfter = 17910000m,
                CreatedBy = "Dược sĩ ca sáng",
                ReferenceDoc = "PC-VT-009"
            },
            new LedgerTransactionDto
            {
                Id = Guid.Parse("66666666-6666-6666-6666-666666666610"),
                TransactionCode = "PT-202611-0037",
                CreatedAt = DateTimeOffset.UtcNow.AddDays(-4),
                Description = "Thu tiền mặt bán lẻ quầy POS #ORD-1084",
                FundType = "Tiền mặt",
                Type = "THU",
                Amount = 1420000m,
                BalanceAfter = 18560000m,
                CreatedBy = "Thu ngân quầy 1",
                ReferenceDoc = "Hóa đơn POS #1084"
            }
        };

        public FinanceAdminService(ApplicationDbContext context)
        {
            _context = context;
        }

        // =========================================================================
        // 1. BÁO CÁO LÃI LỖ P&L
        // =========================================================================
        public async Task<ProfitLossReportDto> GetProfitLossReportAsync(int? year)
        {
            var targetYear = year ?? DateTime.UtcNow.Year;

            // Tính tổng doanh thu từ CSDL nếu có đơn hàng
            var orders = await _context.Orders
                .AsNoTracking()
                .Where(o => o.OrderDate.Year == targetYear && o.OrderStatus == "COMPLETED")
                .ToListAsync();

            decimal baseRevenue = orders.Sum(o => o.FinalAmount);
            if (baseRevenue < 50000000m)
            {
                baseRevenue = 128500000m; // Mock doanh thu chuẩn kỳ kế toán hiện hành
            }

            decimal cogs = Math.Round(baseRevenue * 0.655m, 0); // COGS theo tỷ trọng FEFO 65.5%
            decimal staffExp = 12000000m; // Lương 4 Dược sĩ + Thu ngân
            decimal coldStorageExp = 3800000m; // Chi phí điện lạnh GPP
            decimal depreciation = 1650000m; // Khấu hao

            var trend = new List<MonthlyFinancialMetricDto>
            {
                new() { MonthLabel = "T7", Revenue = 98500000m, Cogs = 64500000m, NetProfit = 18200000m },
                new() { MonthLabel = "T8", Revenue = 104200000m, Cogs = 68200000m, NetProfit = 19800000m },
                new() { MonthLabel = "T9", Revenue = 112500000m, Cogs = 74250000m, NetProfit = 21150000m },
                new() { MonthLabel = "T10", Revenue = 121000000m, Cogs = 79500000m, NetProfit = 24350000m },
                new() { MonthLabel = "T11 (HT)", Revenue = baseRevenue, Cogs = cogs, NetProfit = baseRevenue - cogs - (staffExp + coldStorageExp + depreciation) }
            };

            return new ProfitLossReportDto
            {
                Year = targetYear,
                NetRevenue = baseRevenue,
                CogsAmount = cogs,
                StaffExpenses = staffExp,
                ColdStorageGppExpenses = coldStorageExp,
                FacilityDepreciation = depreciation,
                MonthlyTrend = trend
            };
        }

        // =========================================================================
        // 2. SỔ CÁI TÀI CHÍNH
        // =========================================================================
        public Task<List<LedgerTransactionDto>> GetLedgerTransactionsAsync(string? fundType, string? type)
        {
            var list = _ledgerTransactions.OrderByDescending(t => t.CreatedAt).ToList();

            if (!string.IsNullOrWhiteSpace(fundType) && fundType != "ALL")
            {
                list = list.Where(t => t.FundType.Equals(fundType, StringComparison.OrdinalIgnoreCase)).ToList();
            }

            if (!string.IsNullOrWhiteSpace(type) && type != "ALL")
            {
                list = list.Where(t => t.Type.Equals(type, StringComparison.OrdinalIgnoreCase)).ToList();
            }

            return Task.FromResult(list);
        }

        public Task<LedgerTransactionDto> CreateLedgerTransactionAsync(LedgerTransactionDto transaction)
        {
            transaction.Id = Guid.NewGuid();
            transaction.CreatedAt = DateTimeOffset.UtcNow;
            if (string.IsNullOrWhiteSpace(transaction.TransactionCode))
            {
                var prefix = transaction.Type == "THU" ? "PT" : "PC";
                transaction.TransactionCode = $"{prefix}-{DateTime.UtcNow:yyyyMM}-{new Random().Next(1000, 9999)}";
            }

            var latestBalance = _ledgerTransactions.FirstOrDefault()?.BalanceAfter ?? 50000000m;
            transaction.BalanceAfter = transaction.Type == "THU" ? latestBalance + transaction.Amount : latestBalance - transaction.Amount;

            _ledgerTransactions.Insert(0, transaction);
            return Task.FromResult(transaction);
        }

        // =========================================================================
        // 3. CÔNG NỢ NHÀ CUNG CẤP
        // =========================================================================
        public Task<List<SupplierDebtDto>> GetSupplierDebtsAsync(string? statusFilter)
        {
            var list = _supplierDebts.ToList();

            if (!string.IsNullOrWhiteSpace(statusFilter))
            {
                if (statusFilter == "OVERDUE")
                {
                    list = list.Where(d => d.IsOverdue).ToList();
                }
                else if (statusFilter == "NEAR_DUE")
                {
                    list = list.Where(d => !d.IsOverdue && d.DaysRemaining <= 7 && d.RemainingDebt > 0).ToList();
                }
                else if (statusFilter == "CLEARED")
                {
                    list = list.Where(d => d.RemainingDebt <= 0).ToList();
                }
            }

            return Task.FromResult(list);
        }

        public Task<bool> PaySupplierDebtAsync(Guid supplierId, decimal amount, string paymentMethod, string note, string payerName)
        {
            var debt = _supplierDebts.FirstOrDefault(d => d.Id == supplierId);
            if (debt == null) return Task.FromResult(false);

            debt.TotalPaid += amount;

            // Tự động ghi một phiếu chi vào Sổ Cái Tài Chính
            CreateLedgerTransactionAsync(new LedgerTransactionDto
            {
                Description = $"Thanh toán công nợ tiền thuốc {debt.SupplierName}. {note}",
                FundType = paymentMethod,
                Type = "CHI",
                Amount = amount,
                CreatedBy = payerName,
                ReferenceDoc = $"UNC-{debt.SupplierCode}-{DateTime.UtcNow:ddMM}"
            });

            return Task.FromResult(true);
        }

        // =========================================================================
        // 4. ĐỐI SOÁT COD
        // =========================================================================
        public Task<List<CodShipmentDto>> GetCodReconciliationsAsync(string? statusFilter)
        {
            var list = _codShipments.OrderByDescending(s => s.ShippedAt).ToList();

            if (!string.IsNullOrWhiteSpace(statusFilter) && statusFilter != "ALL")
            {
                list = list.Where(s => s.CodStatus.Equals(statusFilter, StringComparison.OrdinalIgnoreCase)).ToList();
            }

            return Task.FromResult(list);
        }

        public Task<bool> ReconcileCodAsync(Guid shipmentId, string confirmedBy)
        {
            var shipment = _codShipments.FirstOrDefault(s => s.Id == shipmentId);
            if (shipment == null) return Task.FromResult(false);

            shipment.CodStatus = "RECONCILED";
            shipment.ReconciledAt = DateTimeOffset.UtcNow;

            // Tự động ghi một phiếu thu tiền đối soát COD vào Sổ Cái Tài Chính
            CreateLedgerTransactionAsync(new LedgerTransactionDto
            {
                Description = $"Thu tiền đối soát COD từ {shipment.Carrier} - Vận đơn {shipment.TrackingCode} (#Đơn {shipment.OrderCode})",
                FundType = "VietinBank VietQR",
                Type = "THU",
                Amount = shipment.NetReceivable,
                CreatedBy = confirmedBy,
                ReferenceDoc = shipment.TrackingCode
            });

            return Task.FromResult(true);
        }
    }
}

