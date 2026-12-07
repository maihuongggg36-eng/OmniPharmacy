using System;
using System.Collections.Generic;

namespace OmniPharmacy.Application.DTOs
{
    public class SmartSearchSuggestResponseDto
    {
        public string Keyword { get; set; } = string.Empty;
        public List<SmartSearchMedicineItemDto> Medicines { get; set; } = new();
        public List<SmartSearchIngredientItemDto> ActiveIngredients { get; set; } = new();
        public List<SmartSearchIndicationCategoryDto> RelatedCategories { get; set; } = new();
        public int TotalMatches { get; set; }
    }

    public class SmartSearchMedicineItemDto
    {
        public Guid Id { get; set; }
        public string Code { get; set; } = string.Empty;
        public string Name { get; set; } = string.Empty;
        public string ActiveIngredient { get; set; } = string.Empty;
        public string? Indications { get; set; }
        public string? DosageForm { get; set; }
        public string? PackagingSpec { get; set; }
        public string? ImageUrl { get; set; }
        public bool IsPrescription { get; set; }
        public decimal SalePrice { get; set; }
        public string UnitName { get; set; } = string.Empty;
        public string CategoryName { get; set; } = string.Empty;
        public string Url { get; set; } = string.Empty;
        public bool InStock { get; set; }
    }

    public class SmartSearchIngredientItemDto
    {
        public string ActiveIngredient { get; set; } = string.Empty;
        public int MedicineCount { get; set; }
        public string SearchUrl { get; set; } = string.Empty;
    }

    public class SmartSearchIndicationCategoryDto
    {
        public Guid Id { get; set; }
        public string Name { get; set; } = string.Empty;
        public string Slug { get; set; } = string.Empty;
        public string MatchedSymptom { get; set; } = string.Empty;
        public int MedicineCount { get; set; }
        public string Url { get; set; } = string.Empty;
    }
}

