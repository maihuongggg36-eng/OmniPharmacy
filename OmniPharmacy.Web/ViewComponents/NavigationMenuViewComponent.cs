using System;
using System.Security.Claims;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Mvc;
using OmniPharmacy.Application.Interfaces;

namespace OmniPharmacy.Web.ViewComponents
{
    public class NavigationMenuViewComponent : ViewComponent
    {
        private readonly IMenuService _menuService;

        public NavigationMenuViewComponent(IMenuService menuService)
        {
            _menuService = menuService;
        }

        public async Task<IViewComponentResult> InvokeAsync(string menuCode = "MAIN_NAV")
        {
            Guid? userId = null;
            if (HttpContext.User?.Identity?.IsAuthenticated == true &&
                Guid.TryParse(HttpContext.User.FindFirst(ClaimTypes.NameIdentifier)?.Value, out var parsed))
            {
                userId = parsed;
            }

            var menuTree = await _menuService.GetVisibleMenuTreeAsync(menuCode, userId);
            return View(menuTree);
        }
    }
}
