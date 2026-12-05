using FluentAssertions;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Moq;
using StackExchange.Redis;
using WebAPI.HealthChecks;

namespace UnitTest.WebAPI
{
    public class HealthCheckTests
    {
        private static HealthCheckContext ContextFor(IHealthCheck check)
            => new() { Registration = new HealthCheckRegistration("redis", check, HealthStatus.Unhealthy, null) };

        [Fact]
        public async Task Redis_Disconnected_IsUnhealthy()
        {
            var redis = new Mock<IConnectionMultiplexer>();
            redis.Setup(r => r.IsConnected).Returns(false);
            var check = new RedisHealthCheck(redis.Object);

            var result = await check.CheckHealthAsync(ContextFor(check));

            result.Status.Should().Be(HealthStatus.Unhealthy);
        }

        [Fact]
        public async Task Redis_Ping_IsHealthy()
        {
            var database = new Mock<IDatabase>();
            database.Setup(d => d.PingAsync(It.IsAny<CommandFlags>())).ReturnsAsync(TimeSpan.FromMilliseconds(3));
            var redis = new Mock<IConnectionMultiplexer>();
            redis.Setup(r => r.IsConnected).Returns(true);
            redis.Setup(r => r.GetDatabase(It.IsAny<int>(), It.IsAny<object>())).Returns(database.Object);
            var check = new RedisHealthCheck(redis.Object);

            var result = await check.CheckHealthAsync(ContextFor(check));

            result.Status.Should().Be(HealthStatus.Healthy);
        }

        [Fact]
        public async Task ResponseWriter_DoesNotLeakExceptionDetails()
        {
            var context = new DefaultHttpContext();
            context.Response.Body = new MemoryStream();
            var report = new HealthReport(new Dictionary<string, HealthReportEntry>
            {
                ["sqlserver"] = new(HealthStatus.Unhealthy, null, TimeSpan.FromMilliseconds(5),
                    new Exception("Login failed for user 'sa' Password=hunter2"), null)
            }, TimeSpan.FromMilliseconds(5));

            await HealthCheckExtensions.WriteResponseAsync(context, report);

            context.Response.Body.Position = 0;
            var body = await new StreamReader(context.Response.Body).ReadToEndAsync();
            body.Should().Contain("\"status\":\"Unhealthy\"").And.Contain("sqlserver").And.NotContain("hunter2");
        }

        [Fact]
        public void HealthEndpoints_AreAnonymous()
        {
            var config = new ConfigurationBuilder()
                .SetBasePath(AppContext.BaseDirectory)
                .AddJsonFile("appsettings.json")
                .Build();

            config.GetSection("AuthMiddleware:AnonymousPaths").Get<string[]>()
                .Should().Contain(new[] { HealthCheckExtensions.LivePath, HealthCheckExtensions.ReadyPath });
        }
    }
}
