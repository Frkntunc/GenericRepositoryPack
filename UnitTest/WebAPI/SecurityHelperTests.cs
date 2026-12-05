using FluentAssertions;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.RateLimiting;
using System.Security.Claims;
using System.Text;
using WebAPI.Controllers;
using WebAPI.Extensions;
using WebAPI.Helper;
using WebAPI.Middleware;
using Workify.WebAPI.Controllers;

namespace UnitTest.WebAPI
{
    public class SecurityHelperTests
    {
        private static DefaultHttpContext Context(string? userId = null, string ip = "10.0.0.1", string path = "/api/user")
        {
            var context = new DefaultHttpContext();
            context.Connection.RemoteIpAddress = System.Net.IPAddress.Parse(ip);
            context.Request.Method = "POST";
            context.Request.Path = path;
            if (userId != null)
            {
                context.User = new ClaimsPrincipal(new ClaimsIdentity(new[] { new Claim(ClaimTypes.NameIdentifier, userId) }, "test"));
            }
            return context;
        }

        [Theory]
        [InlineData("?personId=5")]
        [InlineData("?onlyActive=true&sessionId=abc")]
        [InlineData("?condition=new&region=tr")]
        [InlineData("Meeting on Monday = fine")]
        [InlineData("a < b and c > d")]
        public void Xss_AllowsLegitimateInput(string input)
        {
            XssProtectionMiddleware.ContainsXssPayload(input).Should().BeFalse();
        }

        [Theory]
        [InlineData("<script>alert(1)</script>")]
        [InlineData("<img src=x onerror=alert(1)>")]
        [InlineData("\" onerror=alert(1)")]
        [InlineData("x onmouseover = alert(1)")]
        [InlineData("javascript:alert(1)")]
        [InlineData("&lt;svg onload=alert(1)&gt;")]
        public void Xss_DetectsPayloads(string input)
        {
            XssProtectionMiddleware.ContainsXssPayload(input).Should().BeTrue();
        }

        [Theory]
        [InlineData("https://app.example.com", true)]
        [InlineData("https://APP.example.com/", true)]
        [InlineData("https://app.example.com.evil.com", false)]
        [InlineData("http://app.example.com", false)]
        [InlineData(null, false)]
        public void TrustedOrigin_RequiresExactMatch(string? origin, bool expected)
        {
            AuthenticationResponseExtensions.IsTrustedOrigin(origin, new[] { "https://app.example.com" }).Should().Be(expected);
        }

        [Fact]
        public void ClientKey_UsesUserId_WhenAuthenticated_OtherwiseIp()
        {
            ClientIdentity.GetClientKey(Context(userId: "7")).Should().Be("user:7");
            ClientIdentity.GetClientKey(Context(userId: "8")).Should().NotBe(ClientIdentity.GetClientKey(Context(userId: "7")));
            ClientIdentity.GetClientKey(Context()).Should().Be("ip:10.0.0.1");
        }

        [Fact]
        public void IdempotencyCacheKey_IsScopedByUserAndEndpoint()
        {
            var userA = IdempotencyMiddleware.BuildCacheKey(Context(userId: "1"), "same-key");
            var userB = IdempotencyMiddleware.BuildCacheKey(Context(userId: "2"), "same-key");
            var otherPath = IdempotencyMiddleware.BuildCacheKey(Context(userId: "1", path: "/api/order"), "same-key");

            userA.Should().NotBe(userB);
            userA.Should().NotBe(otherPath);
            userA.Should().Be(IdempotencyMiddleware.BuildCacheKey(Context(userId: "1"), "same-key"));
        }

        [Fact]
        public async Task RequestFingerprint_DependsOnBody_AndRewindsStream()
        {
            static DefaultHttpContext WithBody(string body)
            {
                var c = new DefaultHttpContext();
                c.Request.Body = new MemoryStream(Encoding.UTF8.GetBytes(body));
                return c;
            }

            var a = WithBody("{\"email\":\"a@b.com\"}");
            var fingerprintA = await IdempotencyMiddleware.ComputeRequestFingerprintAsync(a.Request, CancellationToken.None);
            var fingerprintB = await IdempotencyMiddleware.ComputeRequestFingerprintAsync(WithBody("{\"email\":\"x@y.com\"}").Request, CancellationToken.None);

            fingerprintA.Should().NotBe(fingerprintB);
            a.Request.Body.Position.Should().Be(0);
            (await new StreamReader(a.Request.Body).ReadToEndAsync()).Should().Contain("a@b.com");
        }

        [Fact]
        public void RateLimitPolicies_AreAppliedToControllers()
        {
            // MVC, attribute'ları inherit: true ile okur; BaseController'daki policy tüm controller'lara uygulanır.
            typeof(UserController).GetCustomAttributes(typeof(EnableRateLimitingAttribute), inherit: true)
                .Cast<EnableRateLimitingAttribute>().Single().PolicyName.Should().Be(RateLimitingExtensions.UserPolicy);

            typeof(AuthController).GetMethod(nameof(AuthController.Login))!
                .GetCustomAttributes(typeof(EnableRateLimitingAttribute), inherit: true)
                .Cast<EnableRateLimitingAttribute>().Single().PolicyName.Should().Be(RateLimitingExtensions.StrictLoginPolicy);
        }
    }
}
