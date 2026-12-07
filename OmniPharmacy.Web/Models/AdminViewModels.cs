using System;
using System.Collections.Generic;
using OmniPharmacy.Application.DTOs;

namespace OmniPharmacy.Web.Models
{
    public class UserAdminIndexViewModel
    {
        public PagedResult<UserListItemDto> Users { get; set; } = new();
        public List<RoleOptionDto> Roles { get; set; } = new();
        public string? Query { get; set; }
        public string? Role { get; set; }
        public string? Status { get; set; }
        public Guid CurrentUserId { get; set; }
        public bool CanCreate { get; set; }
        public bool CanEdit { get; set; }
        public bool CanDelete { get; set; }
        public string AccountGroup { get; set; } = "ADMIN"; // "ADMIN" hoặc "CUSTOMER"
        public int TotalAdminsCount { get; set; }
        public int TotalCustomersCount { get; set; }
        public List<MenuItemDto> AdminMenuTree { get; set; } = new();
    }

    public class MenuAdminIndexViewModel
    {
        public List<MenuSummaryDto> Menus { get; set; } = new();
        public MenuSummaryDto? SelectedMenu { get; set; }
        public List<MenuAdminItemDto> Items { get; set; } = new();
        public MenuTargetOptionsDto Options { get; set; } = new();
        public bool CanCreate { get; set; }
        public bool CanEdit { get; set; }
        public bool CanDelete { get; set; }
    }

    public class AdminSidebarViewModel
    {
        public List<MenuItemDto> Items { get; set; } = new();
        public Guid? ActiveItemId { get; set; }
        public bool CanManageMenu { get; set; }
        public bool IsSuperAdmin { get; set; }
        public Guid? SidebarMenuId { get; set; }
    }
}

