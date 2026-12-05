using ApplicationService.Services.Common;
using ApplicationService.SharedKernel.Auth.Common;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;

namespace ApplicationService.SharedKernel.Auth
{
    /// <summary>
    /// PBKDF2-HMAC-SHA512 ile kullanıcıya özel rastgele salt kullanarak şifre hash'ler.
    /// Format: PBKDF2$SHA512${iterasyon}${salt(base64)}${hash(base64)}
    /// İterasyon sayısı hash içinde saklandığı için ileride artırılabilir; düşük kalan hash'ler
    /// doğrulamada SuccessRehashNeeded döner.
    /// </summary>
    public class PasswordHasher : IPasswordHasher, ISingletonService
    {
        private const string Prefix = "PBKDF2";
        private const string Algorithm = "SHA512";
        private const int SaltSize = 16;
        private const int HashSize = 32;

        // OWASP Password Storage Cheat Sheet önerisi (PBKDF2-HMAC-SHA512).
        public const int Iterations = 210_000;

        // Eski (SHA256 + sabit salt) hash'leri doğrulayabilmek için. Yeni hash üretiminde KULLANILMAZ.
        private const string LegacyPasswordSalt = "PasswordSaltSecretKey";

        public string HashPassword(string password)
        {
            ArgumentNullException.ThrowIfNull(password);

            var salt = RandomNumberGenerator.GetBytes(SaltSize);
            var hash = Rfc2898DeriveBytes.Pbkdf2(password, salt, Iterations, HashAlgorithmName.SHA512, HashSize);

            return string.Join('$',
                Prefix,
                Algorithm,
                Iterations.ToString(CultureInfo.InvariantCulture),
                Convert.ToBase64String(salt),
                Convert.ToBase64String(hash));
        }

        public PasswordVerification VerifyPassword(string hashedPassword, string providedPassword)
        {
            if (string.IsNullOrEmpty(hashedPassword) || providedPassword is null)
                return PasswordVerification.Failed;

            if (!hashedPassword.StartsWith(Prefix + "$", StringComparison.Ordinal))
            {
                return VerifyLegacy(hashedPassword, providedPassword)
                    ? PasswordVerification.SuccessRehashNeeded
                    : PasswordVerification.Failed;
            }

            var parts = hashedPassword.Split('$');
            if (parts.Length != 5 || parts[1] != Algorithm ||
                !int.TryParse(parts[2], NumberStyles.None, CultureInfo.InvariantCulture, out var iterations) ||
                iterations <= 0)
            {
                return PasswordVerification.Failed;
            }

            byte[] salt, expected;
            try
            {
                salt = Convert.FromBase64String(parts[3]);
                expected = Convert.FromBase64String(parts[4]);
            }
            catch (FormatException)
            {
                return PasswordVerification.Failed;
            }

            var actual = Rfc2898DeriveBytes.Pbkdf2(providedPassword, salt, iterations, HashAlgorithmName.SHA512, expected.Length);

            if (!CryptographicOperations.FixedTimeEquals(actual, expected))
                return PasswordVerification.Failed;

            return iterations < Iterations
                ? PasswordVerification.SuccessRehashNeeded
                : PasswordVerification.Success;
        }

        private static bool VerifyLegacy(string hashedPassword, string providedPassword)
        {
            var input = Encoding.UTF8.GetBytes(providedPassword + LegacyPasswordSalt);
            var legacyHash = Convert.ToBase64String(SHA256.HashData(input));

            return CryptographicOperations.FixedTimeEquals(
                Encoding.UTF8.GetBytes(legacyHash),
                Encoding.UTF8.GetBytes(hashedPassword));
        }
    }
}
