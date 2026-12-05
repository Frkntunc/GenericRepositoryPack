using ApplicationService.Features.Commands.CommandRequests.Auth;
using ApplicationService.Services;
using ApplicationService.Services.Common;
using MediatR;
using Microsoft.Extensions.Logging;
using Shared.Constants;
using Shared.DTOs.Common;

namespace ApplicationService.Features.Commands.CommandHandlers.Auth
{
    public class LogoutCommandHandler : IRequestHandler<LogoutCommand, ServiceResponse<bool>>
    {
        private readonly ILogger<LogoutCommandHandler> _logger;
        private readonly RefreshTokenService _refreshTokenService;
        private readonly IUserPermissionService _permissionService;

        public LogoutCommandHandler(
            ILogger<LogoutCommandHandler> logger,
            RefreshTokenService refreshTokenService,
            IUserPermissionService permissionService)
        {
            _logger = logger;
            _refreshTokenService = refreshTokenService;
            _permissionService = permissionService;
        }

        public async Task<ServiceResponse<bool>> Handle(LogoutCommand request, CancellationToken cancellationToken)
        {
            await _refreshTokenService.RevokeAllTokensByUserId(request.UserId, cancellationToken);

            if (long.TryParse(request.UserId, out var userId))
            {
                await _permissionService.InvalidateAsync(userId, cancellationToken);
            }

            _logger.LogInformation("Kullanıcı çıkış yaptı. UserId: {UserId}", request.UserId);

            return ServiceResponse<bool>.Success(true, ResponseCodes.Success);
        }
    }
}
