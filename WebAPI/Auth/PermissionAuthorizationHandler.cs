using ApplicationService.Services.Common;
using Microsoft.AspNetCore.Authorization;
using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;

namespace WebAPI.Auth
{
    /// <summary>
    /// Kullanıcının izinlerini cache'ten (yoksa veritabanından) okuyarak PermissionRequirement'ı değerlendirir.
    /// Gereksinim karşılanmazsa context başarısız kalır; 401/403 yanıtını ApiAuthorizationResultHandler üretir.
    /// </summary>
    public class PermissionAuthorizationHandler : AuthorizationHandler<PermissionRequirement>
    {
        private readonly IUserPermissionService _permissionService;

        public PermissionAuthorizationHandler(IUserPermissionService permissionService)
        {
            _permissionService = permissionService;
        }

        protected override async Task HandleRequirementAsync(
            AuthorizationHandlerContext context,
            PermissionRequirement requirement)
        {
            if (context.User?.Identity?.IsAuthenticated != true)
                return;

            var userIdValue = context.User.FindFirstValue(ClaimTypes.NameIdentifier)
                           ?? context.User.FindFirstValue(JwtRegisteredClaimNames.Sub);

            if (!long.TryParse(userIdValue, out var userId))
                return;

            var permissions = await _permissionService.GetPermissionsAsync(userId);

            if (permissions.Contains(requirement.Permission, StringComparer.OrdinalIgnoreCase))
            {
                context.Succeed(requirement);
            }
        }
    }
}
