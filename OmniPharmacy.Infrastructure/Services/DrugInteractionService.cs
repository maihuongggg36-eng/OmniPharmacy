using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using OmniPharmacy.Application.DTOs;
using OmniPharmacy.Application.Interfaces;
using OmniPharmacy.Infrastructure.Data;

namespace OmniPharmacy.Infrastructure.Services
{
    public class DrugInteractionService : IDrugInteractionService
    {
        private readonly ApplicationDbContext _context;

        public DrugInteractionService(ApplicationDbContext context)
        {
            _context = context;
        }

        public async Task<DrugInteractionCheckResultDto> CheckInteractionsAsync(
            IEnumerable<Guid> medicineIds,
            CancellationToken cancellationToken = default)
        {
            var distinctIds = medicineIds.Distinct().ToList();
            if (distinctIds.Count < 2)
            {
                return new DrugInteractionCheckResultDto();
            }

            var interactions = await _context.DrugInteractions
                .AsNoTracking()
                .Include(d => d.DrugA)
                .Include(d => d.DrugB)
                .Where(d => d.IsActive
                    && distinctIds.Contains(d.DrugAId)
                    && distinctIds.Contains(d.DrugBId)
                    && d.DrugAId != d.DrugBId)
                .ToListAsync(cancellationToken);

            var result = new DrugInteractionCheckResultDto();
            var seenPairs = new HashSet<string>();

            foreach (var rule in interactions)
            {
                var pairKey = rule.DrugAId.CompareTo(rule.DrugBId) < 0
                    ? $"{rule.DrugAId}_{rule.DrugBId}"
                    : $"{rule.DrugBId}_{rule.DrugAId}";

                if (!seenPairs.Add(pairKey)) continue;

                result.Interactions.Add(new DrugInteractionItemDto
                {
                    DrugAId = rule.DrugAId,
                    DrugAName = rule.DrugA?.Name ?? "Thuốc A",
                    DrugAActiveIngredient = rule.DrugA?.ActiveIngredient ?? "",
                    DrugBId = rule.DrugBId,
                    DrugBName = rule.DrugB?.Name ?? "Thuốc B",
                    DrugBActiveIngredient = rule.DrugB?.ActiveIngredient ?? "",
                    SeverityLevel = rule.SeverityLevel.ToString(),
                    WarningTitle = rule.WarningTitle,
                    WarningMessage = rule.WarningMessage,
                    MechanismDescription = rule.MechanismDescription,
                    ClinicalManagement = rule.ClinicalManagement
                });
            }

            return result;
        }
    }
}

