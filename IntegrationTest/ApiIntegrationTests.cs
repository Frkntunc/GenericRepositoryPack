using System.Net;
using System.Net.Http.Json;

namespace IntegrationTest
{
    [Collection(ApiCollection.Name)]
    public class HealthTests
    {
        private readonly ApiFactory _factory;
        public HealthTests(ApiFactory factory) => _factory = factory;

        [Fact]
        public async Task Live_IsAnonymous_AndHealthy()
        {
            var response = await _factory.CreateApiClient().GetAsync("/health/live");

            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        }

        [Fact]
        public async Task Ready_ReportsAllDependenciesHealthy()
        {
            var client = _factory.CreateApiClient();

            // MassTransit bus'ı açılıştan birkaç saniye sonra hazır olur.
            var response = await ApiTestHelpers.EventuallyAsync(
                () => client.GetAsync("/health/ready"), r => r.StatusCode == HttpStatusCode.OK, TimeSpan.FromSeconds(60));

            var body = await response.Content.ReadAsStringAsync();
            Assert.True(response.StatusCode == HttpStatusCode.OK, body);
            Assert.Contains("\"sqlserver\"", body);
            Assert.Contains("\"redis\"", body);
            Assert.Contains("\"masstransit\"", body);
        }
    }

    [Collection(ApiCollection.Name)]
    public class AuthenticationTests
    {
        private readonly ApiFactory _factory;
        public AuthenticationTests(ApiFactory factory) => _factory = factory;

        [Fact]
        public async Task ProtectedEndpoint_WithoutToken_Returns401()
        {
            var response = await _factory.CreateApiClient().GetAsync("/api/user");

            Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        }

        [Fact]
        public async Task WrongPassword_Returns401_WithGenericError()
        {
            var response = await _factory.CreateApiClient().LoginAsync(password: "wrong-password");

            Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
            Assert.Equal("3020", (await response.ReadEnvelopeAsync<TokenPair>()).ResponseCode);
        }

        [Fact]
        public async Task SeededAdmin_CanLogin_AndListUsers()
        {
            var client = _factory.CreateApiClient();
            var tokens = await client.LoginForTokensAsync();

            var users = await client.WithBearer(tokens.AccessToken!).GetUsersAsync();

            Assert.Contains(users.Items, u => u.Email == ApiFactory.AdminEmail);
            Assert.Equal(1, users.Page);
        }

        [Fact]
        public async Task RefreshToken_IsRotated_AndReuseRevokesTheWholeFamily()
        {
            var client = _factory.CreateApiClient();
            var first = await client.LoginForTokensAsync();

            var rotated = await client.RefreshAsync(first.RefreshToken!);
            Assert.Equal(HttpStatusCode.OK, rotated.StatusCode);
            var second = (await rotated.ReadEnvelopeAsync<TokenPair>()).Data!;
            Assert.NotEqual(first.RefreshToken, second.RefreshToken);

            // Eski (kullanılmış) token tekrar gelirse: çalınmış kabul edilir, reddedilir ve tüm oturumlar kapatılır.
            Assert.Equal(HttpStatusCode.Unauthorized, (await client.RefreshAsync(first.RefreshToken!)).StatusCode);
            Assert.Equal(HttpStatusCode.Unauthorized, (await client.RefreshAsync(second.RefreshToken!)).StatusCode);
        }

        [Fact]
        public async Task Login_IsRateLimitedPerIp()
        {
            var client = _factory.CreateApiClient(ApiFactory.RandomIp());

            var statuses = new List<HttpStatusCode>();
            for (var i = 0; i < 6; i++)
            {
                statuses.Add((await client.LoginAsync("nobody@integration.test", "whatever-password")).StatusCode);
            }

            Assert.All(statuses.Take(5), s => Assert.Equal(HttpStatusCode.Unauthorized, s));
            Assert.Equal(HttpStatusCode.TooManyRequests, statuses[5]);

            // Başka bir IP etkilenmez.
            Assert.Equal(HttpStatusCode.Unauthorized,
                (await _factory.CreateApiClient(ApiFactory.RandomIp()).LoginAsync("nobody@integration.test", "whatever-password")).StatusCode);
        }
    }

    [Collection(ApiCollection.Name)]
    public class WebClientCsrfTests
    {
        private readonly ApiFactory _factory;
        public WebClientCsrfTests(ApiFactory factory) => _factory = factory;

