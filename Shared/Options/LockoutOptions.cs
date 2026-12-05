namespace Shared.Options
{
    public class LockoutOptions
    {
        /// <summary>Hesap kilitlenmeden önce izin verilen ardışık hatalı giriş sayısı.</summary>
        public int MaxFailedAccessAttempts { get; set; } = 5;

        /// <summary>Kilit süresi (dakika).</summary>
        public int LockoutMinutes { get; set; } = 15;
    }
}
