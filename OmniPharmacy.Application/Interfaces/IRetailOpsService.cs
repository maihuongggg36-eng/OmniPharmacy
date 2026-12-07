using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using OmniPharmacy.Application.DTOs;

namespace OmniPharmacy.Application.Interfaces
{
    public interface IRetailOpsService
    {
        // 1. CRM
        Task<CrmDashboardSummaryDto> GetCrmDashboardAsync(string? search, string? allergyFilter);
        Task<CrmPatientDto?> GetPatientDetailAsync(Guid patientId);

        // 2. Loyalty
        Task<LoyaltyDashboardDto> GetLoyaltyDashboardAsync(string? search, string? tierFilter);
        Task<bool> AdjustMemberPointsAsync(Guid memberId, int pointsDelta, string reason);
        Task<(bool Success, string Message)> UpdateMemberBirthdayAndTierAsync(Guid memberId, DateTime? dateOfBirth, string? tierOverride, bool resetBirthdayClaim);

        // 3. Internal Mail
        Task<List<InternalMailMessageDto>> GetInternalMessagesAsync(string? categoryFilter);
        Task<InternalMailMessageDto> CreateInternalMessageAsync(InternalMailMessageDto message);

        // 4. Live Notifications
        Task<List<LiveNotificationDto>> GetLiveNotificationsAsync(string? typeFilter);
        Task<bool> MarkNotificationAsReadAsync(Guid id);

        // 5. AI Alerts DDI
        Task<DrugAlertDashboardDto> GetDrugAlertDashboardAsync(string? severityFilter);
    }
}

