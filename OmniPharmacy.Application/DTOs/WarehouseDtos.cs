using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;

namespace OmniPharmacy.Application.DTOs
{
    // =========================================================================
    // 1. TỒN KHO (INVENTORY DTOs)
    // =========================================================================
    public class InventoryListViewModel
    {
        public List<InventoryItemDto> Items { get; set; } = new();
        public int PageNumber { get; set; } = 1;
        public int PageSize { get; set; } = 15;
        public int TotalCount { get; set; }
        public int TotalPages => (int)Math.Ceiling((double)TotalCount / PageSize);
        public bool HasPreviousPage => PageNumber > 1;
        public bool HasNextPage => PageNumber < TotalPages;

        public string? SearchTerm { get; set; }
        public Guid? CategoryId { get; set; }
        public string? StockStatus { get; set; } // ALL, IN_STOCK, LOW_STOCK, OUT_OF_STOCK
        public bool NearExpiryOnly { get; set; }

        public List<CategoryOptionDto> Categories { get; set; } = new();

        // Thống kê tổng quan nhanh
        public int TotalMedicinesCount { get; set; }
        public int LowStockCount { get; set; }
        public int OutOfStockCount { get; set; }
        public int NearExpiryCount { get; set; }
    }

    public class InventoryItemDto
    {
        public Guid MedicineId { get; set; }
        public string Code { get; set; } = string.Empty;
        public string Name { get; set; } = string.Empty;
        public string CategoryName { get; set; } = string.Empty;
        public string ActiveIngredient { get; set; } = string.Empty;
        public string Manufacturer { get; set; } = string.Empty;
        public bool IsInHouseBaked { get; set; }
        public string BaseUnitName { get; set; } = string.Empty;
        public decimal TotalRemainingQuantity { get; set; }
        public decimal TotalValue { get; set; }
        public int ActiveBatchesCount { get; set; }
        public int NearExpiryBatchesCount { get; set; }
        public DateTime? NearestExpDate { get; set; }
        public string StockStatus { get; set; } = "IN_STOCK"; // IN_STOCK, LOW_STOCK, OUT_OF_STOCK
        public List<InventoryBatchDto> Batches { get; set; } = new();
    }

    public class InventoryBatchDto
    {
        public Guid BatchId { get; set; }
        public string BatchNumber { get; set; } = string.Empty;
        public DateTime MfgDate { get; set; }
        public DateTime ExpDate { get; set; }
        public decimal RemainingQuantity { get; set; }
        public decimal PurchasePrice { get; set; }
        public bool IsNearExpiry => ExpDate <= DateTime.UtcNow.AddDays(90);
        public bool IsExpired => ExpDate <= DateTime.UtcNow;
    }

    // =========================================================================
    // 2. NHẬP KHO (WAREHOUSE RECEIPT DTOs)
    // =========================================================================
    public class WarehouseReceiptListViewModel
    {
        public List<WarehouseReceiptListItemDto> Items { get; set; } = new();
        public int PageNumber { get; set; } = 1;
        public int PageSize { get; set; } = 10;
        public int TotalCount { get; set; }
        public int TotalPages => (int)Math.Ceiling((double)TotalCount / PageSize);
        public bool HasPreviousPage => PageNumber > 1;
        public bool HasNextPage => PageNumber < TotalPages;

        public string? SearchTerm { get; set; }
        public Guid? SupplierId { get; set; }
        public DateTime? FromDate { get; set; }
        public DateTime? ToDate { get; set; }
        public string? Status { get; set; }

        public List<SupplierOptionDto> Suppliers { get; set; } = new();
    }

    public class WarehouseReceiptListItemDto
    {
        public Guid Id { get; set; }
        public string ReceiptCode { get; set; } = string.Empty;
        public string ReceiptType { get; set; } = "IMPORT_SUPPLIER";
        public DateTimeOffset ReceiptDate { get; set; }
        public string SupplierName { get; set; } = string.Empty;
        public string CreatorName { get; set; } = string.Empty;
        public string? ImporterName { get; set; }
        public decimal TotalAmount { get; set; }
        public string Status { get; set; } = string.Empty;
        public string? Note { get; set; }
        public int ItemsCount { get; set; }
    }

    public class WarehouseReceiptCreateDto
    {
        [Required(ErrorMessage = "Vui lòng chọn nhà cung cấp")]
        [Display(Name = "Nhà cung cấp")]
        public Guid SupplierId { get; set; }

        [Required(ErrorMessage = "Ngày nhập không được để trống")]
        [Display(Name = "Ngày nhập kho")]
        public DateTime ReceiptDate { get; set; } = DateTime.Today;

        [StringLength(500, ErrorMessage = "Ghi chú không vượt quá 500 ký tự")]
        [Display(Name = "Ghi chú phiếu nhập")]
        public string? Note { get; set; }

        [Required(ErrorMessage = "Vui lòng nhập họ tên người nhập kho")]
        [StringLength(200, ErrorMessage = "Họ tên người nhập không vượt quá 200 ký tự")]
        [Display(Name = "Người nhập kho")]
        public string ImporterName { get; set; } = string.Empty;

        [Required(ErrorMessage = "Vui lòng ký tên xác nhận người nhập kho")]
        [Display(Name = "Chữ ký người nhập")]
        public string ImporterSignature { get; set; } = string.Empty;

