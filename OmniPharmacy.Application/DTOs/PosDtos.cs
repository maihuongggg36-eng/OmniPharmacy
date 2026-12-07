using System;
using System.Collections.Generic;

namespace OmniPharmacy.Application.DTOs
{
    public class PosMedicineSearchResultDto
    {
        public Guid MedicineId { get; set; }
        public string Code { get; set; } = string.Empty;
        public string Name { get; set; } = string.Empty;
        public string? Barcode { get; set; }
        public Guid? CategoryId { get; set; }
        public string CategoryName { get; set; } = string.Empty;
        public int DiscountPercent { get; set; } = 0;
        public string? ActiveIngredient { get; set; }
        public bool IsPrescription { get; set; }
        public string? ImageUrl { get; set; }
        public string BaseUnitName { get; set; } = "Viên";
        public decimal TotalAvailableQuantity { get; set; }
        public decimal OriginalPrice { get; set; }
        public decimal DefaultPrice { get; set; }
        public bool HasDiscount => DiscountPercent > 0;
        public List<PosMedicineUnitDto> Units { get; set; } = new();
        public List<PosBatchDto> AvailableBatches { get; set; } = new();
    }

    public class PosMedicineUnitDto
    {
        public Guid UnitId { get; set; }
        public string UnitName { get; set; } = string.Empty;
        public decimal ConversionRate { get; set; }
        public decimal OriginalPrice { get; set; }
        public decimal Price { get; set; }
        public decimal DiscountedPrice { get; set; }
        public int DiscountPercent { get; set; } = 0;
        public bool HasDiscount => DiscountPercent > 0;
        public bool IsBaseUnit { get; set; }
    }

    public class PosBatchDto
    {
        public Guid BatchId { get; set; }
        public string BatchNumber { get; set; } = string.Empty;
        public DateTime ExpDate { get; set; }
        public decimal RemainingQuantity { get; set; }
        public int DaysUntilExpiry { get; set; }
    }

    public class CreateOrderRequestDto
    {
        public Guid? CustomerId { get; set; }
        public string? CustomerName { get; set; }
        public string? CustomerPhone { get; set; }
        public string? CustomerAddress { get; set; }
        public decimal DiscountAmount { get; set; }
        public decimal ShippingFee { get; set; }
        public string PaymentMethod { get; set; } = "CASH"; // CASH, BANK_TRANSFER, E_WALLET
        public decimal AmountPaid { get; set; }
        public string? Note { get; set; }
        public List<CreateOrderItemRequestDto> Items { get; set; } = new();
    }

    public class CreateOrderItemRequestDto
    {
        public Guid MedicineId { get; set; }
        public Guid UnitId { get; set; }
        public Guid? BatchId { get; set; } // Tùy chọn; nếu null hệ thống phân bổ theo FEFO
        public decimal Quantity { get; set; }
        public decimal OriginalUnitPrice { get; set; }
        public decimal UnitPrice { get; set; }
        public decimal DiscountAmount { get; set; }
        public int DiscountPercent { get; set; }
    }

    public class CreateOrderResponseDto
    {
        public bool Success { get; set; }
        public string Message { get; set; } = string.Empty;
        public Guid? OrderId { get; set; }
        public string? OrderCode { get; set; }
        public decimal FinalAmount { get; set; }
        public decimal ChangeAmount { get; set; }
    }
}
