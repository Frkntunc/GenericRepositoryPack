using ApplicationService.SharedKernel.Auth;
using ApplicationService.SharedKernel.Auth.Common;
using FluentAssertions;
using System.Security.Cryptography;
using System.Text;

namespace UnitTest.Application.Auth
{
    public class PasswordHasherTests
    {
        private readonly PasswordHasher _hasher = new();

        [Fact]
        public void Hash_IsSaltedPbkdf2_AndVerifies()
        {
            var first = _hasher.HashPassword("Passw0rd!");
            var second = _hasher.HashPassword("Passw0rd!");

            first.Should().StartWith($"PBKDF2$SHA512${PasswordHasher.Iterations}$");
            first.Should().NotBe(second, "her hash rastgele bir salt kullanmalı");
            _hasher.VerifyPassword(first, "Passw0rd!").Should().Be(PasswordVerification.Success);
            _hasher.VerifyPassword(first, "wrong").Should().Be(PasswordVerification.Failed);
        }

        [Fact]
        public void LegacySha256Hash_Verifies_AndRequestsRehash()
        {
            // Eski HashService.HashWithSalt formatı: base64(SHA256(şifre + sabit salt))
            var legacy = Convert.ToBase64String(SHA256.HashData(Encoding.UTF8.GetBytes("Passw0rd!" + "PasswordSaltSecretKey")));

            _hasher.VerifyPassword(legacy, "Passw0rd!").Should().Be(PasswordVerification.SuccessRehashNeeded);
            _hasher.VerifyPassword(legacy, "wrong").Should().Be(PasswordVerification.Failed);
        }

        [Fact]
        public void HashWithLowerIterationCount_RequestsRehash()
        {
            var salt = RandomNumberGenerator.GetBytes(16);
            var hash = Rfc2898DeriveBytes.Pbkdf2("Passw0rd!", salt, 1000, HashAlgorithmName.SHA512, 32);
            var weak = $"PBKDF2$SHA512$1000${Convert.ToBase64String(salt)}${Convert.ToBase64String(hash)}";

            _hasher.VerifyPassword(weak, "Passw0rd!").Should().Be(PasswordVerification.SuccessRehashNeeded);
        }

        [Theory]
        [InlineData("")]
        [InlineData("PBKDF2$SHA512$abc$xx$yy")]
        [InlineData("PBKDF2$MD5$1000$AAAA$AAAA")]
        [InlineData("PBKDF2$SHA512$1000$not-base64$AAAA")]
        public void MalformedHash_Fails(string hash)
        {
            _hasher.VerifyPassword(hash, "Passw0rd!").Should().Be(PasswordVerification.Failed);
        }
    }
}
