using ApplicationService.Services.Common;
using Microsoft.Extensions.Caching.Distributed;
using Microsoft.Extensions.Logging;
using System.Text.Json;

namespace ApplicationService.Services
{
    /// <summary>
    /// Dağıtık cache erişimi. Cache bir hızlandırıcıdır, doğruluk kaynağı değildir: Redis erişilemezse okuma
    /// "cache miss", yazma no-op kabul edilir ve istek veritabanından cevaplanır (Redis kesintisi API'yi düşürmez).
    /// Silme ise hata fırlatmaya devam eder; yetki cache'i gibi güvenlik açısından önemli geçersiz kılmaların
    /// sessizce yutulmaması gerekir.
    /// </summary>
    public class CacheService : ICacheService, ITransientService
    {
        private readonly IDistributedCache _cache;
        private readonly ILogger<CacheService> _logger;

        public CacheService(IDistributedCache cache, ILogger<CacheService> logger)
        {
            _cache = cache;
            _logger = logger;
        }

        public async Task<T?> GetAsync<T>(string key, CancellationToken cancellationToken = default)
        {
            try
            {
                var cachedData = await _cache.GetStringAsync(key, cancellationToken);
                if (cachedData == null)
                    return default;

                return JsonSerializer.Deserialize<T>(cachedData);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                _logger.LogWarning(ex, "Cache okunamadı, cache miss olarak devam ediliyor. Key: {CacheKey}", key);
                return default;
            }
        }

        public async Task SetAsync<T>(string key, T value, TimeSpan? absoluteExpireTime = null, TimeSpan? slidingExpireTime = null, CancellationToken cancellationToken = default)
        {
            var options = new DistributedCacheEntryOptions();

            if (absoluteExpireTime.HasValue)
                options.AbsoluteExpirationRelativeToNow = absoluteExpireTime;

            if (slidingExpireTime.HasValue)
                options.SlidingExpiration = slidingExpireTime;

            try
            {
                var jsonData = JsonSerializer.Serialize(value);
                await _cache.SetStringAsync(key, jsonData, options, cancellationToken);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                _logger.LogWarning(ex, "Cache yazılamadı. Key: {CacheKey}", key);
            }
        }

        public async Task RemoveAsync(string key, CancellationToken cancellationToken = default)
        {
            await _cache.RemoveAsync(key, cancellationToken);
        }
    }
}
