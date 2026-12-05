namespace Shared.Options
{
    public class RateLimitingOptions
    {
        /// <summary>Tüm instance'lar genelinde aynı anda işlenebilecek istek sayısı.</summary>
        public int GlobalConcurrencyLimit { get; set; } = 1000;

        /// <summary>Kullanıcı (yoksa IP) başına pencere içindeki istek sayısı.</summary>
        public int UserPermitLimit { get; set; } = 50;
        public int UserWindowSeconds { get; set; } = 60;

        /// <summary>IP başına login deneme sınırı.</summary>
        public int LoginPermitLimit { get; set; } = 5;
        public int LoginWindowSeconds { get; set; } = 60;
    }
}
