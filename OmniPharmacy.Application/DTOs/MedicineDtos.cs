using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;

namespace OmniPharmacy.Application.DTOs
{
    public class MedicineListViewModel
    {
        public List<MedicineListItemDto> Items { get; set; } = new();
        public int PageNumber { get; set; } = 1;
        public int PageSize { get; set; } = 10;
        public int TotalCount { get; set; }
        public int TotalPages => (int)Math.Ceiling((double)TotalCount / PageSize);
        public bool HasPreviousPage => PageNumber > 1;
        public bool HasNextPage => PageNumber < TotalPages;

        public string? SearchTerm { get; set; }
        public Guid? CategoryId { get; set; }
        public string? StatusFilter { get; set; }
        public List<CategoryOptionDto> Categories { get; set; } = new();
    }

    public class CategoryOptionDto
    {
        public Guid Id { get; set; }
        public string Name { get; set; } = string.Empty;
    }

    public class MedicineListItemDto
    {
        public Guid Id { get; set; }
        public string Code { get; set; } = string.Empty;
        public string Name { get; set; } = string.Empty;
        public string RegistrationNo { get; set; } = string.Empty;
        public string CategoryName { get; set; } = string.Empty;
        public string ActiveIngredient { get; set; } = string.Empty;
        public string Manufacturer { get; set; } = string.Empty;
        public bool IsPrescription { get; set; }
        public bool IsActive { get; set; }
        public string? ImageUrl { get; set; }
        public decimal TotalStockQuantity { get; set; }
        public string BaseUnitName { get; set; } = string.Empty;
        public decimal BaseUnitSalePrice { get; set; }
        public List<string> UnitsSummary { get; set; } = new();
    }

    public class MedicineCreateUpdateDto
    {
        public Guid? Id { get; set; }

        [Required(ErrorMessage = "Vui lòng chọn danh mục bánh")]
        [Display(Name = "Danh mục")]
        public Guid CategoryId { get; set; }

        [Required(ErrorMessage = "Mã bánh không được để trống")]
        [StringLength(50, ErrorMessage = "Mã bánh không vượt quá 50 ký tự")]
        [Display(Name = "Mã bánh")]
        public string Code { get; set; } = string.Empty;

        [Required(ErrorMessage = "Tên bánh không được để trống")]
        [StringLength(255, ErrorMessage = "Tên bánh không vượt quá 255 ký tự")]
        [Display(Name = "Tên bánh kem / Bánh ngọt")]
        public string Name { get; set; } = string.Empty;

        [Required(ErrorMessage = "Số đăng ký không được để trống")]
        [StringLength(50, ErrorMessage = "Số đăng ký không vượt quá 50 ký tự")]
        [Display(Name = "Mã kiểm định chất lượng")]
        public string RegistrationNo { get; set; } = string.Empty;

        [Required(ErrorMessage = "Thành phần hương vị chính không được để trống")]
        [StringLength(500, ErrorMessage = "Thành phần không vượt quá 500 ký tự")]
        [Display(Name = "Hương vị & Thành phần cốt bánh")]
        public string ActiveIngredient { get; set; } = string.Empty;

        [StringLength(100)]
        [Display(Name = "Hình dạng & Size bánh")]
        public string? DosageForm { get; set; }

        [StringLength(255)]
        [Display(Name = "Quy cách đóng hộp kèm phụ kiện")]
        public string? PackagingSpec { get; set; }

        [Required(ErrorMessage = "Bếp làm bánh không được để trống")]
        [StringLength(200)]
        [Display(Name = "Bếp làm bánh / Thương hiệu")]
        public string Manufacturer { get; set; } = string.Empty;

        [Required(ErrorMessage = "Xuất xứ không được để trống")]
        [StringLength(100)]
        [Display(Name = "Xuất xứ nguyên liệu")]
        public string OriginCountry { get; set; } = "Việt Nam";

        [Display(Name = "Bánh đặt theo mẫu")]
        public bool IsPrescription { get; set; }

        [Display(Name = "Đang kinh doanh")]
        public bool IsActive { get; set; } = true;

        [Display(Name = "Hình ảnh minh họa")]
        [StringLength(500)]
        public string? ImageUrl { get; set; }

        // Danh sách đơn vị tính
        public List<MedicineUnitDto> Units { get; set; } = new();

        // Danh sách danh mục để bind dropdown
        public List<CategoryOptionDto> AvailableCategories { get; set; } = new();
    }

    public class MedicineUnitDto
    {
        public Guid? Id { get; set; }
        public Guid? MedicineId { get; set; }

        [Required(ErrorMessage = "Tên đơn vị không được để trống")]
        [StringLength(50)]
        [Display(Name = "Tên đơn vị")]
        public string UnitName { get; set; } = string.Empty;

        [Range(0.0001, 100000, ErrorMessage = "Tỷ lệ quy đổi phải lớn hơn 0")]
        [Display(Name = "Hệ số quy đổi")]
        public decimal ConversionRate { get; set; } = 1.0000m;

        [Display(Name = "Mã vạch (Barcode)")]
        public string? Barcode { get; set; }

        [Display(Name = "Đơn vị cơ sở")]
        public bool IsBaseUnit { get; set; }

        [Range(0, 1000000000, ErrorMessage = "Giá vốn không hợp lệ")]
        [Display(Name = "Giá nhập (VNĐ)")]
        public decimal CostPrice { get; set; }

        [Range(0, 1000000000, ErrorMessage = "Giá bán không hợp lệ")]
        [Display(Name = "Giá bán lẻ (VNĐ)")]
        public decimal SalePrice { get; set; }
    }

    public class MedicineDetailDto
    {
        public Guid Id { get; set; }
        public string Code { get; set; } = string.Empty;
        public string Name { get; set; } = string.Empty;
        public string RegistrationNo { get; set; } = string.Empty;
        public string CategoryName { get; set; } = string.Empty;
        public string ActiveIngredient { get; set; } = string.Empty;
        public string? DosageForm { get; set; }
        public string? PackagingSpec { get; set; }
        public string Manufacturer { get; set; } = string.Empty;
        public string OriginCountry { get; set; } = string.Empty;
        public bool IsPrescription { get; set; }
        public bool IsActive { get; set; }
        public string? ImageUrl { get; set; }
        public DateTimeOffset CreatedAt { get; set; }
        public DateTimeOffset? UpdatedAt { get; set; }

        public decimal TotalStockQuantity { get; set; }
        public string BaseUnitName { get; set; } = string.Empty;

        public List<MedicineUnitDto> Units { get; set; } = new();
        public List<MedicineBatchDetailDto> Batches { get; set; } = new();
    }

    public class MedicineBatchDetailDto
    {
        public Guid Id { get; set; }
        public string BatchNumber { get; set; } = string.Empty;
        public DateTime MfgDate { get; set; }
        public DateTime ExpDate { get; set; }
        public decimal InitialQuantity { get; set; }
        public decimal RemainingQuantity { get; set; }
        public decimal PurchasePrice { get; set; }
        public string Status { get; set; } = string.Empty;
        public bool IsNearExpiry => ExpDate <= DateTime.UtcNow.AddDays(90);
        public bool IsExpired => ExpDate <= DateTime.UtcNow;
    }
}
