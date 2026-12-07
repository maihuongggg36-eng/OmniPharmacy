using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using OmniPharmacy.Application.DTOs;

namespace OmniPharmacy.Application.Interfaces
{
    public interface IDrugInteractionService
    {
        Task<DrugInteractionCheckResultDto> CheckInteractionsAsync(IEnumerable<Guid> medicineIds, CancellationToken cancellationToken = default);
    }
}

