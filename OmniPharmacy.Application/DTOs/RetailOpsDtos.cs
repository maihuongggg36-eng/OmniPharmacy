using System;
using System.Collections.Generic;

namespace OmniPharmacy.Application.DTOs
{
    // ==========================================
    // 1. CRM BỆNH NHÂN & HỒ SƠ Y DƯỢC
    // ==========================================
    public class CrmPatientDto
    {
        public Guid Id { get; set; }
        public string PatientCode { get; set; } = string.Empty;
        public string FullName { get; set; } = string.Empty;
        public string PhoneNumber { get; set; } = string.Empty;
        public string? Email { get; set; }
        public string Gender { get; set; } = "Nữ";
        public int Age { get; set; } = 32;
        public string Address { get; set; } = string.Empty;
        public List<string> Allergies { get; set; } = new();
        public List<string> ChronicIllnesses { get; set; } = new();
        public int TotalOrdersCount { get; set; }
        public decimal TotalSpent { get; set; }
        public DateTimeOffset? LastVisitDate { get; set; }
        public string? PharmacistNote { get; set; }
        public List<PatientOrderHistoryItemDto> RecentOrders { get; set; } = new();
    }

    public class PatientOrderHistoryItemDto
    {
        public string OrderCode { get; set; } = string.Empty;
        public DateTimeOffset CreatedAt { get; set; }
        public decimal TotalAmount { get; set; }
        public string Status { get; set; } = string.Empty;
        public string ItemsSummary { get; set; } = string.Empty;
    }

    public class CrmDashboardSummaryDto
    {
        public int TotalPatients { get; set; }
        public int PatientsWithAllergies { get; set; }
        public int PatientsWithChronicDiseases { get; set; }
        public decimal AverageLtv { get; set; }
        public List<CrmPatientDto> Patients { get; set; } = new();
    }

    // ==========================================
    // 2. THÀNH VIÊN & LOYALTY (TÍCH ĐIỂM)
    // ==========================================
    public class LoyaltyMemberDto
    {
        public Guid Id { get; set; }
        public string MemberCode { get; set; } = string.Empty;
        public string FullName { get; set; } = string.Empty;
        public string PhoneNumber { get; set; } = string.Empty;
        public string Tier { get; set; } = "Đồng"; // Đồng, Bạc, Vàng, Kim Cương
        public string TierBadgeClass => Tier switch
        {
            "Kim Cương" => "bg-info text-white",
            "Vàng" => "bg-warning text-dark",
            "Bạc" => "bg-secondary text-white",
            _ => "bg-light text-dark border"
        };
        public int CurrentPoints { get; set; }
        public int TotalEarnedPoints { get; set; }
        public decimal TotalSpent { get; set; }
        public DateTime? DateOfBirth { get; set; }
        public int? BirthdayRewardClaimedYear { get; set; }
        public DateTimeOffset? BirthdayRewardClaimedAt { get; set; }
        public string? LoyaltyTierOverride { get; set; }
        public bool IsBirthdayToday { get; set; }
        public bool IsRealUser { get; set; }
        public DateTimeOffset JoinDate { get; set; }
        public DateTimeOffset? LastRedeemedDate { get; set; }
    }

    public class LoyaltyTransactionDto
    {
        public Guid Id { get; set; } = Guid.NewGuid();
        public string MemberName { get; set; } = string.Empty;
        public string PhoneNumber { get; set; } = string.Empty;
        public string Type { get; set; } = "EARN"; // EARN, REDEEM, ADJUST
        public int Points { get; set; }
        public int BalanceAfter { get; set; }
        public string ReferenceOrderCode { get; set; } = string.Empty;
        public string Description { get; set; } = string.Empty;
        public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
    }

