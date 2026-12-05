using ApplicationService.Features.Commands.CommandRequests.Auth;
using ApplicationService.Services;
using ApplicationService.Services.Common;
using FluentAssertions;
using MediatR;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Moq;
using Shared.Constants;
using Shared.Contracts;
using Shared.DTOs.Auth;
using Shared.DTOs.Common;
using Shared.Options;
using WebAPI.Model.Auth;
using Workify.WebAPI.Controllers;

namespace UnitTest.WebAPI
{
    public class AuthControllerTests
    {
        private readonly Mock<IMediator> _mediator = new();
        private readonly CookieTokenOptions _cookieOptions = new();
        private readonly CsrfOptions _csrfOptions = new() { SecretKey = "test-csrf-secret-key-1234567890" };

        private AuthController CreateController(Action<HttpRequest>? configureRequest = null)
        {
            var services = new ServiceCollection();
            services.AddSingleton(Options.Create(_cookieOptions));
            services.AddSingleton(Options.Create(_csrfOptions));
            services.AddSingleton(Options.Create(new WebClientOptions { TrustedOrigins = ["https://app.example.com"] }));
            services.AddSingleton<ICsrfTokenService>(new CsrfTokenService(Options.Create(_csrfOptions)));

            var httpContext = new DefaultHttpContext { RequestServices = services.BuildServiceProvider() };
            configureRequest?.Invoke(httpContext.Request);

            return new AuthController(_mediator.Object, Options.Create(_cookieOptions), Options.Create(_csrfOptions))
            {
                ControllerContext = new ControllerContext { HttpContext = httpContext }
            };
        }

        private void SetupLogin() =>
            _mediator.Setup(m => m.Send(It.IsAny<LoginCommand>(), It.IsAny<CancellationToken>()))
                .ReturnsAsync(() => ServiceResponse<LoginResponse>.Success(
                    new LoginResponse { AccessToken = "access", RefreshToken = "refresh" }, ResponseCodes.Success));

        private static string[] SetCookies(AuthController controller) =>
            controller.Response.Headers.SetCookie.Select(c => c!).ToArray();

        [Fact]
        public async Task Login_FromWebClient_WritesAuthCookies_AndRemovesTokensFromBody()
        {
            SetupLogin();
            var controller = CreateController(r => r.Headers["X-Client-Type"] = "Web");

            var result = await controller.Login(new LoginRequest { Email = "a@b.com", Password = "Passw0rd!" }, CancellationToken.None);

            var body = (ApiResponse<LoginResponse>)((ObjectResult)result).Value!;
            body.Data!.AccessToken.Should().BeNull();
            body.Data.RefreshToken.Should().BeNull();

            var cookies = SetCookies(controller);
            cookies.Should().Contain(c => c.StartsWith("accessToken=access") && c.Contains("path=/") && c.Contains("httponly"));
            cookies.Should().Contain(c => c.StartsWith("refreshToken=refresh") && c.Contains("path=/") && c.Contains("httponly"));
            cookies.Should().Contain(c => c.StartsWith("XSRF-TOKEN="));
        }

        [Fact]
        public async Task Login_FromTrustedOrigin_WithoutClientTypeHeader_IsTreatedAsWebClient()
        {
            SetupLogin();
            var controller = CreateController(r => r.Headers.Origin = "https://app.example.com");

            await controller.Login(new LoginRequest { Email = "a@b.com", Password = "Passw0rd!" }, CancellationToken.None);

            SetCookies(controller).Should().Contain(c => c.StartsWith("accessToken="));
        }

        [Fact]
        public async Task Login_FromNonWebClient_ReturnsTokensInBody_WithoutCookies()
        {
            SetupLogin();
            var controller = CreateController();

            var result = await controller.Login(new LoginRequest { Email = "a@b.com", Password = "Passw0rd!" }, CancellationToken.None);

            var body = (ApiResponse<LoginResponse>)((ObjectResult)result).Value!;
            body.Data!.AccessToken.Should().Be("access");
            body.Data.RefreshToken.Should().Be("refresh");
            SetCookies(controller).Should().BeEmpty();
        }

        [Fact]
        public async Task Login_WithWrongCredentials_Returns401()
        {
            _mediator.Setup(m => m.Send(It.IsAny<LoginCommand>(), It.IsAny<CancellationToken>()))
                .ReturnsAsync(ServiceResponse<LoginResponse>.Fail(ResponseCodes.EmailOrPasswordWrong));
            var controller = CreateController();

            var result = await controller.Login(new LoginRequest { Email = "a@b.com", Password = "wrong" }, CancellationToken.None);

            ((ObjectResult)result).StatusCode.Should().Be(401);
        }

        [Fact]
        public async Task RefreshToken_WithoutCookie_UsesTokenFromBody()
        {
            RefreshTokenCommand? sent = null;
            _mediator.Setup(m => m.Send(It.IsAny<RefreshTokenCommand>(), It.IsAny<CancellationToken>()))
                .Callback((IRequest<ServiceResponse<RefreshTokenResponse>> c, CancellationToken _) => sent = (RefreshTokenCommand)c)
                .ReturnsAsync(ServiceResponse<RefreshTokenResponse>.Success(
                    new RefreshTokenResponse { AccessToken = "new-access", RefreshToken = "new-refresh" }, ResponseCodes.Success));
            var controller = CreateController();

            var result = await controller.RefreshToken(new RefreshTokenRequest { RefreshToken = "body-token" }, CancellationToken.None);

            sent!.RefreshToken.Should().Be("body-token");
            ((ObjectResult)result).StatusCode.Should().Be(200);
        }

        [Fact]
        public async Task RefreshToken_PrefersCookie_AndRotatesCookiesForWebClient()
        {
            RefreshTokenCommand? sent = null;
            _mediator.Setup(m => m.Send(It.IsAny<RefreshTokenCommand>(), It.IsAny<CancellationToken>()))
                .Callback((IRequest<ServiceResponse<RefreshTokenResponse>> c, CancellationToken _) => sent = (RefreshTokenCommand)c)
                .ReturnsAsync(ServiceResponse<RefreshTokenResponse>.Success(
                    new RefreshTokenResponse { AccessToken = "new-access", RefreshToken = "new-refresh" }, ResponseCodes.Success));
            var controller = CreateController(r =>
            {
                r.Headers["X-Client-Type"] = "Web";
                r.Headers.Cookie = "refreshToken=cookie-token";
            });

            await controller.RefreshToken(null, CancellationToken.None);

            sent!.RefreshToken.Should().Be("cookie-token");
            SetCookies(controller).Should().Contain(c => c.StartsWith("refreshToken=new-refresh"));
        }

        [Fact]
        public async Task RefreshToken_WithoutAnyToken_Returns401_WithoutCallingHandler()
        {
            var controller = CreateController();

            var result = await controller.RefreshToken(null, CancellationToken.None);

            ((ObjectResult)result).StatusCode.Should().Be(401);
            _mediator.Verify(m => m.Send(It.IsAny<RefreshTokenCommand>(), It.IsAny<CancellationToken>()), Times.Never);
        }
    }
}
