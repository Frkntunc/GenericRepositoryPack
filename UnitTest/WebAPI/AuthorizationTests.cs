using ApplicationService.Repositories;
using ApplicationService.Services;
using ApplicationService.Services.Common;
using Domain.Entities;
using FluentAssertions;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Authorization.Policy;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Options;
using Moq;
using Shared.Constants;
using Shared.Contracts;
using Shared.Options;
using Shared.Static;
using System.Security.Claims;
using System.Text.Json;
using WebAPI.Auth;

namespace UnitTest.WebAPI
{
    public class AuthorizationTests
    {
        private static ClaimsPrincipal AuthenticatedUser(string userId) =>
            new(new ClaimsIdentity(new[] { new Claim(ClaimTypes.NameIdentifier, userId) }, "test"));

        private static async Task<bool> EvaluateAsync(IUserPermissionService service, ClaimsPrincipal user, string permission)
        {
            var requirement = new PermissionRequirement(permission);
            var context = new AuthorizationHandlerContext(new[] { requirement }, user, null);
            await new PermissionAuthorizationHandler(service).HandleAsync(context);
            return context.HasSucceeded;
        }

        [Fact]
        public async Task UserWithPermission_Succeeds_OtherwiseFails()
        {
            var service = new Mock<IUserPermissionService>();
            service.Setup(s => s.GetPermissionsAsync(7, It.IsAny<CancellationToken>()))
                .ReturnsAsync(new[] { Permissions.GetUsers });

            (await EvaluateAsync(service.Object, AuthenticatedUser("7"), Permissions.GetUsers)).Should().BeTrue();
            (await EvaluateAsync(service.Object, AuthenticatedUser("7"), Permissions.CreateUser)).Should().BeFalse();
            (await EvaluateAsync(service.Object, new ClaimsPrincipal(new ClaimsIdentity()), Permissions.GetUsers)).Should().BeFalse();
        }

        [Fact]
        public async Task PermissionService_FallsBackToDatabase_WhenCacheIsEmpty_AndCachesResult()
        {
            var cache = new Mock<ICacheService>();
            cache.Setup(c => c.GetAsync<List<string>>(It.IsAny<string>(), It.IsAny<CancellationToken>()))
                .ReturnsAsync((List<string>?)null);

            var permission = Permission.Create(Permissions.GetUsers, null, PermissionGroup.Create("g"));
            var role = Role.Create("Admin", null);
            role.GrantPermission(permission);
            var user = User.Create("a@b.com", "A", "B", "hash");
            user.AssignRole(role);

            var users = new Mock<IUserRepository>();
            users.Setup(r => r.GetByIdWithRolesAsync(7, It.IsAny<CancellationToken>())).ReturnsAsync(user);

            var service = new UserPermissionService(cache.Object, users.Object, Options.Create(new JwtOptions()));

            var permissions = await service.GetPermissionsAsync(7);

            permissions.Should().BeEquivalentTo(new[] { Permissions.GetUsers });
            cache.Verify(c => c.SetAsync(It.IsAny<string>(), It.IsAny<List<string>>(), It.IsAny<TimeSpan?>(), It.IsAny<TimeSpan?>(), It.IsAny<CancellationToken>()), Times.Once);
        }

        [Fact]
        public async Task PermissionService_ReturnsNothing_ForBlockedUser()
        {
            var cache = new Mock<ICacheService>();
            var user = User.Create("a@b.com", "A", "B", "hash");
            user.BlockUser();
            var users = new Mock<IUserRepository>();
            users.Setup(r => r.GetByIdWithRolesAsync(7, It.IsAny<CancellationToken>())).ReturnsAsync(user);

            var service = new UserPermissionService(cache.Object, users.Object, Options.Create(new JwtOptions()));

            (await service.GetPermissionsAsync(7)).Should().BeEmpty();
        }

        [Theory]
        [InlineData(true, 403, ResponseCodes.Forbidden)]
        [InlineData(false, 401, ResponseCodes.UnauthorizedError)]
        public async Task FailedAuthorization_WritesApiResponse(bool authenticated, int expectedStatus, string expectedCode)
        {
            var context = new DefaultHttpContext
            {
                User = authenticated ? AuthenticatedUser("7") : new ClaimsPrincipal(new ClaimsIdentity())
            };
            context.Response.Body = new MemoryStream();

            var result = authenticated ? PolicyAuthorizationResult.Forbid() : PolicyAuthorizationResult.Challenge();
            var nextCalled = false;

            await new ApiAuthorizationResultHandler().HandleAsync(_ => { nextCalled = true; return Task.CompletedTask; },
                context, new AuthorizationPolicyBuilder().RequireAuthenticatedUser().Build(), result);

            nextCalled.Should().BeFalse();
            context.Response.StatusCode.Should().Be(expectedStatus);
            context.Response.Body.Position = 0;
            var body = await JsonSerializer.DeserializeAsync<ApiResponse>(context.Response.Body,
                new JsonSerializerOptions { PropertyNameCaseInsensitive = true });
            body!.ResponseCode.Should().Be(expectedCode);
        }
    }
}