        [Fact]
        public async Task WebLogin_SetsHttpOnlyCookies_AndUnsafeRequestsRequireCsrfHeader()
        {
            var client = _factory.CreateApiClient();

            var login = await client.LoginAsync(origin: ApiFactory.WebOrigin);
            Assert.Equal(HttpStatusCode.OK, login.StatusCode);

            // Web istemcisinde token'lar body'de dönmez, HttpOnly cookie'ye yazılır.
            var body = await login.ReadEnvelopeAsync<TokenPair>();
            Assert.Null(body.Data?.AccessToken);
            Assert.Null(body.Data?.RefreshToken);

            var cookies = login.ReadSetCookies();
            Assert.Contains("httponly", cookies["accessToken"].Raw, StringComparison.OrdinalIgnoreCase);
            Assert.Contains("httponly", cookies["refreshToken"].Raw, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("httponly", cookies["XSRF-TOKEN"].Raw, StringComparison.OrdinalIgnoreCase);

            var cookieHeader = string.Join("; ", cookies.Select(c => $"{c.Key}={c.Value.Value}"));

            HttpRequestMessage CreateUserRequest(string? csrf)
            {
                var request = new HttpRequestMessage(HttpMethod.Post, "/api/user") { Content = JsonContent.Create(ApiTestHelpers.NewUser()) };
                request.Headers.Add("Cookie", cookieHeader);
                request.Headers.Add("Origin", ApiFactory.WebOrigin);
                if (csrf != null)
                    request.Headers.Add("X-CSRF-TOKEN", csrf);
                return request;
            }

            var withoutCsrf = await client.SendAsync(CreateUserRequest(null));
            Assert.Equal(HttpStatusCode.Forbidden, withoutCsrf.StatusCode);
            Assert.Equal("4004", (await withoutCsrf.ReadEnvelopeAsync<object>()).ResponseCode);

            var wrongCsrf = await client.SendAsync(CreateUserRequest("forged-token"));
            Assert.Equal(HttpStatusCode.Forbidden, wrongCsrf.StatusCode);

            var withCsrf = await client.SendAsync(CreateUserRequest(cookies["XSRF-TOKEN"].Value));
            Assert.Equal(HttpStatusCode.OK, withCsrf.StatusCode);
        }
    }

    [Collection(ApiCollection.Name)]
    public class UserManagementTests
    {
        private readonly ApiFactory _factory;
        public UserManagementTests(ApiFactory factory) => _factory = factory;

        [Fact]
        public async Task CreatingUser_InvalidatesCachedList_ThroughOutboxAndRabbitMq()
        {
            var client = _factory.CreateApiClient();
            client.WithBearer((await client.LoginForTokensAsync()).AccessToken!);

            // Liste cache'lenir.
            var before = await client.GetUsersAsync();
            Assert.Equal(before.TotalCount, (await client.GetUsersAsync()).TotalCount);

            var email = $"outbox-{Guid.NewGuid():N}@integration.test";
            var create = await client.PostAsJsonAsync("/api/user", ApiTestHelpers.NewUser(email));
            Assert.Equal(HttpStatusCode.OK, create.StatusCode);

            // Mesaj outbox'tan RabbitMQ'ya, oradan consumer'a gider ve cache'i geçersiz kılar.
            var after = await ApiTestHelpers.EventuallyAsync(
                () => client.GetUsersAsync(), u => u.TotalCount == before.TotalCount + 1, TimeSpan.FromSeconds(30));

            Assert.Equal(before.TotalCount + 1, after.TotalCount);
            Assert.Contains(after.Items, u => u.Email == email);
        }

        [Fact]
        public async Task DuplicateEmail_Returns409()
        {
            var client = _factory.CreateApiClient();
            client.WithBearer((await client.LoginForTokensAsync()).AccessToken!);

            var response = await client.PostAsJsonAsync("/api/user", ApiTestHelpers.NewUser(ApiFactory.AdminEmail));

            Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
            Assert.Equal("3021", (await response.ReadEnvelopeAsync<object>()).ResponseCode);
        }

        [Fact]
        public async Task InvalidPaging_Returns400_WithValidationErrors()
        {
            var client = _factory.CreateApiClient();
            client.WithBearer((await client.LoginForTokensAsync()).AccessToken!);

            var response = await client.GetAsync("/api/user?page=0&pageSize=1000");

            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
            var envelope = await response.ReadEnvelopeAsync<object>();
            Assert.Equal("1002", envelope.ResponseCode);
            Assert.Equal(2, envelope.Errors!.Count);
        }
    }
}
