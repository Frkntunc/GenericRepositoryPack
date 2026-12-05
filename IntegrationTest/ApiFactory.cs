using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.DependencyInjection;
using System.Net;
using Testcontainers.MsSql;
using Testcontainers.RabbitMq;
using Testcontainers.Redis;

namespace IntegrationTest
{
    /// <summary>
    /// Uygulamayı gerçek bağımlılıklarla (SQL Server, Redis, RabbitMQ container'ları) TestServer üzerinde çalıştırır.
    /// Açılışta migration'lar ve seed gerçekten uygulanır.
    /// </summary>
    public sealed class ApiFactory : WebApplicationFactory<Program>, IAsyncLifetime
    {
        public const string AdminEmail = "admin@integration.test";
        public const string AdminPassword = "Integration_Admin_1!";
        public const string WebOrigin = "https://web.integration.test";

        /// <summary>İstemci IP'sini taklit etmek için (IP bazlı rate limit testleri).</summary>
        public const string TestClientIpHeader = "X-Test-Client-IP";

        private readonly MsSqlContainer _sqlServer = new MsSqlBuilder("mcr.microsoft.com/mssql/server:2022-latest")
            .Build();

        private readonly RedisContainer _redis = new RedisBuilder("redis:7-alpine")
            .Build();

        private readonly RabbitMqContainer _rabbitMq = new RabbitMqBuilder("rabbitmq:3-alpine")
            .WithUsername("integration")
            .WithPassword("integration")
            .Build();

        public async Task InitializeAsync()
        {
            await Task.WhenAll(_sqlServer.StartAsync(), _redis.StartAsync(), _rabbitMq.StartAsync());
        }

        public new async Task DisposeAsync()
        {
            await base.DisposeAsync();
            await Task.WhenAll(_sqlServer.DisposeAsync().AsTask(), _redis.DisposeAsync().AsTask(), _rabbitMq.DisposeAsync().AsTask());
        }

        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            builder.UseEnvironment("Testing");

            var sql = new SqlConnectionStringBuilder(_sqlServer.GetConnectionString()) { InitialCatalog = "GenericRepositoryIntegration" };

            // UseSetting değerleri Program.cs'teki builder aşamasında da (Redis bağlantısı gibi) okunabilir.
            builder.UseSetting("ConnectionStrings:SqlServerConnectionString", sql.ConnectionString);
            builder.UseSetting("Cache:RedisConfiguration", _redis.GetConnectionString());
            builder.UseSetting("Cache:RedisInstanceName", "integration_");
            builder.UseSetting("Queue:RabbitMqHost", _rabbitMq.Hostname);
            builder.UseSetting("Queue:RabbitMqPort", _rabbitMq.GetMappedPublicPort(RabbitMqBuilder.RabbitMqPort).ToString());
            builder.UseSetting("Queue:RabbitMqUsername", "integration");
            builder.UseSetting("Queue:RabbitMqPassword", "integration");
            builder.UseSetting("Jwt:SecretKey", "integration-test-jwt-secret-key-0123456789");
            builder.UseSetting("Csrf:SecretKey", "integration-test-csrf-secret-key-0123456789");
            builder.UseSetting("WebClient:TrustedOrigins:0", WebOrigin);
            builder.UseSetting("Seed:AdminEmail", AdminEmail);
            builder.UseSetting("Seed:AdminPassword", AdminPassword);
            // Kullanıcı bazlı limit testleri yavaşlatmasın; login limiti (IP bazlı) varsayılan değerinde (5/dk) kalır.
            builder.UseSetting("RateLimiting:UserPermitLimit", "10000");

            builder.ConfigureTestServices(services =>
            {
                services.AddSingleton<IStartupFilter, TestClientIpStartupFilter>();
            });
        }

        /// <summary>Her test kendi IP'siyle gelir; böylece login rate limit'i testler arasında paylaşılmaz.</summary>
        public HttpClient CreateApiClient(string? clientIp = null)
        {
            var client = CreateClient(new WebApplicationFactoryClientOptions
            {
                BaseAddress = new Uri("https://localhost"),
                AllowAutoRedirect = false,
                HandleCookies = false
            });
            client.DefaultRequestHeaders.Add(TestClientIpHeader, clientIp ?? RandomIp());
            return client;
        }

        public static string RandomIp() => $"10.{Random.Shared.Next(0, 255)}.{Random.Shared.Next(0, 255)}.{Random.Shared.Next(1, 254)}";

        private sealed class TestClientIpStartupFilter : IStartupFilter
        {
            public Action<IApplicationBuilder> Configure(Action<IApplicationBuilder> next) => app =>
            {
                app.Use(async (context, nextMiddleware) =>
                {
                    if (context.Request.Headers.TryGetValue(TestClientIpHeader, out var ip) && IPAddress.TryParse(ip, out var address))
                    {
                        context.Connection.RemoteIpAddress = address;
                    }
                    await nextMiddleware(context);
                });
                next(app);
            };
        }
    }

    [CollectionDefinition(Name)]
    public sealed class ApiCollection : ICollectionFixture<ApiFactory>
    {
        public const string Name = "api";
    }
}
