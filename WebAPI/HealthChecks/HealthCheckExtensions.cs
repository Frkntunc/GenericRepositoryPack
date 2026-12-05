using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Persistence.Contracts;
using System.Text.Json;

namespace WebAPI.HealthChecks
{
    public static class HealthCheckExtensions
    {
        public const string ReadyTag = "ready";
        public const string LivePath = "/health/live";
        public const string ReadyPath = "/health/ready";

        /// <summary>
        /// Readiness kontrolleri: SQL Server, Redis ve MassTransit bus (MassTransit kendi kontrolünü "ready" tag'iyle ekler).
        /// </summary>
        public static IServiceCollection AddAppHealthChecks(this IServiceCollection services)
        {
            services.AddHealthChecks()
                .AddDbContextCheck<AppDbContext>("sqlserver", HealthStatus.Unhealthy, new[] { ReadyTag })
                .AddCheck<RedisHealthCheck>("redis", HealthStatus.Unhealthy, new[] { ReadyTag }, TimeSpan.FromSeconds(3));

            return services;
        }

        /// <summary>
        /// /health/live: süreç ayakta mı (bağımlılık kontrolü yok; orchestrator restart kararı için).
        /// /health/ready: trafik alabilir mi (bağımlılıklar; load balancer / readiness probe için).
        /// Anonimdir ve rate limit'e tabi değildir; yanıt hata detayı (exception mesajı) içermez.
        /// </summary>
        public static IEndpointRouteBuilder MapAppHealthChecks(this IEndpointRouteBuilder endpoints)
        {
            endpoints.MapHealthChecks(LivePath, new HealthCheckOptions
            {
                Predicate = _ => false,
                ResponseWriter = WriteResponseAsync
            }).DisableRateLimiting();

            endpoints.MapHealthChecks(ReadyPath, new HealthCheckOptions
            {
                Predicate = check => check.Tags.Contains(ReadyTag),
                ResponseWriter = WriteResponseAsync
            }).DisableRateLimiting();

            return endpoints;
        }

        private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

        public static Task WriteResponseAsync(HttpContext context, HealthReport report)
        {
            context.Response.ContentType = "application/json; charset=utf-8";
            context.Response.Headers.CacheControl = "no-store";

            var payload = new
            {
                status = report.Status.ToString(),
                totalDurationMs = Math.Round(report.TotalDuration.TotalMilliseconds, 1),
                checks = report.Entries.Select(e => new
                {
                    name = e.Key,
                    status = e.Value.Status.ToString(),
                    durationMs = Math.Round(e.Value.Duration.TotalMilliseconds, 1),
                    description = e.Value.Description
                })
            };

            return context.Response.WriteAsync(JsonSerializer.Serialize(payload, JsonOptions));
        }
    }
}
