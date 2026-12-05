using System.Net.Http.Headers;
using System.Net.Http.Json;

namespace IntegrationTest
{
    public sealed record ApiEnvelope<T>(bool Success, int Status, string? ResponseCode, List<string>? Errors, T? Data);
    public sealed record TokenPair(string? AccessToken, string? RefreshToken);
    public sealed record UserItem(long Id, string Email, string Name);
    public sealed record PagedUsers(List<UserItem> Items, int Page, int PageSize, int TotalCount, int TotalPages);

    public static class ApiTestHelpers
    {
        public static async Task<ApiEnvelope<T>> ReadEnvelopeAsync<T>(this HttpResponseMessage response)
            => (await response.Content.ReadFromJsonAsync<ApiEnvelope<T>>())!;

        public static Task<HttpResponseMessage> LoginAsync(this HttpClient client, string email = ApiFactory.AdminEmail,
            string password = ApiFactory.AdminPassword, string? origin = null)
        {
            var request = new HttpRequestMessage(HttpMethod.Post, "/api/auth/login")
            {
                Content = JsonContent.Create(new { email, password })
            };
            if (origin != null)
                request.Headers.Add("Origin", origin);
            return client.SendAsync(request);
        }

        /// <summary>Mobil/servis istemcisi gibi giriş yapar ve token'ları body'den alır.</summary>
        public static async Task<TokenPair> LoginForTokensAsync(this HttpClient client)
        {
            var response = await client.LoginAsync();
            Assert.Equal(System.Net.HttpStatusCode.OK, response.StatusCode);
            var envelope = await response.ReadEnvelopeAsync<TokenPair>();
            Assert.False(string.IsNullOrEmpty(envelope.Data?.AccessToken));
            return envelope.Data!;
        }

        public static Task<HttpResponseMessage> RefreshAsync(this HttpClient client, string refreshToken)
            => client.PostAsJsonAsync("/api/auth/refresh-token", new { refreshToken });

        public static HttpClient WithBearer(this HttpClient client, string accessToken)
        {
            client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);
            return client;
        }

        public static async Task<PagedUsers> GetUsersAsync(this HttpClient client, int pageSize = 100)
        {
            var response = await client.GetAsync($"/api/user?page=1&pageSize={pageSize}");
            Assert.Equal(System.Net.HttpStatusCode.OK, response.StatusCode);
            return (await response.ReadEnvelopeAsync<PagedUsers>()).Data!;
        }

        public static object NewUser(string? email = null) => new
        {
            email = email ?? $"user-{Guid.NewGuid():N}@integration.test",
            firstName = "Integration",
            lastName = "User",
            password = "Integration_User_1!"
        };

        /// <summary>Set-Cookie başlıklarını ad → değer sözlüğüne çevirir.</summary>
        public static Dictionary<string, (string Value, string Raw)> ReadSetCookies(this HttpResponseMessage response)
        {
            var result = new Dictionary<string, (string, string)>(StringComparer.OrdinalIgnoreCase);
            if (!response.Headers.TryGetValues("Set-Cookie", out var headers))
                return result;

            foreach (var header in headers)
            {
                var pair = header.Split(';', 2)[0];
                var separator = pair.IndexOf('=');
                result[pair[..separator].Trim()] = (pair[(separator + 1)..].Trim(), header);
            }
            return result;
        }

        public static async Task<T> EventuallyAsync<T>(Func<Task<T>> probe, Func<T, bool> condition, TimeSpan timeout)
        {
            var deadline = DateTime.UtcNow + timeout;
            T last;
            do
            {
                last = await probe();
                if (condition(last))
                    return last;
                await Task.Delay(500);
            } while (DateTime.UtcNow < deadline);

            return last;
        }
    }
}
