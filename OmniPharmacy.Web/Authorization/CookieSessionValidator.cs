using System;
using System.Linq;
using System.Security.Claims;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using OmniPharmacy.Infrastructure.Data;

namespace OmniPharmacy.Web.Authorization
{
    /// <summary>
    /// Kiểm tra phiên đăng nhập (cookie) ở mỗi request:
    /// - Tài khoản bị khóa / bị xóa bởi Quản trị viên sẽ bị đăng xuất ngay.
    /// - Vai trò thay đổi sẽ được làm mới vào phiên mà không cần đăng nhập lại.
    /// </summary>
    public static class CookieSessionValidator
    {
        public static async Task ValidateAsync(CookieValidatePrincipalContext context)
        {
            var principal = context.Principal;
            if (principal?.Identity is not ClaimsIdentity identity ||
                !Guid.TryParse(principal.FindFirst(ClaimTypes.NameIdentifier)?.Value, out var userId))
            {
                await RejectAsync(context);
                return;
            }

            var db = context.HttpContext.RequestServices.GetRequiredService<ApplicationDbContext>();
            var info = await db.Users
                .AsNoTracking()
                .Where(u => u.Id == userId)
                .Select(u => new { u.IsActive, u.FullName, Roles = u.UserRoles.Select(ur => ur.Role.Code).ToList() })
                .FirstOrDefaultAsync();

            if (info == null || !info.IsActive)
            {
                await RejectAsync(context);
                return;
            }

            var currentRoles = principal.FindAll(ClaimTypes.Role).Select(c => c.Value).OrderBy(r => r).ToList();
            var latestRoles = info.Roles.Distinct().OrderBy(r => r).ToList();
            var currentFullName = principal.FindFirst("FullName")?.Value ?? string.Empty;

            if (!currentRoles.SequenceEqual(latestRoles) || !string.Equals(currentFullName, info.FullName, StringComparison.Ordinal))
            {
                var refreshed = new ClaimsIdentity(
                    identity.Claims.Where(c => c.Type != ClaimTypes.Role && c.Type != "Permission" && c.Type != "FullName"),
                    identity.AuthenticationType,
                    identity.NameClaimType,
                    identity.RoleClaimType);

                refreshed.AddClaim(new Claim("FullName", info.FullName));
                foreach (var role in latestRoles)
                {
                    refreshed.AddClaim(new Claim(ClaimTypes.Role, role));
                }

                context.ReplacePrincipal(new ClaimsPrincipal(refreshed));
                context.ShouldRenew = true;
            }
        }

        private static async Task RejectAsync(CookieValidatePrincipalContext context)
        {
            context.RejectPrincipal();
            await context.HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
        }
    }
}

