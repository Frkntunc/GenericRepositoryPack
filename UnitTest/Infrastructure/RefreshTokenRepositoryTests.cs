using ApplicationService.Services;
using Domain.Entities;
using FluentAssertions;
using Infrastructure.Repositories;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Persistence.Contracts;
using Shared.Options;

namespace UnitTest.Infrastructure
{
    public sealed class RefreshTokenRepositoryTests : IDisposable
    {
        private readonly SqliteTestDatabase _database = new();
        private readonly AppDbContext _context;

        public RefreshTokenRepositoryTests()
        {
            _context = _database.CreateContext();
        }

        private RefreshTokenService CreateService() =>
            new(new RefreshTokenRepository(_context), Options.Create(new CookieTokenOptions()), NullLogger<RefreshTokenService>.Instance);

        private RefreshToken AddToken(string userId, bool revoked = false, bool expired = false, string? raw = null)
        {
            var expiry = expired ? DateTime.UtcNow.AddDays(-1) : DateTime.UtcNow.AddDays(7);
            var token = RefreshToken.Create(userId, RefreshTokenService.ComputeHash(raw ?? Guid.NewGuid().ToString()), expiry);
            if (revoked)
                token.ChangeRevokeStatus(true);

            _context.RefreshToken.Add(token);
            return token;
        }

        private async Task<List<RefreshToken>> ReloadTokensAsync()
        {
            _context.ChangeTracker.Clear();
            return await _context.RefreshToken.AsNoTracking().ToListAsync();
        }

        [Fact]
        public async Task GetRefreshTokensByUserIdAsync_ReturnsOnlyActiveTokensOfUser()
        {
            var active = AddToken("1");
            AddToken("1", revoked: true);
            AddToken("1", expired: true);
            AddToken("2");
            await _context.SaveChangesAsync();

            var tokens = await new RefreshTokenRepository(_context).GetRefreshTokensByUserIdAsync("1");

            tokens.Should().ContainSingle().Which.TokenHash.Should().Be(active.TokenHash);
        }

        [Fact]
        public async Task RevokeAllTokensByUserId_RevokesEveryActiveTokenOfUser()
        {
            AddToken("1");
            AddToken("1");
            var otherUser = AddToken("2");
            await _context.SaveChangesAsync();

            await CreateService().RevokeAllTokensByUserId("1");

            var tokens = await ReloadTokensAsync();
            tokens.Where(t => t.UserId == "1").Should().OnlyContain(t => t.IsRevoked);
            tokens.Single(t => t.TokenHash == otherUser.TokenHash).IsRevoked.Should().BeFalse();
        }

        [Fact]
        public async Task CreateRefreshToken_StoresOnlyHash_NotRawToken()
        {
            var issued = await CreateService().CreateRefreshTokenAsync("1");
            await _context.SaveChangesAsync();

            var stored = (await ReloadTokensAsync()).Single();
            stored.TokenHash.Should().NotBe(issued.Token);
            stored.TokenHash.Should().Be(RefreshTokenService.ComputeHash(issued.Token));
            stored.TokenHash.Should().HaveLength(64);
        }

        [Fact]
        public async Task Rotate_RevokesOldToken_AndIssuesNewOne()
        {
            var service = CreateService();
            var issued = await service.CreateRefreshTokenAsync("1");
            await _context.SaveChangesAsync();

            var lookup = await service.ValidateAsync(issued.Token);
            lookup.Status.Should().Be(RefreshTokenLookupStatus.Valid);
            lookup.UserId.Should().Be("1");

            var rotated = await service.RotateRefreshTokenAsync(issued.Token, "1");
            await _context.SaveChangesAsync();

            rotated.Should().NotBeNull();
            rotated!.Token.Should().NotBe(issued.Token);

            var tokens = await ReloadTokensAsync();
            tokens.Single(t => t.TokenHash == RefreshTokenService.ComputeHash(issued.Token)).IsRevoked.Should().BeTrue();
            tokens.Single(t => t.TokenHash == RefreshTokenService.ComputeHash(rotated.Token)).IsRevoked.Should().BeFalse();
        }

        [Fact]
        public async Task RotateTwice_WithSameToken_SecondAttemptFails()
        {
            var service = CreateService();
            var issued = await service.CreateRefreshTokenAsync("1");
            await _context.SaveChangesAsync();

            (await service.RotateRefreshTokenAsync(issued.Token, "1")).Should().NotBeNull();
            (await service.RotateRefreshTokenAsync(issued.Token, "1")).Should().BeNull();
        }

        [Fact]
        public async Task ReusingRevokedToken_IsDetected_AndRevokesAllSessions()
        {
            var service = CreateService();
            var stolen = await service.CreateRefreshTokenAsync("1");
            var otherSession = await service.CreateRefreshTokenAsync("1");
            await _context.SaveChangesAsync();

            var rotated = await service.RotateRefreshTokenAsync(stolen.Token, "1");
            await _context.SaveChangesAsync();

            // Daha önce kullanılmış token tekrar geliyor (ör. çalınmış kopya).
            var lookup = await service.ValidateAsync(stolen.Token);

            lookup.Status.Should().Be(RefreshTokenLookupStatus.ReuseDetected);
            var tokens = await ReloadTokensAsync();
            tokens.Should().OnlyContain(t => t.IsRevoked);
            (await service.ValidateAsync(rotated!.Token)).Status.Should().Be(RefreshTokenLookupStatus.ReuseDetected);
            (await service.ValidateAsync(otherSession.Token)).Status.Should().NotBe(RefreshTokenLookupStatus.Valid);
        }

        [Fact]
        public async Task ExpiredOrUnknownToken_IsInvalid()
        {
            AddToken("1", expired: true, raw: "expired-token");
            await _context.SaveChangesAsync();

            var service = CreateService();
            (await service.ValidateAsync("expired-token")).Status.Should().Be(RefreshTokenLookupStatus.Invalid);
            (await service.ValidateAsync("unknown-token")).Status.Should().Be(RefreshTokenLookupStatus.Invalid);
        }

        public void Dispose()
        {
            _context.Dispose();
            _database.Dispose();
        }
    }
}
