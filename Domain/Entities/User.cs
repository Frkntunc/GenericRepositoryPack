using Domain.Entities;
using Domain.Entities.Common;
using Shared.Enums;

namespace Domain.Entities;

public class User : Entity<User, long>, IAuditableEntity
{
    private User(string email, string firstName, string lastName, string passwordHash)
    {
        Email = email;
        FirstName = firstName;
        LastName = lastName;
        PasswordHash = passwordHash;
        Status = StatusType.Available;
        LoginTryCount = 0;
        IsBlocked = false;
        LastPasswordChangeDate = null;
    }

    public string Email { get; private set; }
    public string FirstName { get; private set; }
    public string LastName { get; private set; }
    public StatusType Status { get; private set; }
    [SensitiveData]
    public string PasswordHash { get; private set; } = null!;
    public DateTime? LastPasswordChangeDate { get; private set; }
    public int LoginTryCount { get; private set; }
    public bool IsBlocked { get; private set; }
    public DateTime? LockoutEndDate { get; private set; } // Geçici kilit bitiş zamanı (UTC)
    public string? LastLoginIp { get; private set; } // Son giri� IP'si
    public DateTime? LastLoginDate { get; private set; } // Son giri� tarihi

    public ICollection<UserRole> UserRoles { get; set; } = new List<UserRole>();

    public static User Create(string email, string firstName, string lastName, string passwordHash)
    {
        return new User(email, firstName, lastName, passwordHash);
    }

    public void AssignRole(Role role)
    {
        if (UserRoles.Any(ur => ur.Role == role || (role.Id != 0 && ur.RoleId == role.Id)))
            return;

        UserRoles.Add(UserRole.Create(this, role));
    }

    public void ChangeStatus(StatusType newStatus)
    {
        Status = newStatus;
    }

    public void BlockUser()
    {
        IsBlocked = true;
    }

    public void SetEmail(string email)
    {
        Email = email;
    }

    public void SetFirstName(string firstName)
    {
        FirstName = firstName;
    }

    public void SetLastName(string lastName)
    {
        LastName = lastName;
    }

    public void SetPasswordHash(string passwordHash)
    {
        PasswordHash = passwordHash;
        LastPasswordChangeDate = DateTime.UtcNow;
    }

    /// <summary>
    /// Aynı şifrenin daha güçlü bir algoritmayla yeniden hash'lenmesi; şifre değişikliği sayılmaz.
    /// </summary>
    public void UpgradePasswordHash(string passwordHash)
    {
        PasswordHash = passwordHash;
    }

    public void RecordLogin(string ipAddress)
    {
        LastLoginIp = ipAddress;
        LastLoginDate = DateTime.UtcNow;
        LoginTryCount = 0;
        LockoutEndDate = null;
    }

    /// <summary>
    /// Kullanıcı giriş yapabilir durumda mı (aktif ve kalıcı olarak engellenmemiş)?
    /// </summary>
    public bool CanSignIn => Status == StatusType.Available && !IsBlocked;

    public bool IsLockedOut(DateTime utcNow) => LockoutEndDate.HasValue && LockoutEndDate.Value > utcNow;

    /// <summary>
    /// Başarısız girişi kaydeder; deneme sayısı sınıra ulaşınca hesabı belirtilen süre kilitler.
    /// </summary>
    /// <returns>Bu deneme sonucunda hesap kilitlendiyse true.</returns>
    public bool RegisterFailedLogin(int maxFailedAttempts, TimeSpan lockoutDuration, DateTime utcNow)
    {
        LoginTryCount++;

        if (LoginTryCount < maxFailedAttempts)
            return false;

        LockoutEndDate = utcNow.Add(lockoutDuration);
        LoginTryCount = 0;
        return true;
    }
}