        [Required(ErrorMessage = "Phiếu nhập phải có ít nhất một mặt hàng")]
        public List<WarehouseReceiptItemDto> Items { get; set; } = new();

        public Guid? PreselectedMedicineId { get; set; }
        public PreselectedMedicineDto? PreselectedMedicine { get; set; }
        public List<InHouseBakeItemDto> InHouseCakes { get; set; } = new();

        // Danh sách nạp sẵn cho View dropdown
        public List<SupplierOptionDto> AvailableSuppliers { get; set; } = new();
    }

    public class WarehouseReceiptItemDto
    {
        [Required(ErrorMessage = "Chưa chọn sản phẩm bánh")]
        public Guid MedicineId { get; set; }

        [Required(ErrorMessage = "Chưa chọn đơn vị tính")]
        public Guid UnitId { get; set; }

        [Required(ErrorMessage = "Số lô không được để trống")]
        [StringLength(50)]
        public string BatchNumber { get; set; } = string.Empty;

        [Required(ErrorMessage = "Ngày sản xuất không được để trống")]
        public DateTime MfgDate { get; set; } = DateTime.Today.AddMonths(-1);

        [Required(ErrorMessage = "Hạn sử dụng không được để trống")]
        public DateTime ExpDate { get; set; } = DateTime.Today.AddYears(2);

        [Range(0.01, 1000000, ErrorMessage = "Số lượng nhập phải lớn hơn 0")]
        public decimal Quantity { get; set; }

        [Range(0, 1000000000, ErrorMessage = "Đơn giá nhập không hợp lệ")]
        public decimal UnitPrice { get; set; }

        public decimal LineTotal => Quantity * UnitPrice;
    }

    public class WarehouseReceiptDetailDto
    {
        public Guid Id { get; set; }
        public string ReceiptCode { get; set; } = string.Empty;
        public string ReceiptType { get; set; } = string.Empty;
        public DateTimeOffset ReceiptDate { get; set; }
        public string SupplierName { get; set; } = string.Empty;
        public string? SupplierPhone { get; set; }
        public string? SupplierAddress { get; set; }
        public string? SupplierTaxCode { get; set; }
        public string CreatorName { get; set; } = string.Empty;
        public string? ImporterName { get; set; }
        public string? ImporterSignature { get; set; }
        public decimal TotalAmount { get; set; }
        public string Status { get; set; } = string.Empty;
        public string? Note { get; set; }
        public DateTimeOffset CreatedAt { get; set; }

        public List<ReceiptDetailItemDto> Details { get; set; } = new();
    }

    public class ReceiptDetailItemDto
    {
        public Guid Id { get; set; }
        public string MedicineCode { get; set; } = string.Empty;
        public string MedicineName { get; set; } = string.Empty;
        public string UnitName { get; set; } = string.Empty;
        public decimal ConversionRate { get; set; }
        public string BatchNumber { get; set; } = string.Empty;
        public DateTime MfgDate { get; set; }
        public DateTime ExpDate { get; set; }
        public decimal Quantity { get; set; }
        public decimal QuantityInBaseUnit => Quantity * ConversionRate;
        public decimal UnitPrice { get; set; }
        public decimal LineTotal { get; set; }
    }

    public class MedicineUnitOptionDto
    {
        public Guid UnitId { get; set; }
        public string UnitName { get; set; } = string.Empty;
        public decimal ConversionRate { get; set; }
        public decimal CostPrice { get; set; }
        public decimal SalePrice { get; set; }
        public bool IsBaseUnit { get; set; }
    }

    public class SupplierOptionDto
    {
        public Guid Id { get; set; }
        public string SupplierCode { get; set; } = string.Empty;
        public string Name { get; set; } = string.Empty;
    }

    public class PreselectedMedicineDto
    {
        public Guid MedicineId { get; set; }
        public string Code { get; set; } = string.Empty;
        public string Name { get; set; } = string.Empty;
        public string CategoryName { get; set; } = string.Empty;
        public string Manufacturer { get; set; } = string.Empty;
        public bool IsInHouseBaked { get; set; }
        public decimal CurrentStock { get; set; }
        public Guid BaseUnitId { get; set; }
        public string BaseUnitName { get; set; } = "Cái";
        public decimal DefaultCostPrice { get; set; }
        public List<MedicineUnitOptionDto> Units { get; set; } = new();
    }

    public class InHouseBakeItemDto
    {
        public Guid MedicineId { get; set; }
        public string Code { get; set; } = string.Empty;
        public string Name { get; set; } = string.Empty;
        public string CategoryName { get; set; } = string.Empty;
        public Guid BaseUnitId { get; set; }
        public string BaseUnitName { get; set; } = "Cái";
        public decimal CurrentStock { get; set; }
        public bool IsOutOfStock => CurrentStock <= 0;
        public bool IsPreselected { get; set; }
        public decimal BakedQuantity { get; set; }
        public DateTime ExpDate { get; set; } = DateTime.Today.AddDays(3);
    }

    public class InHouseBakeCreateDto
    {
        [StringLength(200)]
        public string? BakerName { get; set; }
        public string? BakerSignature { get; set; }
        [StringLength(500)]
        public string? Note { get; set; }
        public Guid? SingleMedicineId { get; set; }
        public List<InHouseBakeItemDto> Items { get; set; } = new();
    }
}
