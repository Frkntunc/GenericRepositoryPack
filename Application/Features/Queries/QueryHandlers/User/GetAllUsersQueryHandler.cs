using ApplicationService.Features.Queries.QueryRequests.User;
using ApplicationService.Repositories;
using ApplicationService.Services.Common;
using MediatR;
using Shared.Constants;
using Shared.DTOs.Common;
using Shared.DTOs.User;
using Shared.Static;

namespace ApplicationService.Features.Queries.QueryHandlers.User
{
    public class GetAllUsersQueryHandler : IRequestHandler<GetAllUsersQuery, ServiceResponse<PagedResult<UserDto>>>
    {
        private static readonly TimeSpan CacheDuration = TimeSpan.FromMinutes(30);

        private readonly IUserRepository _userRepository;
        private readonly ICacheService _cache;

        public GetAllUsersQueryHandler(IUserRepository userRepository, ICacheService cache)
        {
            _userRepository = userRepository;
            _cache = cache;
        }

        public async Task<ServiceResponse<PagedResult<UserDto>>> Handle(GetAllUsersQuery request, CancellationToken cancellationToken)
        {
            var cacheKey = await GetPageCacheKeyAsync(request, cancellationToken);

            var cached = await _cache.GetAsync<PagedResult<UserDto>>(cacheKey, cancellationToken);
            if (cached != null)
            {
                return ServiceResponse<PagedResult<UserDto>>.Success(cached, ResponseCodes.Success);
            }

            var (users, totalCount) = await _userRepository.GetPagedAsync(request.Page, request.PageSize, cancellationToken);

            var result = new PagedResult<UserDto>
            {
                Items = users.Select(u => new UserDto
                {
                    Id = u.Id,
                    Email = u.Email,
                    Name = u.FirstName + " " + u.LastName
                }).ToList(),
                Page = request.Page,
                PageSize = request.PageSize,
                TotalCount = totalCount
            };

            await _cache.SetAsync(cacheKey, result, CacheDuration, cancellationToken: cancellationToken);

            return ServiceResponse<PagedResult<UserDto>>.Success(result, ResponseCodes.Success);
        }

        /// <summary>
        /// Sayfa cache'leri bir "nesil" anahtarına bağlıdır: <see cref="CacheKeys.GetAllUsers"/> altında tutulan değer
        /// silindiğinde (CacheInvalidatedEvent) yeni nesil oluşur ve eski sayfalar artık okunmaz, TTL ile düşer.
        /// IDistributedCache prefix ile silmeyi desteklemediği için tüm sayfaları tek mesajla geçersiz kılmanın yolu budur.
        /// </summary>
        public static string PageCacheKey(string generation, int page, int pageSize)
            => $"{CacheKeys.GetAllUsers}:{generation}:p{page}:s{pageSize}";

        private async Task<string> GetPageCacheKeyAsync(GetAllUsersQuery request, CancellationToken cancellationToken)
        {
            var generation = await _cache.GetAsync<string>(CacheKeys.GetAllUsers, cancellationToken);
            if (string.IsNullOrEmpty(generation))
            {
                generation = Guid.NewGuid().ToString("N");
                await _cache.SetAsync(CacheKeys.GetAllUsers, generation, CacheDuration, cancellationToken: cancellationToken);
            }

            return PageCacheKey(generation, request.Page, request.PageSize);
        }
    }
}
