using System;
using System.Collections.Generic;

namespace OmniPharmacy.Domain.Entities
{
    public class Cart : BaseEntity
    {
        public Guid? UserId { get; set; }
        public string? SessionId { get; set; }
        public string Channel { get; set; } = "WEB";

        public virtual User? User { get; set; }
        public virtual ICollection<CartItem> Items { get; set; } = new List<CartItem>();
    }

    public class CartItem : BaseEntity
    {
        public Guid CartId { get; set; }
        public Guid MedicineId { get; set; }
        public Guid UnitId { get; set; }
        public decimal Quantity { get; set; }

        public virtual Cart Cart { get; set; } = null!;
        public virtual Medicine Medicine { get; set; } = null!;
        public virtual MedicineUnit Unit { get; set; } = null!;
    }

    public class Order : BaseEntity
    {
        public string OrderCode { get; set; } = string.Empty;
        public string Channel { get; set; } = "POS";
        public Guid? CustomerId { get; set; }
        public Guid? CreatorId { get; set; }
        public DateTimeOffset OrderDate { get; set; } = DateTimeOffset.UtcNow;
        public decimal TotalMerchandiseAmount { get; set; }
        public decimal DiscountAmount { get; set; }
        public decimal ShippingFee { get; set; }
        public decimal FinalAmount { get; set; }
        public string PaymentStatus { get; set; } = "UNPAID";
        public string OrderStatus { get; set; } = "COMPLETED";
        public string? ShippingAddress { get; set; }
        public string? Note { get; set; }

        public virtual User? Customer { get; set; }
        public virtual User? Creator { get; set; }
        public virtual PrescriptionSubmission? PrescriptionSubmission { get; set; }
        public virtual ICollection<OrderItem> Items { get; set; } = new List<OrderItem>();
        public virtual ICollection<PaymentTransaction> Transactions { get; set; } = new List<PaymentTransaction>();
    }

    public class OrderItem
    {
        public Guid Id { get; set; } = Guid.NewGuid();
        public Guid OrderId { get; set; }
        public Guid MedicineId { get; set; }
        public Guid BatchId { get; set; }
        public Guid UnitId { get; set; }
        public decimal Quantity { get; set; }
        public decimal UnitPrice { get; set; }
        public decimal DiscountAmount { get; set; }
        public decimal LineTotal { get; set; }

        public virtual Order Order { get; set; } = null!;
        public virtual Medicine Medicine { get; set; } = null!;
        public virtual MedicineBatch Batch { get; set; } = null!;
        public virtual MedicineUnit Unit { get; set; } = null!;
    }

    public class PaymentTransaction
    {
        public Guid Id { get; set; } = Guid.NewGuid();
        public Guid OrderId { get; set; }
        public string PaymentMethod { get; set; } = "CASH";
        public string? TransactionCode { get; set; }
        public decimal Amount { get; set; }
        public DateTimeOffset TransactionTime { get; set; } = DateTimeOffset.UtcNow;
        public string Status { get; set; } = "SUCCESS";
        public string? PayloadResponse { get; set; }

        public virtual Order Order { get; set; } = null!;
    }

    public class AuditLog
    {
        public Guid Id { get; set; } = Guid.NewGuid();
        public string TableName { get; set; } = string.Empty;
        public string RecordId { get; set; } = string.Empty;
        public string Action { get; set; } = string.Empty;
        public Guid? ChangedBy { get; set; }
        public DateTimeOffset ChangedAt { get; set; } = DateTimeOffset.UtcNow;
        public string? OldValues { get; set; }
        public string? NewValues { get; set; }
        public string? IpAddress { get; set; }

        public virtual User? User { get; set; }
    }
}

