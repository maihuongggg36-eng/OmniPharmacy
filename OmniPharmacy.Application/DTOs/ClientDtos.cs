using System;
using System.Collections.Generic;
using System.Linq;
using OmniPharmacy.Domain.Entities;

namespace OmniPharmacy.Application.DTOs
{
    public class ClientMedicineCardDto
    {
        public Guid Id { get; set; }
        public string Code { get; set; } = string.Empty;
        public string Name { get; set; } = string.Empty;
        public string CategoryName { get; set; } = string.Empty;
        public string CategorySlug { get; set; } = string.Empty;
        public string ActiveIngredient { get; set; } = string.Empty;
        public string RegistrationNo { get; set; } = string.Empty;
        public string? Indications { get; set; }
        public string? DosageForm { get; set; }
        public string? PackagingSpec { get; set; }
        public string Manufacturer { get; set; } = string.Empty;
        public string OriginCountry { get; set; } = string.Empty;
        public bool IsPrescription { get; set; }
        public Guid PrimaryUnitId { get; set; }
        public string PrimaryUnitName { get; set; } = "Hộp";
        public decimal SalePrice { get; set; }
        public int DiscountPercent { get; set; } = 0;
        public decimal OriginalPrice => SalePrice;
        public decimal DiscountedPrice => DiscountPercent > 0 ? Math.Round(SalePrice * (100 - DiscountPercent) / 100m) : SalePrice;
        public bool HasDiscount => DiscountPercent > 0;
        public decimal TotalAvailableQuantity { get; set; }
        public bool InStock => TotalAvailableQuantity > 0;
        public string ImageUrl { get; set; } = "/images/medicines/medicine-default.png";
        public DateTimeOffset LastUpdatedAt { get; set; }
    }

    public class ClientCategoryCardDto
    {
        public Guid Id { get; set; }
        public string Name { get; set; } = string.Empty;
        public string Slug { get; set; } = string.Empty;
        public string Icon { get; set; } = "bi-capsule";
        public string ColorClass { get; set; } = "emerald";
        public int MedicineCount { get; set; }
        public int DiscountPercent { get; set; } = 0;
    }

    public class CartItemDto
    {
        public Guid MedicineId { get; set; }
        public Guid UnitId { get; set; }
        public Guid CategoryId { get; set; }
        public string CategoryName { get; set; } = string.Empty;
        public string MedicineName { get; set; } = string.Empty;
        public string UnitName { get; set; } = "Hộp";
        public int DiscountPercent { get; set; } = 0;
        public decimal OriginalUnitPrice { get; set; }
        public decimal UnitPrice { get; set; }
        public int Quantity { get; set; } = 1;
        public decimal OriginalLineTotal => (OriginalUnitPrice > 0 ? OriginalUnitPrice : UnitPrice) * Quantity;
        public decimal LineTotal => UnitPrice * Quantity;
        public decimal DiscountAmount => Math.Max(0, OriginalLineTotal - LineTotal);
        public bool HasDiscount => DiscountPercent > 0 && DiscountAmount > 0;
        public bool IsPrescription { get; set; }
        public bool IsSelected { get; set; } = true;
        public string ImageUrl { get; set; } = "/images/medicines/medicine-default.png";
        public decimal AvailableQuantity { get; set; }
        public decimal UnitConversionRate { get; set; } = 1m;
        public int MaxOrderableQuantity => UnitConversionRate > 0 ? (int)Math.Floor(AvailableQuantity / UnitConversionRate) : (int)Math.Floor(AvailableQuantity);
        public bool InStock => MaxOrderableQuantity > 0;
    }

