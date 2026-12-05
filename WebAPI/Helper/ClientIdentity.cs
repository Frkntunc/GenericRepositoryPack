using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;

namespace WebAPI.Helper
{
    /// <summary>
    /// Rate limit ve idempotency gibi istemciye göre ayrışması gereken mekanizmalar için istemci anahtarı üretir.
    /// </summary>
    public static class ClientIdentity
    {
        /// <summary>Kimliği doğrulanmış kullanıcı id'si (sub), yoksa null.</summary>
        public static string? GetUserId(HttpContext context)
        {
            if (context.User?.Identity?.IsAuthenticated != true)
                return null;

            // JwtSecurityTokenHandler varsayılan olarak "sub" claim'ini NameIdentifier'a eşler.
            return context.User.FindFirstValue(ClaimTypes.NameIdentifier)
                ?? context.User.FindFirstValue(JwtRegisteredClaimNames.Sub);
        }

        /// <summary>
        /// "user:{id}" veya "ip:{adres}". IP, ForwardedHeaders middleware'i sayesinde güvenilen proxy
        /// arkasında gerçek istemci IP'sidir.
        /// </summary>
        public static string GetClientKey(HttpContext context)
        {
            var userId = GetUserId(context);
            if (!string.IsNullOrEmpty(userId))
                return $"user:{userId}";

            return $"ip:{GetIp(context)}";
        }

        public static string GetIp(HttpContext context) =>
            context.Connection.RemoteIpAddress?.ToString() ?? "unknown";
    }
}
