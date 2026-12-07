using System;
using OmniPharmacy.Domain.Enums;

namespace OmniPharmacy.Domain.Entities
{
    public class DrugInteraction : BaseEntity
    {
        public Guid DrugAId { get; set; }
        public Guid DrugBId { get; set; }
        public InteractionSeverity SeverityLevel { get; set; } = InteractionSeverity.MAJOR;
        public string WarningTitle { get; set; } = string.Empty;
        public string WarningMessage { get; set; } = string.Empty;
        public string? MechanismDescription { get; set; }   // Cơ chế dược lý
        public string? ClinicalManagement { get; set; }     // Khuyến cáo xử trí y khoa / Lời khuyên
        public bool IsActive { get; set; } = true;

        public virtual Medicine DrugA { get; set; } = null!;
        public virtual Medicine DrugB { get; set; } = null!;
    }
}

