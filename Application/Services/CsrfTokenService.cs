using ApplicationService.Services.Common;
using Microsoft.Extensions.Options;
using Shared.Options;
using System;
using System.Buffers.Text;
using System.Collections.Generic;
using System.Security.Cryptography;
using System.Text;

namespace ApplicationService.Services
{
    public class CsrfTokenService : ICsrfTokenService, ISingletonService
    {
        private readonly byte[] _secretKey;

        public CsrfTokenService(IOptions<CsrfOptions> options)
        {
            _secretKey = Encoding.UTF8.GetBytes(options.Value.SecretKey);
        }

        public string GenerateToken()
        {
            var randomBytes = RandomNumberGenerator.GetBytes(32);
            // Base64Url: "+", "/", "=" içermez. Standart Base64 cookie yazılırken URL-encode edilir; tarayıcıda
            // document.cookie ile okunup header'a konan değer (%2B...) sunucuda çözülmüş cookie ile eşleşmez ve
            // cookie tabanlı her POST/PUT/DELETE 403 alırdı.
            var randomPart = Base64Url.EncodeToString(randomBytes);

            var signature = ComputeHmac(randomPart);

            return $"{randomPart}.{signature}";
        }

        public bool ValidateToken(string token)
        {
            if (string.IsNullOrEmpty(token))
                return false;

            var dotIndex = token.IndexOf('.');
            if (dotIndex < 0 || dotIndex == token.Length - 1)
                return false;

            var randomPart = token[..dotIndex];
            var signature = token[(dotIndex + 1)..];

            var expectedSignature = ComputeHmac(randomPart);

            return CryptographicOperations.FixedTimeEquals(
                Encoding.UTF8.GetBytes(signature),
                Encoding.UTF8.GetBytes(expectedSignature));
        }

        private string ComputeHmac(string data)
        {
            using var hmac = new HMACSHA256(_secretKey);
            var hash = hmac.ComputeHash(Encoding.UTF8.GetBytes(data));
            return Base64Url.EncodeToString(hash);
        }
    }
}
