using System;
using System.Collections.Generic;
using Microsoft.AspNetCore.Http;

namespace OmniPharmacy.Application.DTOs
{
    public class PrescriptionUploadRequestDto
    {
        public string PatientName { get; set; } = string.Empty;
        public string PatientPhone { get; set; } = string.Empty;
        public string? DoctorDiagnosis { get; set; }
        public string? HealthNotes { get; set; }
        public IFormFile? PrescriptionFile { get; set; }
        public string? PrescriptionImageUrl { get; set; }
    }

    public class PrescriptionListItemDto
    {
        public Guid Id { get; set; }
        public string SubmissionCode { get; set; } = string.Empty;
        public Guid? CustomerId { get; set; }
        public string PatientName { get; set; } = string.Empty;
        public string PatientPhone { get; set; } = string.Empty;
        public string? DoctorDiagnosis { get; set; }
        public string? HealthNotes { get; set; }
        public string PrescriptionImageUrl { get; set; } = string.Empty;
        public string Status { get; set; } = "SUBMITTED";
        public string StatusText => Status switch
        {
            "SUBMITTED" => "Chờ tiếp nhận",
            "UNDER_REVIEW" => "Đang thẩm định",
            "ORDER_CREATED" => "Đã tạo đơn bánh",
            "REJECTED" => "Đã từ chối",
            _ => Status
        };
        public string StatusBadgeClass => Status switch
        {
            "SUBMITTED" => "bg-warning text-dark",
            "UNDER_REVIEW" => "bg-info text-white",
            "ORDER_CREATED" => "bg-success text-white",
            "REJECTED" => "bg-danger text-white",
            _ => "bg-secondary text-white"
        };
        public Guid? AssignedPharmacistId { get; set; }
        public string? AssignedPharmacistName { get; set; }
        public string? PharmacistNotes { get; set; }
        public string? RejectionReason { get; set; }
        public Guid? OrderId { get; set; }
        public string? OrderCode { get; set; }
        public decimal? OrderFinalAmount { get; set; }
        public string? OrderStatus { get; set; }
        public string? PaymentStatus { get; set; }
        public DateTimeOffset CreatedAt { get; set; }
        public DateTimeOffset? ReviewedAt { get; set; }
        public int ItemCount { get; set; }
    }

    public class PrescriptionPrescribeItemDto
    {
        public Guid Id { get; set; }
        public Guid MedicineId { get; set; }
        public string MedicineCode { get; set; } = string.Empty;
        public string MedicineName { get; set; } = string.Empty;
        public string ActiveIngredient { get; set; } = string.Empty;
        public Guid UnitId { get; set; }
        public string UnitName { get; set; } = string.Empty;
        public decimal Quantity { get; set; }
        public decimal UnitPrice { get; set; }
        public decimal LineTotal => Quantity * UnitPrice;
        public string? DosageInstruction { get; set; }
    }

    public class PrescriptionReviewDetailDto
    {
        public Guid Id { get; set; }
        public string SubmissionCode { get; set; } = string.Empty;
        public Guid? CustomerId { get; set; }
        public string PatientName { get; set; } = string.Empty;
        public string PatientPhone { get; set; } = string.Empty;
        public string? DoctorDiagnosis { get; set; }
        public string? HealthNotes { get; set; }
        public string PrescriptionImageUrl { get; set; } = string.Empty;
        public string Status { get; set; } = "SUBMITTED";
        public Guid? AssignedPharmacistId { get; set; }
        public string? AssignedPharmacistName { get; set; }
        public string? PharmacistNotes { get; set; }
        public string? RejectionReason { get; set; }
        public Guid? OrderId { get; set; }
        public string? OrderCode { get; set; }
        public decimal? OrderFinalAmount { get; set; }
        public DateTimeOffset CreatedAt { get; set; }
        public DateTimeOffset? ReviewedAt { get; set; }
        public List<PrescriptionPrescribeItemDto> Items { get; set; } = new();
    }

    public class PrescribeItemInputDto
    {
        public Guid MedicineId { get; set; }
        public Guid UnitId { get; set; }
        public decimal Quantity { get; set; }
        public decimal UnitPrice { get; set; }
        public string? DosageInstruction { get; set; }
    }

    public class PrescriptionConvertToOrderRequestDto
    {
        public Guid SubmissionId { get; set; }
        public string? ShippingAddress { get; set; }
        public string? PharmacistNotes { get; set; }
        public List<PrescribeItemInputDto> Items { get; set; } = new();
    }

    public class PrescriptionRejectRequestDto
    {
        public Guid SubmissionId { get; set; }
        public string Reason { get; set; } = string.Empty;
    }

    public class MedicineSearchItemDto
    {
        public Guid Id { get; set; }
        public string Code { get; set; } = string.Empty;
        public string Name { get; set; } = string.Empty;
        public string ActiveIngredient { get; set; } = string.Empty;
        public bool IsPrescription { get; set; }
        public string ImageUrl { get; set; } = string.Empty;
        public List<PrescriptionMedicineUnitOptionDto> Units { get; set; } = new();
    }

    public class PrescriptionMedicineUnitOptionDto
    {
        public Guid Id { get; set; }
        public string UnitName { get; set; } = string.Empty;
        public decimal SalePrice { get; set; }
        public bool IsBaseUnit { get; set; }
    }
}
