using System;

namespace OmniPharmacy.Application.DTOs
{
    public class BannerDto
    {
        public Guid Id { get; set; }
        public string Title { get; set; } = string.Empty;
        public string? Subtitle { get; set; }
        public string? Description { get; set; }
        public string? ButtonText { get; set; }
        public string? BadgeText { get; set; }
        public string ImageUrl { get; set; } = string.Empty;
        public string? TargetUrl { get; set; }
        public string Position { get; set; } = "HOME_HERO";
        public int DisplayOrder { get; set; } = 1;
        public bool IsActive { get; set; } = true;
        public string? FontFamily { get; set; } = "Playfair Display";
        public int TitleFontSize { get; set; } = 36;
        public int SubtitleFontSize { get; set; } = 15;
        public int DescriptionFontSize { get; set; } = 14;
        public string? TextAlign { get; set; } = "left";
        public string? FrameStyle { get; set; } = "modern-rounded";
        public int BorderRadius { get; set; } = 22;
        public int BorderWidth { get; set; } = 1;
        public string? BorderStyle { get; set; } = "solid";
        public string? BorderColor { get; set; } = "#F4E3DF";
        public string? BgColor { get; set; } = "pastel-pink";
        public int BannerHeight { get; set; } = 360;
        public string? BannerWidth { get; set; } = "100%";
        public string? ImageFit { get; set; } = "cover";
        public int ImageHeight { get; set; } = 240;
        public int ImageWidth { get; set; } = 100;
        public string? ImageShape { get; set; } = "rounded";
        public string? ImagePosition { get; set; } = "side";
        public string? LayoutType { get; set; } = "split_modern";
        public string? TextColor { get; set; } = "#3B2D2C";
        public string? SubtitleColor { get; set; } = "#E87A90";
        public string? DescriptionColor { get; set; } = "#7A6967";
        public string? ButtonBgColor { get; set; } = "#E87A90";
        public string? ButtonTextColor { get; set; } = "#FFFFFF";
        public int ImageZoom { get; set; } = 100;
        public double ImageOffsetX { get; set; } = 0;
        public double ImageOffsetY { get; set; } = 0;
        public bool RemoveImage { get; set; }
    }
}

