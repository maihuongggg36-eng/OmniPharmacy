
using System;
using System.Security.Claims;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Authorization;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using OmniPharmacy.Application.Interfaces;

namespace OmniPharmacy.Web.Authorization
{
    public class PermissionAuthorizationHandler : AuthorizationHandler<PermissionRequirement>
    {
        private readonly IServiceProvider _serviceProvider;
        private readonly ILogger<PermissionAuthorizationHandler> _logger;

        public PermissionAuthorizationHandler(
            IServiceProvider serviceProvider,
            ILogger<PermissionAuthorizationHandler> logger)
        {
            _serviceProvider = serviceProvider;
            _logger = logger;
        }

        protected override async Task HandleRequirementAsync(
            AuthorizationHandlerContext context,
            PermissionRequirement requirement)
        {
            if (context.User?.Identity?.IsAuthenticated != true)
            {
                return;
            }

            var userIdStr = context.User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
            if (!Guid.TryParse(userIdStr, out var userId))
            {
                _logger.LogWarning("Không thể lấy UserId từ ClaimsPrincipal trong Authorization Handler.");
                return;
            }

            // Dùng scope mới để phân giải IPermissionService (Scoped Service)
            using var scope = _serviceProvider.CreateScope();
            var permissionService = scope.ServiceProvider.GetRequiredService<IPermissionService>();

            var hasPermission = await permissionService.HasPermissionAsync(userId, requirement.PermissionCode);
            if (hasPermission)
            {
                context.Succeed(requirement);
            }
            else
            {
                _logger.LogWarning("User {UserId} bị từ chối truy cập quyền: {PermissionCode}", userId, requirement.PermissionCode);
                context.Fail();
            }
        }
    }
}
