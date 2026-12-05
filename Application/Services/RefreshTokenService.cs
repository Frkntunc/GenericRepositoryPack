using ApplicationService.Repositories;
using ApplicationService.Services.Common;
using Domain.Entities;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Shared.Options;
using System.Buffers.Text;
using System.Security.Cryptography;
using System.Text;

namespace ApplicationService.Services
{
    public sealed record IssuedRefreshToken(string Token, DateTime ExpiresAt);

    public enum RefreshTokenLookupStatus
    {
        Valid,
        Invalid,
        ReuseDetected
    }

    public sealed record RefreshTokenLookupResult(RefreshTokenLookupStatus Status, string? UserId = null);

    public class RefreshTokenService : IScopedService
    {
        private const int TokenSizeInBytes = 32;

        private readonly IRefreshTokenRepository _refreshTokenRepository;
        private readonly ILogger<RefreshTokenService> _logger;
        private readonly TimeSpan _lifetime;

        public RefreshTokenService(
            IRefreshTokenRepository refreshTokenRepository,
            IOptions<CookieTokenOptions> cookieTokenOptions,
            ILogger<RefreshTokenService> logger)
        {
            _refreshTokenRepository = refreshTokenRepository;
            _logger = logger;

            var days = cookieTokenOptions.Value.RefreshTokenExpirationDays;
            _lifetime = TimeSpan.FromDays(days > 0 ? days : 7);
        }

        /// <summary>
        /// Yeni bir refresh token üretir. Veritabanına sadece hash'i eklenir (kayıt UoW ile yapılır);
        /// ham token sadece çağırana döner.
        /// </summary>
        public async Task<IssuedRefreshToken> CreateRefreshTokenAsync(string userId, CancellationToken cancellationToken = default)
        {
            var rawToken = Base64Url.EncodeToString(RandomNumberGenerator.GetBytes(TokenSizeInBytes));
            var expiresAt = DateTime.UtcNow.Add(_lifetime);

            await _refreshTokenRepository.Add(RefreshToken.Create(userId, ComputeHash(rawToken), expiresAt), cancellationToken);

            return new IssuedRefreshToken(rawToken, expiresAt);
        }

        /// <summary>
        /// Token'ı doğrular. Daha önce kullanılmış (iptal edilmiş) bir token tekrar gelirse token çalınmış
        /// olabilir: kullanıcının tüm oturumları iptal edilir ve ReuseDetected döner.
        /// </summary>
        public async Task<RefreshTokenLookupResult> ValidateAsync(string rawToken, CancellationToken cancellationToken = default)
        {
            if (string.IsNullOrWhiteSpace(rawToken))
                return new RefreshTokenLookupResult(RefreshTokenLookupStatus.Invalid);

            var token = await _refreshTokenRepository.GetByTokenHashAsync(ComputeHash(rawToken), cancellationToken);

            if (token is null)
                return new RefreshTokenLookupResult(RefreshTokenLookupStatus.Invalid);

            if (token.IsRevoked)
            {
                var revoked = await _refreshTokenRepository.RevokeAllActiveAsync(token.UserId, cancellationToken);
                _logger.LogWarning(
                    "Revoked refresh token reuse detected. All sessions revoked. UserId: {UserId}, RevokedCount: {Count}",
                    token.UserId, revoked);
                return new RefreshTokenLookupResult(RefreshTokenLookupStatus.ReuseDetected, token.UserId);
            }

            if (token.IsExpired)
                return new RefreshTokenLookupResult(RefreshTokenLookupStatus.Invalid);

            return new RefreshTokenLookupResult(RefreshTokenLookupStatus.Valid, token.UserId);
        }

        /// <summary>
        /// Eski token'ı atomik olarak iptal eder ve yenisini üretir. Token bu arada başka bir istekle
        /// kullanıldıysa null döner.
        /// </summary>
        public async Task<IssuedRefreshToken?> RotateRefreshTokenAsync(string rawToken, string userId, CancellationToken cancellationToken = default)
        {
            var consumed = await _refreshTokenRepository.TryRevokeActiveAsync(ComputeHash(rawToken), userId, cancellationToken);

            if (!consumed)
                return null;

            return await CreateRefreshTokenAsync(userId, cancellationToken);
        }

        public Task RevokeAllTokensByUserId(string userId, CancellationToken cancellationToken = default)
        {
            return _refreshTokenRepository.RevokeAllActiveAsync(userId, cancellationToken);
        }

        /// <summary>
        /// SHA-256 (büyük harf hex). Token yüksek entropili rastgele bir değer olduğu için yavaş hash gerekmez.
        /// </summary>
        public static string ComputeHash(string rawToken) =>
            Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(rawToken)));
    }
}
