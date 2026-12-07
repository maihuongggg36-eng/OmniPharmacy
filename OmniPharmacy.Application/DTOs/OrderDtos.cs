using System;
using System.Collections.Generic;

namespace OmniPharmacy.Application.DTOs
{
    public class OrderListViewModel
    {
        public List<OrderListItemDto> Orders { get; set; } = new();
        public int CurrentPage { get; set; } = 1;
        public int PageSize { get; set; } = 10;
        public int TotalPages { get; set; }
        public int TotalCount { get; set; }
        public string? SearchTerm { get; set; }
        public string? OrderStatus { get; set; }
        public string? PaymentStatus { get; set; }
        public string? Channel { get; set; }
        public DateTime? FromDate { get; set; }
        public DateTime? ToDate { get; set; }

        // Quick Stats
        public int TotalOrdersCount { get; set; }
        public decimal TotalRevenue { get; set; }
        public int PendingOrdersCount { get; set; }
        public int ShippingOrdersCount { get; set; }
        public int CustomerReceivedOrdersCount { get; set; }
        public int CompletedOrdersCount { get; set; }
        public int CancelledOrdersCount { get; set; }
    }

    public class OrderListItemDto
    {
        public Guid Id { get; set; }
        public string OrderCode { get; set; } = string.Empty;
        public DateTimeOffset OrderDate { get; set; }
        public string CustomerName { get; set; } = string.Empty;
        public string? CustomerPhone { get; set; }
        public string? ShippingAddress { get; set; }
        public string CreatorName { get; set; } = string.Empty;
        public string Channel { get; set; } = "POS";
        public int TotalItemsCount { get; set; }
        public decimal FinalAmount { get; set; }
        public string PaymentMethod { get; set; } = "COD";
        public string PaymentStatus { get; set; } = "UNPAID";
        public string OrderStatus { get; set; } = "COMPLETED";
        public string? Note { get; set; }
    }

    public class OrderDetailViewModel
    {
        public Guid Id { get; set; }
        public string OrderCode { get; set; } = string.Empty;
        public DateTimeOffset OrderDate { get; set; }
        public string Channel { get; set; } = "POS";
        public Guid? CustomerId { get; set; }
        public string CustomerName { get; set; } = string.Empty;
        public string? CustomerPhone { get; set; }
        public string? CustomerEmail { get; set; }
        public string CreatorName { get; set; } = string.Empty;
        public string? ShippingAddress { get; set; }
        public string? Note { get; set; }
        public decimal TotalMerchandiseAmount { get; set; }
        public decimal DiscountAmount { get; set; }
        public decimal ShippingFee { get; set; }
        public decimal FinalAmount { get; set; }
        public string PaymentStatus { get; set; } = "UNPAID";
        public string OrderStatus { get; set; } = "COMPLETED";
        public List<OrderDetailItemDto> Items { get; set; } = new();
        public List<PaymentTransactionDto> Transactions { get; set; } = new();
    }

    public class OrderDetailItemDto
    {
        public Guid MedicineId { get; set; }
        public string MedicineCode { get; set; } = string.Empty;
        public string MedicineName { get; set; } = string.Empty;
        public string? ActiveIngredient { get; set; }
        public bool IsPrescription { get; set; }
        public string BatchNumber { get; set; } = string.Empty;
        public DateTime ExpDate { get; set; }
        public string UnitName { get; set; } = string.Empty;
        public decimal Quantity { get; set; }
        public decimal UnitPrice { get; set; }
        public decimal DiscountAmount { get; set; }
        public decimal LineTotal { get; set; }
    }

    public class PaymentTransactionDto
    {
        public Guid Id { get; set; }
        public string PaymentMethod { get; set; } = "CASH";
        public string? TransactionCode { get; set; }
        public decimal Amount { get; set; }
        public DateTimeOffset TransactionTime { get; set; }
        public string Status { get; set; } = "SUCCESS";
    }
}