    public class CartSummaryDto
    {
        public List<CartItemDto> Items { get; set; } = new();
        public int TotalItems => Items.Sum(i => i.Quantity);
        public int OutOfStockCount => Items.Count(i => !i.InStock);
        public int SelectedLineCount => Items.Count(i => i.IsSelected && i.InStock);
        public int SelectedItemsCount => Items.Where(i => i.IsSelected && i.InStock).Sum(i => i.Quantity);
        public decimal OriginalSubTotal => Items.Sum(i => i.OriginalLineTotal);
        public decimal TotalDiscountAmount => Items.Sum(i => i.DiscountAmount);
        public decimal SubTotal => Items.Sum(i => i.LineTotal);
        public decimal SelectedOriginalSubTotal => Items.Where(i => i.IsSelected && i.InStock).Sum(i => i.OriginalLineTotal);
        public decimal SelectedDiscountAmount => Items.Where(i => i.IsSelected && i.InStock).Sum(i => i.DiscountAmount);
        public decimal SelectedSubTotal => Items.Where(i => i.IsSelected && i.InStock).Sum(i => i.LineTotal);
        public bool SelectedHasDiscount => SelectedDiscountAmount > 0;
        public bool HasDiscount => TotalDiscountAmount > 0;
        public decimal FreeShippingThreshold { get; set; } = 300000m;
        public decimal AmountNeededForFreeShipping => Math.Max(0, FreeShippingThreshold - SubTotal);
        public bool HasFreeShipping => SubTotal >= FreeShippingThreshold;
        public int FreeShippingPercentage => SubTotal >= FreeShippingThreshold ? 100 : (int)Math.Min(100, Math.Round(SubTotal / FreeShippingThreshold * 100));
        public decimal SelectedAmountNeededForFreeShipping => SelectedSubTotal <= 0 ? FreeShippingThreshold : Math.Max(0, FreeShippingThreshold - SelectedSubTotal);
        public bool SelectedHasFreeShipping => SelectedSubTotal >= FreeShippingThreshold;
        public int SelectedFreeShippingPercentage => SelectedSubTotal <= 0 ? 0 : (SelectedSubTotal >= FreeShippingThreshold ? 100 : (int)Math.Min(100, Math.Round(SelectedSubTotal / FreeShippingThreshold * 100)));
        public bool HasPrescriptionItems => Items.Any(i => i.IsPrescription);
    }

    public class SmartSearchResultDto
    {
        public Guid Id { get; set; }
        public string Name { get; set; } = string.Empty;
        public string ActiveIngredient { get; set; } = string.Empty;
        public string RegistrationNo { get; set; } = string.Empty;
        public string CategoryName { get; set; } = string.Empty;
        public decimal SalePrice { get; set; }
        public string UnitName { get; set; } = "Hộp";
        public bool IsPrescription { get; set; }
        public bool InStock { get; set; }
        public string? ImageUrl { get; set; }
        public string Url { get; set; } = "#";
    }

    public class GiftCakeOptionDto
    {
        public Guid MedicineId { get; set; }
        public Guid UnitId { get; set; }
        public string MedicineName { get; set; } = string.Empty;
        public string UnitName { get; set; } = "Cái";
        public string CategoryName { get; set; } = string.Empty;
        public decimal OriginalPrice { get; set; }
        public string ImageUrl { get; set; } = "/images/medicines/medicine-default.svg";
    }

    public class BirthdayPrivilegeDto
    {
        public bool IsAuthenticated { get; set; }
        public Guid? UserId { get; set; }
        public string CustomerName { get; set; } = string.Empty;
        public string Tier { get; set; } = "Đồng";
        public string TierCode { get; set; } = "BRONZE"; // BRONZE, SILVER, GOLD, DIAMOND
        public decimal TotalSpent { get; set; }
        public DateTime? DateOfBirth { get; set; }
        public bool IsBirthdayToday { get; set; }
        public bool IsEligibleToday { get; set; }
        public bool AlreadyClaimedThisYear { get; set; }
        public int? ClaimedYear { get; set; }
        public DateTimeOffset? ClaimedAt { get; set; }
        public int? DaysUntilBirthday { get; set; }

        // Phương án được áp dụng: SILVER_50K | SILVER_FREE_CAKE | GOLD_40_PERCENT | NONE
        public string SelectedChoice { get; set; } = "NONE";
        public Guid? SelectedGiftMedicineId { get; set; }
        public Guid? SelectedGiftUnitId { get; set; }
        public string? SelectedGiftName { get; set; }
        public string? SelectedGiftUnitName { get; set; }
        public decimal SelectedGiftPrice { get; set; }
        public string? SelectedGiftImageUrl { get; set; }

        public decimal BirthdayDiscountAmount { get; set; }
        public string BenefitHeadline { get; set; } = string.Empty;
        public string BenefitSubtext { get; set; } = string.Empty;
        public decimal AmountToNextTier { get; set; }
        public string? NextTierName { get; set; }

        public List<GiftCakeOptionDto> AvailableGiftCakes { get; set; } = new();
    }

    public class ClientHomeViewModel
    {
        public List<Banner> HeroBanners { get; set; } = new();
        public List<ClientCategoryCardDto> Categories { get; set; } = new();
        public List<ClientMedicineCardDto> OtcMedicines { get; set; } = new();
        public List<ClientMedicineCardDto> RxMedicines { get; set; } = new();
        public List<Article> Articles { get; set; } = new();
        public int TotalMedicines { get; set; }
    }
}
