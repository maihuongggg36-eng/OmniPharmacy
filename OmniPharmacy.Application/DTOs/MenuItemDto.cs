using System;
using System.Collections.Generic;
using System.Linq;

namespace OmniPharmacy.Application.DTOs
{
    public class MenuItemDto
    {
        public Guid Id { get; set; }
        public Guid MenuId { get; set; }
        public Guid? ParentId { get; set; }
        public string Title { get; set; } = string.Empty;
        public string Url { get; set; } = "#";
        public string? TargetType { get; set; }
        public Guid? TargetId { get; set; }
        public string? CustomUrl { get; set; }
        public string? BadgeText { get; set; }
        public string? BadgeColor { get; set; }
        public string? Icon { get; set; }
        public string? NodePath { get; set; }
        public int SortOrder { get; set; }
        public int DepthLevel { get; set; } = 1;
        public bool IsActive { get; set; } = true;
        public bool IsTargetReachable { get; set; } = true;
        public string? RequiredPermission { get; set; }

        public List<MenuItemDto> Children { get; set; } = new();
        public bool HasChildren => Children != null && Children.Any();

        /// <summary>
        /// Phân loại màu sắc CSS cho Badge dựa theo nhãn nội dung
        /// </summary>
        public string GetBadgeBadgeClass()
        {
            if (string.IsNullOrWhiteSpace(BadgeText)) return "";
            var text = BadgeText.Trim().ToUpperInvariant();
            if (text == "RX" || text == "HOT" || text.Contains("GIẢM") || text.Contains("SALE"))
            {
                return "badge-rx-flair";
            }
            if (text == "MỚI" || text == "NEW" || text.Contains("BÁN CHẠY"))
            {
                return "badge-success-flair";
            }
            return "badge-primary-flair";
        }
    }

    public class MenuTreeDto
    {
        public Guid Id { get; set; }
        public string Code { get; set; } = string.Empty;
        public string Name { get; set; } = string.Empty;
        public bool IsActive { get; set; } = true;
        public List<MenuItemDto> RootItems { get; set; } = new();
    }
}
