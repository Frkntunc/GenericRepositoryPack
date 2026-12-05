using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Authorization.Policy;
using Shared.Constants;
using Shared.Contracts;
using Shared.Helpers;

namespace WebAPI.Auth
{
    /// <summary>
    /// Yetkilendirme başarısız olduğunda ChallengeAsync/ForbidAsync yerine (uygulamada bir authentication
    /// scheme kayıtlı değil; kimlik doğrulama AuthMiddleware ile yapılıyor) standart ApiResponse formatında
    /// 401 veya 403 döner.
    /// </summary>
    public class ApiAuthorizationResultHandler : IAuthorizationMiddlewareResultHandler
    {
        public async Task HandleAsync(
            RequestDelegate next,
            HttpContext context,
            AuthorizationPolicy policy,
            PolicyAuthorizationResult authorizeResult)
        {
            if (authorizeResult.Succeeded)
            {
                await next(context);
                return;
            }

            // Kimliği doğrulanmamış kullanıcı -> 401, doğrulanmış ama izni yok -> 403
            var isAuthenticated = context.User?.Identity?.IsAuthenticated == true;
            var (status, code) = authorizeResult.Forbidden && isAuthenticated
                ? (StatusCodes.Status403Forbidden, ResponseCodes.Forbidden)
                : (StatusCodes.Status401Unauthorized, ResponseCodes.UnauthorizedError);

            context.Response.StatusCode = status;
            await context.Response.WriteAsJsonAsync(new ApiResponse
            {
                Success = false,
                Status = status,
                ResponseCode = code,
                Message = MessageResolver.GetResponseMessage(code)
            });
        }
    }
}
