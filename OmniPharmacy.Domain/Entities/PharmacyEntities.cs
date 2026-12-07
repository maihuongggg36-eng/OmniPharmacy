using System;
using System.Collections.Generic;

namespace OmniPharmacy.Domain.Entities
{
    public class Category : BaseEntity
    {
        public Guid? ParentId { get; set; }
        public string Name { get; set; } = string.Empty;
        public string Slug { get; set; } = string.Empty;
        public string? NodePath { get; set; }
        public int DiscountPercent { get; set; } = 0;
        public bool IsActive { get; set; } = true;

        public virtual Category? Parent { get; set; }
        public virtual ICollection<Category> SubCategories { get; set; } = new List<Category>();
        public virtual ICollection<Medicine> Medicines { get; set; } = new List<Medicine>();
    }

    public class Supplier : BaseEntity
    {
        public string SupplierCode { get; set; } = string.Empty;
        public string Name { get; set; } = string.Empty;
        public string? TaxCode { get; set; }
        public string Phone { get; set; } = string.Empty;
        public string? Email { get; set; }
        public string? Address { get; set; }
        public bool IsActive { get; set; } = true;

        public virtual ICollection<WarehouseReceipt> Receipts { get; set; } = new List<WarehouseReceipt>();
    }

    public class Medicine : BaseEntity
    {
        public Guid CategoryId { get; set; }
        public string Code { get; set; } = string.Empty;
        public string Name { get; set; } = string.Empty;
        public string RegistrationNo { get; set; } = string.Empty;
        public string ActiveIngredient { get; set; } = string.Empty;
        public string? Indications { get; set; }
        public string? DosageForm { get; set; }
        public string? PackagingSpec { get; set; }
        public string Manufacturer { get; set; } = string.Empty;
        public string OriginCountry { get; set; } = string.Empty;
        public bool IsPrescription { get; set; }
        public string? ImageUrl { get; set; }
        public bool IsActive { get; set; } = true;

        public virtual Category Category { get; set; } = null!;
        public virtual ICollection<MedicineUnit> Units { get; set; } = new List<MedicineUnit>();
        public virtual ICollection<MedicineBatch> Batches { get; set; } = new List<MedicineBatch>();
        public virtual ICollection<DrugInteraction> InteractionsAsDrugA { get; set; } = new List<DrugInteraction>();
        public virtual ICollection<DrugInteraction> InteractionsAsDrugB { get; set; } = new List<DrugInteraction>();
    }

    public class MedicineUnit : BaseEntity
    {
        public Guid MedicineId { get; set; }
        public string UnitName { get; set; } = string.Empty;
        public decimal ConversionRate { get; set; } = 1.0000m;
        public string? Barcode { get; set; }
        public bool IsBaseUnit { get; set; }
        public decimal CostPrice { get; set; }
        public decimal SalePrice { get; set; }

        public virtual Medicine Medicine { get; set; } = null!;
    }

    public class MedicineBatch : BaseEntity
    {
        public Guid MedicineId { get; set; }
        public string BatchNumber { get; set; } = string.Empty;
        public DateTime MfgDate { get; set; }
        public DateTime ExpDate { get; set; }
        public decimal InitialQuantity { get; set; }
        public decimal RemainingQuantity { get; set; }
        public decimal ReservedQuantity { get; set; } = 0.00m;
        public decimal PurchasePrice { get; set; }
        public string Status { get; set; } = "ACTIVE";

        public virtual Medicine Medicine { get; set; } = null!;
        public virtual ICollection<OrderItem> OrderItems { get; set; } = new List<OrderItem>();
        public virtual ICollection<ReceiptDetail> ReceiptDetails { get; set; } = new List<ReceiptDetail>();
    }

    public class WarehouseReceipt : BaseEntity
    {
        public string ReceiptCode { get; set; } = string.Empty;
        public string ReceiptType { get; set; } = "IMPORT_SUPPLIER";
        public Guid? SupplierId { get; set; }
        public Guid CreatedBy { get; set; }
        public DateTimeOffset ReceiptDate { get; set; } = DateTimeOffset.UtcNow;
        public decimal TotalAmount { get; set; }
        public string? Note { get; set; }
        public string Status { get; set; } = "COMPLETED";

        public virtual Supplier? Supplier { get; set; }
        public virtual User Creator { get; set; } = null!;
        public string? ImporterName { get; set; }
        public string? ImporterSignature { get; set; }
        public virtual ICollection<ReceiptDetail> Details { get; set; } = new List<ReceiptDetail>();
    }

    public class ReceiptDetail
    {
        public Guid Id { get; set; } = Guid.NewGuid();
        public Guid ReceiptId { get; set; }
        public Guid MedicineId { get; set; }
        public Guid BatchId { get; set; }
        public Guid UnitId { get; set; }
        public decimal Quantity { get; set; }
        public decimal UnitPrice { get; set; }
        public decimal LineTotal { get; set; }

        public virtual WarehouseReceipt Receipt { get; set; } = null!;
        public virtual Medicine Medicine { get; set; } = null!;
        public virtual MedicineBatch Batch { get; set; } = null!;
        public virtual MedicineUnit Unit { get; set; } = null!;
    }
}
