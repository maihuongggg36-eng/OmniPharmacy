namespace OmniPharmacy.Domain.Enums
{
    public enum InteractionSeverity
    {
        CONTRAINDICATED, // Chống chỉ định tuyệt đối (cấm phối hợp)
        MAJOR,           // Nguy hiểm nghiêm trọng (đe dọa tính mạng/tổn thương cơ quan)
        MODERATE,        // Cảnh báo vừa (thay đổi hiệu quả điều trị/tác dụng phụ)
        MINOR            // Nhẹ (cần lưu ý)
    }
}

