namespace ApplicationService.SharedKernel.Auth.Common
{
    public enum PasswordVerification
    {
        Failed = 0,
        Success = 1,

        /// <summary>
        /// Şifre doğru ancak hash eski bir formatta/daha düşük maliyetle üretilmiş; yeniden hash'lenmeli.
        /// </summary>
        SuccessRehashNeeded = 2
    }

    public interface IPasswordHasher
    {
        string HashPassword(string password);

        PasswordVerification VerifyPassword(string hashedPassword, string providedPassword);
    }
}
