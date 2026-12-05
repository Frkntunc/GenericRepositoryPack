using ApplicationService.Services;
using FluentAssertions;
using Microsoft.Extensions.Options;
using Shared.Options;

namespace UnitTest.Application.Auth
{
    public class CsrfTokenServiceTests
    {
        private static CsrfTokenService Create(string secret = "unit-test-csrf-secret-key-0123456789abcdef")
            => new(Options.Create(new CsrfOptions { SecretKey = secret }));

        [Fact]
        public void Token_IsCookieSafe_SoTheValueReadByJavaScriptMatchesTheServerSideCookie()
        {
            var service = Create();

            for (var i = 0; i < 200; i++)
            {
                var token = service.GenerateToken();
                // Response.Cookies.Append değeri URL-encode eder; encode sonrası değişmeyen token double-submit'te eşleşir.
                Uri.EscapeDataString(token).Should().Be(token);
                service.ValidateToken(token).Should().BeTrue();
            }
        }

        [Fact]
        public void Token_SignedWithAnotherSecret_OrTampered_IsRejected()
        {
            var token = Create().GenerateToken();

            Create("another-csrf-secret-key-0123456789abcdefgh").ValidateToken(token).Should().BeFalse();
            Create().ValidateToken("x" + token).Should().BeFalse();
            Create().ValidateToken("no-signature").Should().BeFalse();
        }
    }
}
