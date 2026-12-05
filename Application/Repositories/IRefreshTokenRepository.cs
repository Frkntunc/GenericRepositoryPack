using ApplicationService.Repositories.Common;
using Domain.Entities;

namespace ApplicationService.Repositories
{
    public interface IRefreshTokenRepository : IRepositoryBase<RefreshToken>
    {
        Task Add(RefreshToken refreshToken, CancellationToken cancellationToken = default);

        /// <summary>Hash'e göre token'ı (durumundan bağımsız) okur; takip edilmez.</summary>
        Task<RefreshToken?> GetByTokenHashAsync(string tokenHash, CancellationToken cancellationToken = default);

        /// <summary>
        /// Token aktifse (iptal edilmemiş ve süresi dolmamış) atomik olarak iptal eder.
        /// Aynı token ile eşzamanlı iki istekte sadece biri true alır. Değişiklik hemen veritabanına yazılır.
        /// </summary>
        Task<bool> TryRevokeActiveAsync(string tokenHash, string userId, CancellationToken cancellationToken = default);

        /// <summary>Kullanıcının tüm aktif token'larını iptal eder; değişiklik hemen veritabanına yazılır.</summary>
        Task<int> RevokeAllActiveAsync(string userId, CancellationToken cancellationToken = default);

        /// <summary>Kullanıcının aktif token'larını döner.</summary>
        Task<List<RefreshToken>> GetRefreshTokensByUserIdAsync(string userId, CancellationToken cancellationToken = default);
    }
}
