using ApplicationService.Features.Commands.CommandHandlers.Auth;
using ApplicationService.Features.Commands.CommandRequests.Auth;
using ApplicationService.Repositories;
using ApplicationService.Services;
using ApplicationService.Services.Common;
using ApplicationService.SharedKernel.Auth;
using Domain.Entities;
using UserEntity = Domain.Entities.User;
using FluentAssertions;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Moq;
using Shared.Constants;
using Shared.Enums;
using Shared.Options;
using System.Security.Cryptography;
using System.Text;

namespace UnitTest.Application.Auth
{
    public class LoginCommandHandlerTests
    {
        private const string Email = "ada@example.com";
        private const string Password = "Passw0rd!";

        private static readonly PasswordHasher Hasher = new();
        private static readonly string StrongHash = Hasher.HashPassword(Password);

        private readonly Mock<IUserRepository> _userRepository = new();
        private readonly Mock<IRefreshTokenRepository> _refreshTokenRepository = new();
        private readonly Mock<IUserPermissionService> _permissionService = new();
        private readonly LockoutOptions _lockout = new() { MaxFailedAccessAttempts = 3, LockoutMinutes = 15 };

        public LoginCommandHandlerTests()
        {
            _permissionService
                .Setup(p => p.CachePermissionsAsync(It.IsAny<UserEntity>(), It.IsAny<CancellationToken>()))
                .ReturnsAsync(new List<string> { "getusers" });
        }

        private LoginCommandHandler CreateHandler()
        {
            var jwt = new JwtTokenService(Options.Create(new JwtOptions
            {
                Issuer = "test",
                Audience = "test",
                SecretKey = "test-secret-key-that-is-long-enough-123456"
            }));

            var refreshTokenService = new RefreshTokenService(
                _refreshTokenRepository.Object, Options.Create(new CookieTokenOptions()), NullLogger<RefreshTokenService>.Instance);

            return new LoginCommandHandler(
                NullLogger<LoginCommandHandler>.Instance,
                Hasher,
                _userRepository.Object,
                jwt,
                refreshTokenService,
                _permissionService.Object,
                Options.Create(_lockout));
        }

        private UserEntity GivenUser(string passwordHash)
        {
            var user = UserEntity.Create(Email, "Ada", "Lovelace", passwordHash);
            _userRepository.Setup(r => r.GetByEmailAsync(Email, It.IsAny<CancellationToken>())).ReturnsAsync(user);
            return user;
        }

        private static LoginCommand Login(string password = Password) => new(Email, password, "127.0.0.1");

        [Fact]
        public async Task CorrectPassword_ReturnsTokens_AndResetsFailures()
        {
            var user = GivenUser(StrongHash);
            var handler = CreateHandler();
            await handler.Handle(Login("wrong"), CancellationToken.None);
            user.LoginTryCount.Should().Be(1);

            var result = await handler.Handle(Login(), CancellationToken.None);

            result.IsSuccess.Should().BeTrue();
            result.Data!.AccessToken.Should().NotBeNullOrEmpty();
            result.Data.RefreshToken.Should().NotBeNullOrEmpty();
            user.LoginTryCount.Should().Be(0);
            user.LastLoginIp.Should().Be("127.0.0.1");
            _refreshTokenRepository.Verify(r => r.Add(It.IsAny<RefreshToken>(), It.IsAny<CancellationToken>()), Times.Once);
        }

        [Fact]
        public async Task UnknownEmail_ReturnsGenericError()
        {
            var result = await CreateHandler().Handle(Login(), CancellationToken.None);

            result.IsSuccess.Should().BeFalse();
            result.ResponseCode.Should().Be(ResponseCodes.EmailOrPasswordWrong);
        }

        [Fact]
        public async Task RepeatedWrongPasswords_LockAccount_EvenForCorrectPasswordAfterwards()
        {
            var user = GivenUser(StrongHash);
            var handler = CreateHandler();

            (await handler.Handle(Login("x"), CancellationToken.None)).ResponseCode.Should().Be(ResponseCodes.EmailOrPasswordWrong);
            (await handler.Handle(Login("x"), CancellationToken.None)).ResponseCode.Should().Be(ResponseCodes.EmailOrPasswordWrong);
            (await handler.Handle(Login("x"), CancellationToken.None)).ResponseCode.Should().Be(ResponseCodes.UserLockedOut);

            user.LockoutEndDate.Should().BeCloseTo(DateTime.UtcNow.AddMinutes(15), TimeSpan.FromMinutes(1));

            var result = await handler.Handle(Login(), CancellationToken.None);
            result.IsSuccess.Should().BeFalse();
            result.ResponseCode.Should().Be(ResponseCodes.UserLockedOut);
        }

        [Fact]
        public async Task BlockedUser_CannotLogin_WithCorrectPassword()
        {
            var user = GivenUser(StrongHash);
            user.BlockUser();

            var result = await CreateHandler().Handle(Login(), CancellationToken.None);

            result.ResponseCode.Should().Be(ResponseCodes.UserNotActive);
        }

        [Fact]
        public async Task InactiveUser_CannotLogin()
        {
            var user = GivenUser(StrongHash);
            user.ChangeStatus(StatusType.NotAvailable);

            var result = await CreateHandler().Handle(Login(), CancellationToken.None);

            result.ResponseCode.Should().Be(ResponseCodes.UserNotActive);
        }

        [Fact]
        public async Task LegacyHash_IsUpgradedToPbkdf2_OnSuccessfulLogin()
        {
            var legacy = Convert.ToBase64String(SHA256.HashData(Encoding.UTF8.GetBytes(Password + "PasswordSaltSecretKey")));
            var user = GivenUser(legacy);

            var result = await CreateHandler().Handle(Login(), CancellationToken.None);

            result.IsSuccess.Should().BeTrue();
            user.PasswordHash.Should().StartWith("PBKDF2$");
            user.LastPasswordChangeDate.Should().BeNull("hash yükseltmesi şifre değişikliği sayılmaz");
        }
    }
}
