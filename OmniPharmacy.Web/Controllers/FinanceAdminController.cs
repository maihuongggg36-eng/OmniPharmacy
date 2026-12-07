using OmniPharmacy.Web.Authorization;
using System;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using OmniPharmacy.Application.DTOs;
using OmniPharmacy.Application.Interfaces;

namespace OmniPharmacy.Web.Controllers
{
    [Authorize]
    [HasPermission("FINANCE:VIEW")]
    public class FinanceAdminController : Controller
    {
        private readonly IFinanceAdminService _financeService;

        public FinanceAdminController(IFinanceAdminService financeService)
        {
            _financeService = financeService;
        }

        // ==========================================
        // 1. BÁO CÁO LÃI LỖ P&L
        // ==========================================
        public async Task<IActionResult> ProfitLoss(int? year)
        {
            ViewData["Title"] = "Báo Cáo Lãi Lỗ (P&L)";
            var report = await _financeService.GetProfitLossReportAsync(year);
            return View(report);
        }

        // ==========================================
        // 2. SỔ CÁI TÀI CHÍNH
        // ==========================================
        public async Task<IActionResult> Ledger(string? fundType, string? type)
        {
            ViewData["Title"] = "Sổ Cái Tài Chính";
            var transactions = await _financeService.GetLedgerTransactionsAsync(fundType, type);
            ViewBag.CurrentFundType = fundType;
            ViewBag.CurrentType = type;
            return View(transactions);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> CreateTransaction(LedgerTransactionDto transaction)
        {
            if (string.IsNullOrWhiteSpace(transaction.CreatedBy))
            {
                transaction.CreatedBy = User.FindFirst("FullName")?.Value ?? User.Identity?.Name ?? "Kế toán quầy";
            }
            await _financeService.CreateLedgerTransactionAsync(transaction);
            TempData["SuccessMessage"] = $"Đã lập thành công phiếu {(transaction.Type == "THU" ? "Thu" : "Chi")} số tiền {transaction.Amount:N0} đ!";
            return RedirectToAction(nameof(Ledger));
        }

        // ==========================================
        // 3. CÔNG NỢ NHÀ CUNG CẤP
        // ==========================================
        public async Task<IActionResult> SupplierDebt(string? statusFilter)
        {
            ViewData["Title"] = "Công Nợ Nhà Cung Cấp";
            var debts = await _financeService.GetSupplierDebtsAsync(statusFilter);
            ViewBag.CurrentStatus = statusFilter;
            return View(debts);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> PaySupplierDebt(Guid supplierId, decimal amount, string paymentMethod, string note)
        {
            var payerName = User.FindFirst("FullName")?.Value ?? User.Identity?.Name ?? "Kế toán trưởng";
            var success = await _financeService.PaySupplierDebtAsync(supplierId, amount, paymentMethod, note, payerName);
            if (success)
            {
                TempData["SuccessMessage"] = $"Đã thanh toán thành công {amount:N0} đ công nợ và tự động ghi sổ cái!";
            }
            return RedirectToAction(nameof(SupplierDebt));
        }

        // ==========================================
        // 4. ĐỐI SOÁT COD
        // ==========================================
        public async Task<IActionResult> CodReconciliation(string? statusFilter)
        {
            ViewData["Title"] = "Đối Soát Tiền COD";
            var shipments = await _financeService.GetCodReconciliationsAsync(statusFilter);
            ViewBag.CurrentStatus = statusFilter;
            return View(shipments);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ConfirmCodReconciliation(Guid shipmentId)
        {
            var confirmedBy = User.FindFirst("FullName")?.Value ?? User.Identity?.Name ?? "Kế toán đối soát";
            var success = await _financeService.ReconcileCodAsync(shipmentId, confirmedBy);
            if (success)
            {
                TempData["SuccessMessage"] = "Đã xác nhận đối soát thành công và tự động ghi phiếu Thu vào Sổ Cái!";
            }
            return RedirectToAction(nameof(CodReconciliation));
        }
    }
}
