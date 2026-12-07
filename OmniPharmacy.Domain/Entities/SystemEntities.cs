using System;
using System.Collections.Generic;

namespace OmniPharmacy.Domain.Entities
{
    public class Banner : BaseEntity
    {
        public string Title { get; set; } = string.Empty;
        public string? Subtitle { get; set; }
        public string? Description { get; set; }
        public string? ButtonText { get; set; }
        public string? BadgeText { get; set; }
        public string ImageUrl { get; set; } = string.Empty;
        public string? TargetUrl { get; set; }
        public string Position { get; set; } = "HOME_HERO";
        public int DisplayOrder { get; set; }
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
    }

    public class Menu : BaseEntity
    {
        public string Code { get; set; } = string.Empty;
        public string Name { get; set; } = string.Empty;
        public bool IsActive { get; set; } = true;
        public virtual ICollection<MenuItem> Items { get; set; } = new List<MenuItem>();
    }

    public class MenuItem : BaseEntity
    {
        public Guid MenuId { get; set; }
        public Guid? ParentId { get; set; }
        public string Title { get; set; } = string.Empty;
        public string Url { get; set; } = string.Empty;
        public string? Icon { get; set; }
        public string? NodePath { get; set; }
        public int SortOrder { get; set; }
        public bool IsActive { get; set; } = true;

        public string? TargetType { get; set; }
        public Guid? TargetId { get; set; }
        public string? CustomUrl { get; set; }
        public string? BadgeText { get; set; }
        public int DepthLevel { get; set; } = 1;
        public bool IsTargetReachable { get; set; } = true;

        /// <summary>
        /// Mã quyền (vd: "MEDICINE:VIEW") bắt buộc để thấy mục menu này. Null = mọi người dùng đã đăng nhập đều thấy.
        /// </summary>
        public string? RequiredPermission { get; set; }

        public virtual Menu Menu { get; set; } = null!;
        public virtual MenuItem? Parent { get; set; }
        public virtual ICollection<MenuItem> Children { get; set; } = new List<MenuItem>();
        public virtual ICollection<UserMenuItem> UserMenuItems { get; set; } = new List<UserMenuItem>();
    }

    public class Page : BaseEntity
    {
        public string Title { get; set; } = string.Empty;
        public string Slug { get; set; } = string.Empty;
        public string Content { get; set; } = string.Empty;
        public bool IsPublished { get; set; } = true;
        public DateTimeOffset? PublishedAt { get; set; }
    }

    public class Article : BaseEntity
    {
        public string Title { get; set; } = string.Empty;
        public string Slug { get; set; } = string.Empty;
        public string? Summary { get; set; }
        public string Content { get; set; } = string.Empty;
        public string? ThumbnailUrl { get; set; }
        public string? AuthorName { get; set; }
        public bool IsPublished { get; set; } = true;
        public DateTimeOffset? PublishedAt { get; set; }
    }

    public class User : BaseEntity
    {
        public string Username { get; set; } = string.Empty;
        public string PasswordHash { get; set; } = string.Empty;
        public string? Email { get; set; }
        public string PhoneNumber { get; set; } = string.Empty;
        public string FullName { get; set; } = string.Empty;
        public string? PharmacistLicenseNo { get; set; }
        public DateTime? DateOfBirth { get; set; }
        public int? BirthdayRewardClaimedYear { get; set; }
        public DateTimeOffset? BirthdayRewardClaimedAt { get; set; }
        public string? LoyaltyTierOverride { get; set; }
        public bool IsActive { get; set; } = true;

        public virtual ICollection<UserRole> UserRoles { get; set; } = new List<UserRole>();
        public virtual ICollection<UserPermission> UserPermissions { get; set; } = new List<UserPermission>();
        public virtual ICollection<UserMenuItem> UserMenuItems { get; set; } = new List<UserMenuItem>();
        public virtual ICollection<Order> Orders { get; set; } = new List<Order>();
        public virtual ICollection<WarehouseReceipt> CreatedReceipts { get; set; } = new List<WarehouseReceipt>();
    }

    public class Role : BaseEntity
    {
        public string Code { get; set; } = string.Empty;
        public string Name { get; set; } = string.Empty;
        public string? Description { get; set; }
        public bool IsSystem { get; set; }

        public virtual ICollection<UserRole> UserRoles { get; set; } = new List<UserRole>();
        public virtual ICollection<RolePermission> RolePermissions { get; set; } = new List<RolePermission>();
    }

    public class Permission
    {
        public Guid Id { get; set; } = Guid.NewGuid();
        public string Code { get; set; } = string.Empty;
        public string ModuleGroup { get; set; } = string.Empty;
        public string Action { get; set; } = string.Empty;
        public string? Description { get; set; }
        public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;

        public virtual ICollection<RolePermission> RolePermissions { get; set; } = new List<RolePermission>();
        public virtual ICollection<UserPermission> UserPermissions { get; set; } = new List<UserPermission>();
    }

    public class RolePermission
    {
        public Guid RoleId { get; set; }
        public Guid PermissionId { get; set; }
        public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;

        public virtual Role Role { get; set; } = null!;
        public virtual Permission Permission { get; set; } = null!;
    }

    public class UserRole
    {
        public Guid UserId { get; set; }
        public Guid RoleId { get; set; }
        public DateTimeOffset AssignedAt { get; set; } = DateTimeOffset.UtcNow;

        public virtual User User { get; set; } = null!;
        public virtual Role Role { get; set; } = null!;
    }

    public class UserPermission
    {
        public Guid UserId { get; set; }
        public Guid PermissionId { get; set; }
        public bool IsGranted { get; set; }
        public DateTimeOffset AssignedAt { get; set; } = DateTimeOffset.UtcNow;

        public virtual User User { get; set; } = null!;
        public virtual Permission Permission { get; set; } = null!;
    }

    public class UserMenuItem
    {
        public Guid UserId { get; set; }
        public Guid MenuItemId { get; set; }
        public bool IsAllowed { get; set; }
        public DateTimeOffset AssignedAt { get; set; } = DateTimeOffset.UtcNow;

        public virtual User User { get; set; } = null!;
        public virtual MenuItem MenuItem { get; set; } = null!;
    }
}
