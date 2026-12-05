using ApplicationService.Repositories;
using ApplicationService.Services.Common;
using Domain.Entities;
using Microsoft.Extensions.Options;
using Shared.Enums;
using Shared.Options;
using Shared.Static;
using System.Globalization;

namespace ApplicationService.Services
{
    public class UserPermissionService : IUserPermissionService, IScopedService
    {
        private readonly ICacheService _cache;
        private readonly IUserRepository _userRepository;
        private readonly TimeSpan _cacheDuration;

        public UserPermissionService(ICacheService cache, IUserRepository userRepository, IOptions<JwtOptions> jwtOptions)
        {
            _cache = cache;
            _userRepository = userRepository;

            var minutes = double.TryParse(jwtOptions.Value.AccessTokenExpirationMinutes, NumberStyles.Number,
                CultureInfo.InvariantCulture, out var m) && m > 0 ? m : 30;
            _cacheDuration = TimeSpan.FromMinutes(minutes);
        }

        public static string CacheKey(long userId) => CacheKeys.Permission + userId.ToString(CultureInfo.InvariantCulture);

        public async Task<IReadOnlyList<string>> GetPermissionsAsync(long userId, CancellationToken cancellationToken = default)
        {
            var cached = await _cache.GetAsync<List<string>>(CacheKey(userId), cancellationToken);
            if (cached is not null)
                return cached;

            // Cache boşsa (süresi doldu, Redis yeniden başladı vb.) veritabanından yeniden yükle.
            var user = await _userRepository.GetByIdWithRolesAsync(userId, cancellationToken);
            if (user is null || !user.CanSignIn)
                return Array.Empty<string>();

            return await CachePermissionsAsync(user, cancellationToken);
        }

        public async Task<IReadOnlyList<string>> CachePermissionsAsync(User user, CancellationToken cancellationToken = default)
        {
            var permissions = ExtractPermissions(user);
            await _cache.SetAsync(CacheKey(user.Id), permissions, absoluteExpireTime: _cacheDuration, cancellationToken: cancellationToken);
            return permissions;
        }

        public Task InvalidateAsync(long userId, CancellationToken cancellationToken = default)
        {
            return _cache.RemoveAsync(CacheKey(userId), cancellationToken);
        }

        /// <summary>
        /// Kullanıcının aktif rollerindeki izin adlarını tekilleştirerek döner.
        /// </summary>
        public static List<string> ExtractPermissions(User user)
        {
            return user.UserRoles
                .Where(ur => ur.Role is not null && ur.Role.Status == StatusType.Available)
                .SelectMany(ur => ur.Role.RolePermissions)
                .Where(rp => rp.Permission is not null && !string.IsNullOrEmpty(rp.Permission.Name))
                .Select(rp => rp.Permission.Name)
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToList();
        }
    }
}
