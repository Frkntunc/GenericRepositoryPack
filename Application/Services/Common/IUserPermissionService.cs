using Domain.Entities;

namespace ApplicationService.Services.Common
{
    public interface IUserPermissionService
    {
        /// <summary>
        /// Kullanıcının izinlerini önce cache'ten, yoksa veritabanından okur ve cache'e yazar.
        /// Kullanıcı yoksa veya giriş yapamaz durumdaysa boş liste döner.
        /// </summary>
        Task<IReadOnlyList<string>> GetPermissionsAsync(long userId, CancellationToken cancellationToken = default);

        /// <summary>
        /// Rolleri/izinleri yüklenmiş kullanıcıdan izinleri çıkarır ve cache'e yazar.
        /// </summary>
        Task<IReadOnlyList<string>> CachePermissionsAsync(User user, CancellationToken cancellationToken = default);

        /// <summary>
        /// Kullanıcının izin cache'ini temizler (rol/izin değişikliği, logout vb.).
        /// </summary>
        Task InvalidateAsync(long userId, CancellationToken cancellationToken = default);
    }
}
