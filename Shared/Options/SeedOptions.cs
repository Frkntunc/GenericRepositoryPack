namespace Shared.Options
{
    /// <summary>
    /// Başlangıçta oluşturulacak yönetici hesabı. Değerler appsettings'e YAZILMAMALI;
    /// user-secrets veya ortam değişkeni (Seed__AdminEmail, Seed__AdminPassword) ile verilmelidir.
    /// İkisi de boşsa yönetici hesabı oluşturulmaz (izinler ve Admin rolü yine de oluşturulur).
    /// </summary>
    public class SeedOptions
    {
        public string? AdminEmail { get; set; }
        public string? AdminPassword { get; set; }
        public string AdminFirstName { get; set; } = "System";
        public string AdminLastName { get; set; } = "Administrator";
    }
}
