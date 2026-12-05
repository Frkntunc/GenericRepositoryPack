using ApplicationService.Features.Commands.CommandRequests.Auth;
using ApplicationService.Repositories;
using ApplicationService.Services;
using ApplicationService.Services.Common;
using ApplicationService.SharedKernel.Auth;
using ApplicationService.SharedKernel.Auth.Common;
using MediatR;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Shared.Constants;
using Shared.DTOs.Auth;
using Shared.DTOs.Common;
using Shared.Options;

namespace ApplicationService.Features.Commands.CommandHandlers.Auth
{
    public class LoginCommandHandler : IRequestHandler<LoginCommand, ServiceResponse<LoginResponse>>
    {
        // Kullanıcı bulunamadığında da hash doğrulaması yapılarak yanıt süresinden e-posta
        // varlığının anlaşılması (user enumeration) zorlaştırılır.
        private static readonly Lazy<string> DummyHash = new(() => new PasswordHasher().HashPassword(Guid.NewGuid().ToString()));

        private readonly ILogger<LoginCommandHandler> _logger;
        private readonly IPasswordHasher _passwordHasher;
        private readonly IUserRepository _userRepository;
        private readonly JwtTokenService _tokenService;
        private readonly RefreshTokenService _refreshTokenService;
        private readonly IUserPermissionService _permissionService;
        private readonly LockoutOptions _lockoutOptions;
        private readonly TimeProvider _timeProvider;

        public LoginCommandHandler(
            ILogger<LoginCommandHandler> logger,
            IPasswordHasher passwordHasher,
            IUserRepository userRepository,
            JwtTokenService tokenService,
            RefreshTokenService refreshTokenService,
            IUserPermissionService permissionService,
            IOptions<LockoutOptions> lockoutOptions,
            TimeProvider? timeProvider = null)
        {
            _logger = logger;
            _passwordHasher = passwordHasher;
            _userRepository = userRepository;
            _tokenService = tokenService;
            _refreshTokenService = refreshTokenService;
            _permissionService = permissionService;
            _lockoutOptions = lockoutOptions.Value;
            _timeProvider = timeProvider ?? TimeProvider.System;
        }

        public async Task<ServiceResponse<LoginResponse>> Handle(LoginCommand request, CancellationToken cancellationToken)
        {
            var now = _timeProvider.GetUtcNow().UtcDateTime;
            var user = await _userRepository.GetByEmailAsync(request.Email, cancellationToken);

            if (user == null)
            {
                _passwordHasher.VerifyPassword(DummyHash.Value, request.Password);
                _logger.LogWarning("Login failed: unknown email. Ip: {IpAddress}", request.IpAddress);
                return ServiceResponse<LoginResponse>.Fail(ResponseCodes.EmailOrPasswordWrong);
            }

            // Kilitli hesapta şifre hiç denenmez; kaba kuvvet denemeleri kilit süresince boşa çıkar.
            if (user.IsLockedOut(now))
            {
                _logger.LogWarning("Login rejected: account locked out. UserId: {UserId}", user.Id);
                return ServiceResponse<LoginResponse>.Fail(ResponseCodes.UserLockedOut);
            }

            var verification = _passwordHasher.VerifyPassword(user.PasswordHash, request.Password);

            if (verification == PasswordVerification.Failed)
            {
                // Değişiklik takip edilen entity üzerinde yapılır; UoW filtresi isteğin sonunda kaydeder.
                var lockedOut = user.RegisterFailedLogin(
                    _lockoutOptions.MaxFailedAccessAttempts,
                    TimeSpan.FromMinutes(_lockoutOptions.LockoutMinutes),
                    now);

                if (lockedOut)
                {
                    _logger.LogWarning("Account locked out after repeated failed logins. UserId: {UserId}", user.Id);
                    return ServiceResponse<LoginResponse>.Fail(ResponseCodes.UserLockedOut);
                }

                _logger.LogWarning("Login failed: wrong password. UserId: {UserId}", user.Id);
                return ServiceResponse<LoginResponse>.Fail(ResponseCodes.EmailOrPasswordWrong);
            }

            // Hesap durumu şifre doğrulandıktan sonra açıklanır (aksi halde e-posta varlığı sızar).
            if (!user.CanSignIn)
            {
                _logger.LogWarning("Login rejected: user is not active or blocked. UserId: {UserId}", user.Id);
                return ServiceResponse<LoginResponse>.Fail(ResponseCodes.UserNotActive);
            }

            if (verification == PasswordVerification.SuccessRehashNeeded)
            {
                // Eski formattaki (SHA256) veya düşük maliyetli hash güncel PBKDF2 hash'e yükseltilir.
                user.UpgradePasswordHash(_passwordHasher.HashPassword(request.Password));
                _logger.LogInformation("Password hash upgraded. UserId: {UserId}", user.Id);
            }

            user.RecordLogin(request.IpAddress);

            var userId = user.Id.ToString();
            var permissions = await _permissionService.CachePermissionsAsync(user, cancellationToken);
            var accessToken = _tokenService.GenerateToken(userId, permissions);
            var refreshToken = await _refreshTokenService.CreateRefreshTokenAsync(userId, cancellationToken);

            return ServiceResponse<LoginResponse>.Success(new LoginResponse
            {
                AccessToken = accessToken,
                RefreshToken = refreshToken.Token
            }, ResponseCodes.Success);
        }
    }
}
