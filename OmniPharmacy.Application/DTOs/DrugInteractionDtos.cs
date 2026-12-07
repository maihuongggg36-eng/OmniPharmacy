using System;
using System.Collections.Generic;
using System.Linq;

namespace OmniPharmacy.Application.DTOs
{
    public class DrugInteractionCheckRequestDto
    {
        public List<Guid> MedicineIds { get; set; } = new();
    }

    public class DrugInteractionItemDto
    {
        public Guid DrugAId { get; set; }
        public string DrugAName { get; set; } = string.Empty;
        public string DrugAActiveIngredient { get; set; } = string.Empty;

        public Guid DrugBId { get; set; }
        public string DrugBName { get; set; } = string.Empty;
        public string DrugBActiveIngredient { get; set; } = string.Empty;

        public string SeverityLevel { get; set; } = "MAJOR";
        public string WarningTitle { get; set; } = string.Empty;
        public string WarningMessage { get; set; } = string.Empty;
        public string? MechanismDescription { get; set; }
        public string? ClinicalManagement { get; set; }

        public string BadgeClass => SeverityLevel switch
        {
            "CONTRAINDICATED" => "bg-danger text-white",
            "MAJOR" => "bg-danger-subtle text-danger border border-danger",
            "MODERATE" => "bg-warning-subtle text-dark border border-warning",
            _ => "bg-info-subtle text-info border border-info"
        };

        public string SeverityBadgeText => SeverityLevel switch
        {
            "CONTRAINDICATED" => "CHỐNG CHỈ ĐỊNH CẤM DÙNG",
            "MAJOR" => "NGUY HIỂM NGHIÊM TRỌNG",
            "MODERATE" => "CẦN THẬN TRỌNG",
            _ => "LƯU Ý THEO DÕI"
        };
    }

    public class DrugInteractionCheckResultDto
    {
        public bool HasInteractions => Interactions.Count > 0;
        public bool HasContraindications => Interactions.Any(i => i.SeverityLevel == "CONTRAINDICATED");
        public int TotalInteractions => Interactions.Count;
        public List<DrugInteractionItemDto> Interactions { get; set; } = new();
    }
}

