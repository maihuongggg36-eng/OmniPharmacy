using System;

namespace OmniPharmacy.Domain.Exceptions
{
    public class InsufficientStockException : Exception
    {
        public Guid MedicineId { get; }
        public int RequestedQuantity { get; }
        public int AvailableQuantity { get; }

        public InsufficientStockException(string message) : base(message)
        {
        }

        public InsufficientStockException(string message, Guid medicineId, int requestedQty, int availableQty) 
            : base(message)
        {
            MedicineId = medicineId;
            RequestedQuantity = requestedQty;
            AvailableQuantity = availableQty;
        }

        public InsufficientStockException(string message, Exception innerException) 
            : base(message, innerException)
        {
        }
    }
}
