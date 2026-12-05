using ApplicationService.Features.Commands.CommandRequests.Users;
using ApplicationService.Repositories;
using ApplicationService.SharedKernel.Auth.Common;
using Domain.Entities;
using MassTransit;
using MediatR;
using Shared.Constants;
using Shared.DTOs.Common;
using Shared.Events;
using Shared.Static;

namespace ApplicationService.Features.Commands.CommandHandlers.Users
{
    public class CreateUserCommandHandler : IRequestHandler<CreateUserCommand, ServiceResponse>
    {
        private readonly IUserRepository _userRepository;
        private readonly IPasswordHasher _passwordHasher;
        private readonly IPublishEndpoint _publishEndpoint;

        public CreateUserCommandHandler(IUserRepository userRepository, IPasswordHasher passwordHasher, IPublishEndpoint publishEndpoint)
        {
            _userRepository = userRepository;
            _passwordHasher = passwordHasher;
            _publishEndpoint = publishEndpoint;
        }

        public async Task<ServiceResponse> Handle(CreateUserCommand request, CancellationToken cancellationToken)
        {
            // Tekil e-posta kontrolü (DB tarafında ayrıca unique index ile korunur).
            if (await _userRepository.ExistsByEmailAsync(request.Email, cancellationToken))
            {
                return ServiceResponse.Fail(ResponseCodes.EmailAlreadyExists);
            }

            var user = User.Create(
                request.Email,
                request.FirstName,
                request.LastName,
                _passwordHasher.HashPassword(request.Password)
            );

            // Transactional outbox sayesinde Publish broker'a gitmez; mesaj aynı DbContext'e (OutboxMessage) eklenir
            // ve UnitOfWork.SaveChangesAsync ile kullanıcıyla birlikte atomik commit edilir. Kullanıcı kaydı başarısız
            // olursa cache invalidation mesajı da gönderilmez. Komut [EnableRetryAndDlq] ile işaretli olduğundan
            // kullanıcı change tracker'a en son eklenir; retry'da mükerrer kullanıcı oluşmaz.
            await _publishEndpoint.Publish(new CacheInvalidatedEvent(CacheKeys.GetAllUsers), cancellationToken);
            await _userRepository.AddAsync(user, cancellationToken);

            return ServiceResponse.Success(ResponseCodes.Success);
        }
    }
}
