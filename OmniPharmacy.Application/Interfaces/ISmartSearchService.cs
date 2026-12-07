using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using OmniPharmacy.Application.DTOs;

namespace OmniPharmacy.Application.Interfaces
{
    public interface ISmartSearchService
    {
        Task<SmartSearchSuggestResponseDto> GetSuggestionsAsync(string? keyword, CancellationToken cancellationToken = default);
        Task<List<ClientMedicineCardDto>> SearchMedicinesAsync(string? keyword, bool? isPrescription, Guid? categoryId, CancellationToken cancellationToken = default);
    }
}

