using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using OmniPharmacy.Application.DTOs;
using OmniPharmacy.Domain.Entities;

namespace OmniPharmacy.Application.Interfaces
{
    public interface IPrescriptionService
    {
        Task<PrescriptionSubmission> CreateSubmissionAsync(PrescriptionUploadRequestDto dto, Guid? customerId, string uploadFolder, CancellationToken cancellationToken = default);
        Task<List<PrescriptionListItemDto>> GetSubmissionsAsync(string? status = null, string? search = null, CancellationToken cancellationToken = default);
        Task<List<PrescriptionListItemDto>> GetCustomerPrescriptionsAsync(Guid customerId, CancellationToken cancellationToken = default);
        Task<PrescriptionReviewDetailDto?> GetReviewDetailAsync(Guid id, CancellationToken cancellationToken = default);
        Task<bool> AssignPharmacistAsync(Guid submissionId, Guid pharmacistId, CancellationToken cancellationToken = default);
        Task<Order> ConvertToOrderAsync(PrescriptionConvertToOrderRequestDto request, Guid pharmacistId, CancellationToken cancellationToken = default);
        Task<bool> RejectSubmissionAsync(PrescriptionRejectRequestDto request, Guid pharmacistId, CancellationToken cancellationToken = default);
        Task<List<MedicineSearchItemDto>> SearchMedicinesForPrescriptionAsync(string term, CancellationToken cancellationToken = default);
    }
}

