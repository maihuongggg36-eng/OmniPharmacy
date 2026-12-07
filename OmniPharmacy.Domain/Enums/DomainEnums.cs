namespace OmniPharmacy.Domain.Enums
{
    public enum ReceiptStatus
    {
        DRAFT,
        PENDING_APPROVAL,
        COMPLETED,
        CANCELLED
    }

    public enum OrderStatus
    {
        PENDING,
        CONFIRMED,
        PROCESSING,
        SHIPPED,
        COMPLETED,
        CANCELLED
    }

    public enum PaymentStatus
    {
        UNPAID,
        PARTIALLY_PAID,
        PAID,
        REFUNDED
    }

    public enum BatchStatus
    {
        ACTIVE,
        WARNING_NEAR_EXPIRY,
        EXPIRED,
        RECALLED,
        DEPLETED
    }
}
