using ApplicationService.Repositories;
using Domain.Entities;
using Infrastructure.Repositories.Common;
using Microsoft.EntityFrameworkCore;
using Persistence.Contracts;

namespace Infrastructure.Repositories
{
    public class RefreshTokenRepository : RepositoryBase<RefreshToken>, IRefreshTokenRepository
    {
        private readonly AppDbContext _dbContext;
        public RefreshTokenRepository(AppDbContext dbContext) : base(dbContext)
        {
            _dbContext = dbContext;
        }

        public Task Add(RefreshToken refreshToken, CancellationToken cancellationToken = default)
        {
            _dbContext.RefreshToken.Add(refreshToken);
            return Task.CompletedTask;
        }

        public Task<RefreshToken?> GetByTokenHashAsync(string tokenHash, CancellationToken cancellationToken = default)
        {
            return _dbContext.RefreshToken
                .AsNoTracking()
                .FirstOrDefaultAsync(x => x.TokenHash == tokenHash, cancellationToken);
        }

        public async Task<bool> TryRevokeActiveAsync(string tokenHash, string userId, CancellationToken cancellationToken = default)
        {
            var now = DateTime.UtcNow;

            // Tek bir UPDATE ... WHERE ile yapılır; eşzamanlı rotate isteklerinde sadece biri satırı günceller.
            var affected = await _dbContext.RefreshToken
                .Where(x => x.TokenHash == tokenHash && x.UserId == userId && !x.IsRevoked && x.ExpiryDate > now)
                .ExecuteUpdateAsync(s => s.SetProperty(x => x.IsRevoked, true), cancellationToken);

            return affected == 1;
        }

        public Task<int> RevokeAllActiveAsync(string userId, CancellationToken cancellationToken = default)
        {
            return _dbContext.RefreshToken
                .Where(x => x.UserId == userId && !x.IsRevoked)
                .ExecuteUpdateAsync(s => s.SetProperty(x => x.IsRevoked, true), cancellationToken);
        }

        public async Task<List<RefreshToken>> GetRefreshTokensByUserIdAsync(string userId, CancellationToken cancellationToken = default)
        {
            var now = DateTime.UtcNow;

            return await _dbContext.RefreshToken
                // IsExpired hesaplanan (DB'ye eşlenmeyen) bir property olduğu için SQL'e çevrilemez;
                // bu yüzden doğrudan ExpiryDate kolonu üzerinden filtrelenir.
                .Where(rt => rt.UserId == userId && !rt.IsRevoked && rt.ExpiryDate > now)
                .ToListAsync(cancellationToken);
        }
    }
}
