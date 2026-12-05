using ApplicationService.Features.Commands.CommandRequests.Auth;
using ApplicationService.Repositories;
using ApplicationService.Services;
using ApplicationService.Services.Common;
using ApplicationService.SharedKernel.Auth;
using MediatR;
using Microsoft.Extensions.Logging;
using Shared.Constants;
using Shared.DTOs.Auth;
using Shared.DTOs.Common;

namespace ApplicationService.Features.Commands.CommandHandlers.Auth
{
    public class RefreshTokenCommandHandler : IRequestHandler<RefreshTokenCommand, ServiceResponse<RefreshTokenResponse>>
    {
        private readonly ILogger<RefreshTokenCommandHandler> _logger;
        private readonly RefreshTokenService _refreshTokenService;
        private readonly JwtTokenService _tokenService;
        private readonly IUserRepository _userRepository;
        private readonly IUserPermissionService _permissionService;

        public RefreshTokenCommandHandler(
            ILogger<RefreshTokenCommandHandler> logger,
            RefreshTokenService refreshTokenService,
            JwtTokenService tokenService,
            IUserRepository userRepository,
            IUserPermissionService permissionService)
        {
            _logger = logger;
            _refreshTokenService = refreshTokenService;
            _tokenService = tokenService;
            _userRepository = userRepository;
            _permissionService = permissionService;
        }

        public async Task<ServiceResponse<RefreshTokenResponse>> Handle(RefreshTokenCommand request, CancellationToken cancellationToken)
        {
            var lookup = await _refreshTokenService.ValidateAsync(request.RefreshToken, cancellationToken);

            if (lookup.Status != RefreshTokenLookupStatus.Valid)
            {
                // ReuseDetected durumunda servis kullanıcının tüm oturumlarını zaten iptal etti.
                _logger.LogWarning("Refresh rejected. Status: {Status}", lookup.Status);
                return ServiceResponse<RefreshTokenResponse>.Fail(ResponseCodes.InvalidRefreshToken);
            }

            var userId = lookup.UserId!;

            // Engellenmiş/pasif kullanıcı mevcut refresh token'ıyla oturumunu uzatamamalı.
            var user = long.TryParse(userId, out var id)
                ? await _userRepository.GetByIdWithRolesAsync(id, cancellationToken)
                : null;

            if (user is null || !user.CanSignIn)
            {
                await _refreshTokenService.RevokeAllTokensByUserId(userId, cancellationToken);
                _logger.LogWarning("Refresh rejected: user missing, inactive or blocked. UserId: {UserId}", userId);
                return ServiceResponse<RefreshTokenResponse>.Fail(ResponseCodes.InvalidRefreshToken);
            }

            var rotatedToken = await _refreshTokenService.RotateRefreshTokenAsync(request.RefreshToken, userId, cancellationToken);

            if (rotatedToken is null)
            {
                // Token bu arada başka bir istekle kullanıldı (eşzamanlı refresh).
                _logger.LogWarning("Refresh token could not be rotated (already consumed). UserId: {UserId}", userId);
                return ServiceResponse<RefreshTokenResponse>.Fail(ResponseCodes.InvalidRefreshToken);
            }

            // Rol/izin değişiklikleri en geç bir sonraki refresh'te yansır.
            var permissions = await _permissionService.CachePermissionsAsync(user, cancellationToken);
            var accessToken = _tokenService.GenerateToken(userId, permissions);

            return ServiceResponse<RefreshTokenResponse>.Success(new RefreshTokenResponse
            {
                AccessToken = accessToken,
                RefreshToken = rotatedToken.Token
            }, ResponseCodes.Success);
        }
    }
}
