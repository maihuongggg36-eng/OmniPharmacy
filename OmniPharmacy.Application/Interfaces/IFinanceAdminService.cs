using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using OmniPharmacy.Application.DTOs;

namespace OmniPharmacy.Application.Interfaces
{
    public interface IFinanceAdminService
    {
        // 1. P&L
        Task<ProfitLossReportDto> GetProfitLossReportAsync(int? year);

        // 2. Sổ Cái
        Task<List<LedgerTransactionDto>> GetLedgerTransactionsAsync(string? fundType, string? type);
        Task<LedgerTransactionDto> CreateLedgerTransactionAsync(LedgerTransactionDto transaction);

        // 3. Công Nợ
        Task<List<SupplierDebtDto>> GetSupplierDebtsAsync(string? statusFilter);
        Task<bool> PaySupplierDebtAsync(Guid supplierId, decimal amount, string paymentMethod, string note, string payerName);

        // 4. Đối Soát COD
        Task<List<CodShipmentDto>> GetCodReconciliationsAsync(string? statusFilter);
        Task<bool> ReconcileCodAsync(Guid shipmentId, string confirmedBy);
    }
}

