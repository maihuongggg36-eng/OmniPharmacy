using System;
using System.Collections.Generic;

namespace OmniPharmacy.Application.DTOs
{
    // ==========================================
    // 1. ĐÁNH GIÁ KHÁCH HÀNG
    // ==========================================
    public class CustomerReviewDto
    {
        public Guid Id { get; set; } = Guid.NewGuid();
        public string CustomerName { get; set; } = string.Empty;
        public string PhoneNumber { get; set; } = string.Empty;
        public string MedicineName { get; set; } = string.Empty;
        public int Rating { get; set; } = 5;
        public string Comment { get; set; } = string.Empty;
        public string? PharmacistReply { get; set; }
        public string? RepliedBy { get; set; }
        public bool IsApproved { get; set; } = true;
        public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
    }

    // ==========================================
    // 2. HỘI THOẠI CHAT AI (VIRTUAL PHARMACIST)
    // ==========================================
    public class AiChatSessionDto
    {
        public Guid Id { get; set; } = Guid.NewGuid();
        public string SessionCode { get; set; } = string.Empty;
        public string PatientName { get; set; } = "Bệnh nhân ẩn danh";
        public string PhoneNumber { get; set; } = string.Empty;
        public string PatientInquiry { get; set; } = string.Empty;
        public string AiPharmacistResponse { get; set; } = string.Empty;
        public bool IsEmergency { get; set; }
        public string EmergencyReason { get; set; } = string.Empty;
        public string SafetyCategory { get; set; } = "SAFE"; // SAFE, CAUTION, EMERGENCY
        public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
        public bool IsPharmacistIntervened { get; set; }
    }

    // ==========================================
    // 3. MEDIA ASSET DTO
    // ==========================================
    public class MediaAssetDto
    {
        public Guid Id { get; set; } = Guid.NewGuid();
        public string FileName { get; set; } = string.Empty;
        public string Folder { get; set; } = "Thuốc"; // Thuốc, Toa thuốc, Banners, Pháp lý GPP
        public string FileUrl { get; set; } = string.Empty;
        public string FileSize { get; set; } = "45 KB";
        public string Dimensions { get; set; } = "800x600";
        public string FileType { get; set; } = "image/webp";
        public DateTimeOffset UploadedAt { get; set; } = DateTimeOffset.UtcNow;
    }

    // ==========================================
    // 4. CÀI ĐẶT HỆ THỐNG GPP
    // ==========================================
    public class GppSettingsDto
    {
        public string PharmacyName { get; set; } = "Tiệm Bánh Hương Cake - Chuẩn ATVSTP";
        public string PharmacyAddress { get; set; } = "Số 123 Đường Nguyễn Trãi, Quận 1, TP. Hồ Chí Minh";
        public string LicenseNumber { get; set; } = "142/ATVSTP-2024 (Ban Quản lý ATTP cấp)";
        public string ChiefPharmacist { get; set; } = "Bếp trưởng Hoàng Mai Hương";
        public string PharmacistLicenseNo { get; set; } = "BẾP-TRƯỞNG-01 (Chứng chỉ Quốc tế Patisserie)";
        public string Hotline { get; set; } = "0902 345 678 (Tư vấn 24/7)";
        public string EmergencyPhone { get; set; } = "0912 345 678";
        public string SupportEmail { get; set; } = "cskh@huongcake.vn";
        
        // Cấu hình VietQR
        public string BankName { get; set; } = "MB Bank (Ngân Hàng Quân Đội)";
        public string BankAccountNumber { get; set; } = "0957586241";
        public string BankAccountHolder { get; set; } = "TIEM BANH HUONG CAKE";
        public string VietQrTemplate { get; set; } = "compact2";
    }
}

