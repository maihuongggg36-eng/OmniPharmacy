using OmniPharmacy.Web.Authorization;
using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using OmniPharmacy.Application.DTOs;

namespace OmniPharmacy.Web.Controllers
{
    [Authorize]
    [HasPermission("AI_CHAT:VIEW")]
    public class AiChatAdminController : Controller
    {
        private static readonly List<AiChatSessionDto> _sessions = new()
        {
            new()
            {
                Id = Guid.Parse("88888888-8888-8888-8888-888888888801"),
                SessionCode = "AI-CHAT-901",
                PatientName = "Khách đặt tiệc (SĐT: 0912 345 678)",
                PhoneNumber = "0912 345 678",
                PatientInquiry = "Bé nhà mình bị dị ứng rất nặng với đậu phộng và các loại hạt, tiệm bánh có làm được bánh sinh nhật kem bắp không và có đảm bảo tách biệt nguyên liệu hạt không?",
                AiPharmacistResponse = "CẢNH BÁO DỊ ỨNG HẠT NGHIÊM TRỌNG! Hương Cake có quy trình nướng bánh riêng biệt cho khách dị ứng hạt. Bếp trưởng sẽ sử dụng khuôn nướng vô trùng và kem tươi tiệt trùng Anchor hoàn toàn không nhiễm chéo đậu phộng. Đã kích hoạt chế độ giám sát dị ứng cao cấp cho đơn hàng của bạn.",
                IsEmergency = true,
                EmergencyReason = "Khách hàng có tiền sử dị ứng hạt nghiêm trọng (Anaphylaxis risk)",
                SafetyCategory = "EMERGENCY",
                CreatedAt = DateTimeOffset.UtcNow.AddMinutes(-15),
                IsPharmacistIntervened = false
            },
            new()
            {
                Id = Guid.Parse("88888888-8888-8888-8888-888888888802"),
                SessionCode = "AI-CHAT-902",
                PatientName = "Khách hàng Thảo My",
                PhoneNumber = "0988 123 456",
                PatientInquiry = "Mình muốn đặt bánh kem cho người ăn kiêng keto và tiểu đường, tiệm có loại bánh nào phù hợp không?",
                AiPharmacistResponse = "Dạ có ạ! Hương Cake có dòng Bánh Mousse Trái Cây & Bánh Kem Bắp chuyên biệt cho người ăn kiêng, sử dụng 100% đường ăn kiêng Isomalt và whipping cream Pháp nguyên chất, chỉ số đường huyết cực thấp và giữ trọn hương vị tươi mát thanh nhẹ.",
                IsEmergency = false,
                SafetyCategory = "SAFE",
                CreatedAt = DateTimeOffset.UtcNow.AddHours(-1),
                IsPharmacistIntervened = false
            },
            new()
            {
                Id = Guid.Parse("88888888-8888-8888-8888-888888888803"),
                SessionCode = "AI-CHAT-903",
                PatientName = "Trần Văn Hùng",
                PhoneNumber = "0903 888 999",
                PatientInquiry = "Bánh Tiramisu Ý Mascarpone này bảo quản lạnh được bao lâu và mang đi xa 2 tiếng có bị chảy kem không?",
                AiPharmacistResponse = "Bánh Tiramisu sử dụng phô mai Mascarpone tươi nên cần giữ lạnh ở 2 - 5°C, sử dụng ngon nhất trong 48 giờ. Nếu bạn cần mang đi xa 2 tiếng, tiệm bánh Hương Cake sẽ tặng kèm túi giữ nhiệt chuyên dụng và đá khô gel để bảo đảm kết cấu bánh hoàn hảo nhất.",
                IsEmergency = false,
                SafetyCategory = "CAUTION",
                CreatedAt = DateTimeOffset.UtcNow.AddHours(-3),
                IsPharmacistIntervened = true
            }
        };

        public IActionResult Index(string? safetyFilter)
        {
            ViewData["Title"] = "Hội Thoại Chat AI Tư Vấn Bánh";
            var query = _sessions.AsQueryable();
            if (!string.IsNullOrWhiteSpace(safetyFilter) && safetyFilter != "ALL")
            {
                query = query.Where(s => s.SafetyCategory.Equals(safetyFilter, StringComparison.OrdinalIgnoreCase));
            }
            ViewBag.CurrentSafety = safetyFilter ?? "ALL";
            return View(query.OrderByDescending(s => s.CreatedAt).ToList());
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public IActionResult Intervene(Guid id)
        {
            var session = _sessions.FirstOrDefault(s => s.Id == id);
            if (session != null)
            {
                session.IsPharmacistIntervened = true;
                TempData["SuccessMessage"] = $"Bếp trưởng Hương Cake đã tiếp nhận và can thiệp tư vấn trực tiếp cho khách hàng ca {session.SessionCode}!";
            }
            return RedirectToAction(nameof(Index));
        }
    }
}
