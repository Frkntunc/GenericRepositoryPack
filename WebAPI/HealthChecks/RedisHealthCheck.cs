using Microsoft.Extensions.Diagnostics.HealthChecks;
using StackExchange.Redis;

namespace WebAPI.HealthChecks
{
    /// <summary>Redis bağlantısını PING ile doğrular (cache, rate limiting, idempotency Redis'e bağlıdır).</summary>
    public sealed class RedisHealthCheck : IHealthCheck
    {
        private readonly IConnectionMultiplexer _redis;

        public RedisHealthCheck(IConnectionMultiplexer redis)
        {
            _redis = redis;
        }

        public async Task<HealthCheckResult> CheckHealthAsync(HealthCheckContext context, CancellationToken cancellationToken = default)
        {
            if (!_redis.IsConnected)
            {
                return new HealthCheckResult(context.Registration.FailureStatus, "Redis bağlantısı yok.");
            }

            try
            {
                var latency = await _redis.GetDatabase().PingAsync().WaitAsync(cancellationToken);
                return HealthCheckResult.Healthy($"PING {latency.TotalMilliseconds:F0} ms");
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                return new HealthCheckResult(context.Registration.FailureStatus, "Redis PING başarısız.", ex);
            }
        }
    }
}