    public class LoyaltyDashboardDto
    {
        public int TotalPointsInCirculation { get; set; }
        public int DiamondMembersCount { get; set; }
        public int GoldMembersCount { get; set; }
        public int SilverMembersCount { get; set; }
        public int BronzeMembersCount { get; set; }
        public int BirthdayTodayCount { get; set; }
        public int BirthdayClaimedCount { get; set; }
        public int TotalPointsRedeemedThisMonth { get; set; }
        public List<LoyaltyMemberDto> Members { get; set; } = new();
        public List<LoyaltyTransactionDto> RecentTransactions { get; set; } = new();
    }

    // ==========================================
    // 3. HỘP THƯ NỘI BỘ DƯỢC SĨ
    // ==========================================
    public class InternalMailMessageDto
    {
        public Guid Id { get; set; } = Guid.NewGuid();
        public string SenderName { get; set; } = string.Empty;
        public string SenderRole { get; set; } = "Dược sĩ";
        public string Category { get; set; } = "Giao ca"; // Giao ca, Cảnh báo kho, Theo dõi Rx, Thông báo
        public string Priority { get; set; } = "Bình thường"; // Khẩn cấp, Quan trọng, Bình thường
        public string Title { get; set; } = string.Empty;
        public string Content { get; set; } = string.Empty;
        public decimal? CashHandoverAmount { get; set; }
        public string? RxFollowUpCustomer { get; set; }
        public string? RxFollowUpPhone { get; set; }
        public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
        public bool IsRead { get; set; }
    }

    // ==========================================
    // 4. TRUNG TÂM THÔNG BÁO [LIVE]
    // ==========================================
    public class LiveNotificationDto
    {
        public Guid Id { get; set; } = Guid.NewGuid();
        public string EventType { get; set; } = "PRESCRIPTION"; // PRESCRIPTION, INVENTORY, PAYMENT, ORDER
        public string Severity { get; set; } = "INFO"; // DANGER, WARNING, SUCCESS, INFO
        public string Title { get; set; } = string.Empty;
        public string Message { get; set; } = string.Empty;
        public string Source { get; set; } = "Web Khách";
        public string ActionUrl { get; set; } = "#";
        public string ActionText { get; set; } = "Xem chi tiết";
        public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
        public bool IsRead { get; set; }
    }

    // ==========================================
    // 5. AI CẢNH BÁO [AI DDI ENGINE]
    // ==========================================
    public class DrugAlertEventDto
    {
        public Guid Id { get; set; } = Guid.NewGuid();
        public string AlertCode { get; set; } = string.Empty;
        public string CustomerName { get; set; } = string.Empty;
        public string PhoneNumber { get; set; } = string.Empty;
        public string DrugA_Name { get; set; } = string.Empty;
        public string DrugB_Name { get; set; } = string.Empty;
        public string ActiveIngredientA { get; set; } = string.Empty;
        public string ActiveIngredientB { get; set; } = string.Empty;
        public string SeverityLevel { get; set; } = "CONTRAINDICATION"; // CONTRAINDICATION, SEVERE, MILD
        public string SeverityLabel => SeverityLevel switch
        {
            "CONTRAINDICATION" => "Chống chỉ định cấm dùng",
            "SEVERE" => "Cảnh báo tương tác nặng",
            _ => "Tương tác dược lực học nhẹ"
        };
        public string SeverityBadgeClass => SeverityLevel switch
        {
            "CONTRAINDICATION" => "bg-danger",
            "SEVERE" => "bg-warning text-dark",
            _ => "bg-info text-white"
        };
        public string Mechanism { get; set; } = string.Empty;
        public string ClinicalRecommendation { get; set; } = string.Empty;
        public string CustomerDecision { get; set; } = string.Empty;
        public DateTimeOffset DetectedAt { get; set; } = DateTimeOffset.UtcNow;
    }

    public class DrugAlertDashboardDto
    {
        public int TotalAlertsTriggered { get; set; }
        public int ContraindicationsBlocked { get; set; }
        public int SevereWarnings { get; set; }
        public decimal CustomerSwapRate { get; set; }
        public List<DrugAlertEventDto> RecentAlerts { get; set; } = new();
    }
}

