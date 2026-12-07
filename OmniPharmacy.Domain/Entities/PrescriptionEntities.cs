using System;
using System.Collections.Generic;

namespace OmniPharmacy.Domain.Entities
{
    public class PrescriptionSubmission : BaseEntity
    {
        public string SubmissionCode { get; set; } = string.Empty;
        public Guid? CustomerId { get; set; }
        public string PatientName { get; set; } = string.Empty;
        public string PatientPhone { get; set; } = string.Empty;
        public string? DoctorDiagnosis { get; set; }
        public string? HealthNotes { get; set; }
        public string PrescriptionImageUrl { get; set; } = string.Empty;
        public string Status { get; set; } = "SUBMITTED"; // SUBMITTED, UNDER_REVIEW, ORDER_CREATED, REJECTED
        public Guid? AssignedPharmacistId { get; set; }
        public string? PharmacistNotes { get; set; }
        public string? RejectionReason { get; set; }
        public Guid? OrderId { get; set; }
        public DateTimeOffset? ReviewedAt { get; set; }

        public virtual User? Customer { get; set; }
        public virtual User? AssignedPharmacist { get; set; }
        public virtual Order? Order { get; set; }
        public virtual ICollection<PrescriptionItem> Items { get; set; } = new List<PrescriptionItem>();
    }

    public class PrescriptionItem
    {
        public Guid Id { get; set; } = Guid.NewGuid();
        public Guid PrescriptionSubmissionId { get; set; }
        public Guid MedicineId { get; set; }
        public Guid UnitId { get; set; }
        public decimal Quantity { get; set; }
        public decimal UnitPrice { get; set; }
        public decimal LineTotal { get; set; }
        public string? DosageInstruction { get; set; } // Hướng dẫn liều dùng bác sĩ ghi (VD: Sáng 1v, Chiều 1v sau ăn)

        public virtual PrescriptionSubmission PrescriptionSubmission { get; set; } = null!;
        public virtual Medicine Medicine { get; set; } = null!;
        public virtual MedicineUnit Unit { get; set; } = null!;
    }
}

