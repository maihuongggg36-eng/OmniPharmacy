using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;

namespace OmniPharmacy.Application.DTOs
{
    public class SupplierListViewModel
    {
        public List<SupplierDto> Items { get; set; } = new();
        public int PageNumber { get; set; } = 1;
        public int PageSize { get; set; } = 10;
        public int TotalCount { get; set; }
        public int TotalPages => (int)Math.Ceiling((double)TotalCount / PageSize);
        public bool HasPreviousPage => PageNumber > 1;
        public bool HasNextPage => PageNumber < TotalPages;

        public string? SearchTerm { get; set; }
        public string? StatusFilter { get; set; }
    }

    public class SupplierDto
    {
        public Guid Id { get; set; }
        public string SupplierCode { get; set; } = string.Empty;
        public string Name { get; set; } = string.Empty;
        public string? TaxCode { get; set; }
        public string Phone { get; set; } = string.Empty;
        public string? Email { get; set; }
        public string? Address { get; set; }
        public bool IsActive { get; set; }
        public int ReceiptsCount { get; set; }
        public DateTimeOffset CreatedAt { get; set; }
    }

    public class SupplierCreateUpdateDto
    {
        public Guid? Id { get; set; }

        [Required(ErrorMessage = "Mã nhà cung cấp không được để trống")]
        [StringLength(50, ErrorMessage = "Mã NCC tối đa 50 ký tự")]
        [Display(Name = "Mã nhà cung cấp")]
        public string SupplierCode { get; set; } = string.Empty;

        [Required(ErrorMessage = "Tên nhà cung cấp không được để trống")]
        [StringLength(255, ErrorMessage = "Tên NCC tối đa 255 ký tự")]
        [Display(Name = "Tên nhà cung cấp")]
        public string Name { get; set; } = string.Empty;

        [StringLength(50, ErrorMessage = "Mã số thuế tối đa 50 ký tự")]
        [Display(Name = "Mã số thuế")]
        public string? TaxCode { get; set; }

        [Required(ErrorMessage = "Số điện thoại không được để trống")]
        [StringLength(20, ErrorMessage = "Số điện thoại tối đa 20 ký tự")]
        [Phone(ErrorMessage = "Số điện thoại không đúng định dạng")]
        [Display(Name = "Số điện thoại")]
        public string Phone { get; set; } = string.Empty;

        [EmailAddress(ErrorMessage = "Email không đúng định dạng")]
        [StringLength(100, ErrorMessage = "Email tối đa 100 ký tự")]
        [Display(Name = "Email liên hệ")]
        public string? Email { get; set; }

        [StringLength(500, ErrorMessage = "Địa chỉ tối đa 500 ký tự")]
        [Display(Name = "Địa chỉ")]
        public string? Address { get; set; }

        [Display(Name = "Đang hợp tác")]
        public bool IsActive { get; set; } = true;
    }
}
