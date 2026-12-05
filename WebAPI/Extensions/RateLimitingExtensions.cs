using Microsoft.AspNetCore.RateLimiting;
using RedisRateLimiting;
using Shared.Options;
using StackExchange.Redis;
using System.Threading.RateLimiting;
using WebAPI.Helper;

namespace WebAPI.Extensions
{
    public static class RateLimitingExtensions
    {
        public const string UserPolicy = "UserPolicy";
        public const string StrictLoginPolicy = "StrictLoginPolicy";

        /// <summary>
        /// Redis tabanlı (instance'lar arası ortak) rate limit. Redis erişilemezse limit kaldırılmaz;
        /// aynı limitlerle instance başına bellek içi limiter'a düşülür.
        /// </summary>
        public static IServiceCollection AddAppRateLimiting(
            this IServiceCollection services,
            IConnectionMultiplexer redis,
            RateLimitingOptions limits)
        {
            services.AddRateLimiter(options =>
            {
                options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
                options.OnRejected = async (context, token) =>
                {
                    if (context.Lease.TryGetMetadata(MetadataName.RetryAfter, out var retryAfter))
                    {
                        context.HttpContext.Response.Headers.RetryAfter = ((int)retryAfter.TotalSeconds).ToString();
                    }

                    context.HttpContext.Response.StatusCode = StatusCodes.Status429TooManyRequests;
                    await context.HttpContext.Response.WriteAsJsonAsync(
                        new { error = "Too many requests. Try again later." }, cancellationToken: token);
                };

                // GLOBAL LIMIT
                options.GlobalLimiter = PartitionedRateLimiter.Create<HttpContext, string>(_ =>
                {
                    if (redis.IsConnected)
                    {
                        return RedisRateLimitPartition.GetConcurrencyRateLimiter("redis:global", _ => new RedisConcurrencyRateLimiterOptions
                        {
                            ConnectionMultiplexerFactory = () => redis,
                            PermitLimit = limits.GlobalConcurrencyLimit
                        });
                    }

                    return RateLimitPartition.GetConcurrencyLimiter("local:global", _ => new ConcurrencyLimiterOptions
                    {
                        PermitLimit = limits.GlobalConcurrencyLimit,
                        QueueLimit = 0
                    });
                });

                // USER POLICY: kimliği doğrulanmış kullanıcı id'si, yoksa IP başına.
                options.AddPolicy(UserPolicy, context =>
                {
                    var clientKey = ClientIdentity.GetClientKey(context);
                    var window = TimeSpan.FromSeconds(limits.UserWindowSeconds);

                    if (redis.IsConnected)
                    {
                        return RedisRateLimitPartition.GetSlidingWindowRateLimiter($"redis:{clientKey}", _ => new RedisSlidingWindowRateLimiterOptions
                        {
                            ConnectionMultiplexerFactory = () => redis,
                            PermitLimit = limits.UserPermitLimit,
                            Window = window
                        });
                    }

                    return RateLimitPartition.GetSlidingWindowLimiter($"local:{clientKey}", _ => new SlidingWindowRateLimiterOptions
                    {
                        PermitLimit = limits.UserPermitLimit,
                        Window = window,
                        SegmentsPerWindow = 6,
                        QueueLimit = 0
                    });
                });

                // STRICT LOGIN POLICY: IP başına.
                options.AddPolicy(StrictLoginPolicy, context =>
                {
                    var key = $"login:{ClientIdentity.GetIp(context)}";
                    var window = TimeSpan.FromSeconds(limits.LoginWindowSeconds);

                    if (redis.IsConnected)
                    {
                        return RedisRateLimitPartition.GetFixedWindowRateLimiter($"redis:{key}", _ => new RedisFixedWindowRateLimiterOptions
                        {
                            ConnectionMultiplexerFactory = () => redis,
                            PermitLimit = limits.LoginPermitLimit,
                            Window = window
                        });
                    }

                    return RateLimitPartition.GetFixedWindowLimiter($"local:{key}", _ => new FixedWindowRateLimiterOptions
                    {
                        PermitLimit = limits.LoginPermitLimit,
                        Window = window,
                        QueueLimit = 0
                    });
                });
            });

            return services;
        }
    }
}
