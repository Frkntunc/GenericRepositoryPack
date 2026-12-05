using ApplicationService.Features.Queries.QueryHandlers.User;
using ApplicationService.Features.Queries.QueryRequests.User;
using ApplicationService.Features.Queries.QueryValidators.User;
using ApplicationService.Repositories;
using ApplicationService.Services;
using FluentAssertions;
using Microsoft.Extensions.Caching.Distributed;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Moq;
using Shared.Constants;
using Shared.Static;
using UserEntity = Domain.Entities.User;

namespace UnitTest.Application.Users
{
    public class GetAllUsersQueryTests
    {
        private readonly Mock<IUserRepository> _repository = new();
        private readonly MemoryDistributedCache _distributedCache = new(Options.Create(new MemoryDistributedCacheOptions()));

        public GetAllUsersQueryTests()
        {
            _repository
                .Setup(r => r.GetPagedAsync(It.IsAny<int>(), It.IsAny<int>(), It.IsAny<CancellationToken>()))
                .ReturnsAsync((int page, int size, CancellationToken _) =>
                    ((IReadOnlyList<UserEntity>)new List<UserEntity> { UserEntity.Create($"u{page}@example.com", "Ada", "Lovelace", "hash") }, 45));
        }

        private GetAllUsersQueryHandler CreateHandler()
            => new(_repository.Object, new CacheService(_distributedCache, NullLogger<CacheService>.Instance));

        [Fact]
        public async Task ReturnsPageMetadata()
        {
            var result = await CreateHandler().Handle(new GetAllUsersQuery(2, 20), CancellationToken.None);

            result.IsSuccess.Should().BeTrue();
            result.Data!.Page.Should().Be(2);
            result.Data.PageSize.Should().Be(20);
            result.Data.TotalCount.Should().Be(45);
            result.Data.TotalPages.Should().Be(3);
            result.Data.Items.Should().ContainSingle().Which.Name.Should().Be("Ada Lovelace");
        }

        [Fact]
        public async Task CachesEachPage_AndInvalidatesAllPages_WhenGenerationKeyIsRemoved()
        {
            var handler = CreateHandler();

            await handler.Handle(new GetAllUsersQuery(1, 20), CancellationToken.None);
            await handler.Handle(new GetAllUsersQuery(1, 20), CancellationToken.None);
            await handler.Handle(new GetAllUsersQuery(2, 20), CancellationToken.None);
            _repository.Verify(r => r.GetPagedAsync(1, 20, It.IsAny<CancellationToken>()), Times.Once);
            _repository.Verify(r => r.GetPagedAsync(2, 20, It.IsAny<CancellationToken>()), Times.Once);

            // CacheInvalidatedConsumer'ın yaptığı: tek anahtar silinir, tüm sayfalar geçersizleşir.
            await _distributedCache.RemoveAsync(CacheKeys.GetAllUsers);

            await handler.Handle(new GetAllUsersQuery(1, 20), CancellationToken.None);
            await handler.Handle(new GetAllUsersQuery(2, 20), CancellationToken.None);
            _repository.Verify(r => r.GetPagedAsync(1, 20, It.IsAny<CancellationToken>()), Times.Exactly(2));
            _repository.Verify(r => r.GetPagedAsync(2, 20, It.IsAny<CancellationToken>()), Times.Exactly(2));
        }

        [Theory]
        [InlineData(0, 20, ResponseCodes.InvalidPageNumber)]
        [InlineData(1, 0, ResponseCodes.InvalidPageSize)]
        [InlineData(1, 101, ResponseCodes.InvalidPageSize)]
        public void Validator_RejectsInvalidPaging(int page, int pageSize, string expectedCode)
        {
            var result = new GetAllUsersQueryValidator().Validate(new GetAllUsersQuery(page, pageSize));

            result.IsValid.Should().BeFalse();
            result.Errors.Should().ContainSingle().Which.ErrorCode.Should().Be(expectedCode);
        }

        [Fact]
        public void Validator_AcceptsMaxPageSize()
        {
            new GetAllUsersQueryValidator().Validate(new GetAllUsersQuery(1, GetAllUsersQuery.MaxPageSize)).IsValid.Should().BeTrue();
        }

        [Fact]
        public async Task CacheService_DegradesGracefully_WhenRedisIsDown()
        {
            var broken = new Mock<IDistributedCache>();
            broken.Setup(c => c.GetAsync(It.IsAny<string>(), It.IsAny<CancellationToken>())).ThrowsAsync(new TimeoutException("redis down"));
            broken.Setup(c => c.SetAsync(It.IsAny<string>(), It.IsAny<byte[]>(), It.IsAny<DistributedCacheEntryOptions>(), It.IsAny<CancellationToken>()))
                .ThrowsAsync(new TimeoutException("redis down"));
            broken.Setup(c => c.RemoveAsync(It.IsAny<string>(), It.IsAny<CancellationToken>())).ThrowsAsync(new TimeoutException("redis down"));

            var cache = new CacheService(broken.Object, NullLogger<CacheService>.Instance);

            (await cache.GetAsync<string>("k")).Should().BeNull();
            await cache.Invoking(c => c.SetAsync("k", "v")).Should().NotThrowAsync();
            // Geçersiz kılma (ör. yetki cache'i) sessizce yutulmamalı.
            await cache.Invoking(c => c.RemoveAsync("k")).Should().ThrowAsync<TimeoutException>();

            // Redis yokken liste yine DB'den döner.
            var handler = new GetAllUsersQueryHandler(_repository.Object, cache);
            (await handler.Handle(new GetAllUsersQuery(), CancellationToken.None)).IsSuccess.Should().BeTrue();
        }
    }
}
