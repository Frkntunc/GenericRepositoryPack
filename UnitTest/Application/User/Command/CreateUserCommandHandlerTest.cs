using ApplicationService.Features.Commands.CommandHandlers.Users;
using ApplicationService.Features.Commands.CommandRequests.Users;
using ApplicationService.SharedKernel.Auth.Common;
using FluentAssertions;
using MassTransit;
using Moq;
using Shared.Constants;
using Shared.Events;
using UnitTest.Mocks;
using UserEntity = Domain.Entities.User;

namespace UnitTest.Application.User.Command
{
    public class CreateUserCommandHandlerTest
    {
        private readonly List<UserEntity> _users;
        private readonly Mock<ApplicationService.Repositories.IUserRepository> _userRepository;
        private readonly Mock<IPasswordHasher> _hashService;
        private readonly Mock<IPublishEndpoint> _publishEndpoint;
        private readonly CreateUserCommandHandler _handler;

        public CreateUserCommandHandlerTest()
        {
            _users = new List<UserEntity> { UserEntity.Create(MockUserRepository.ExistingEmail, "Deneme", "Deneme", "hash") };
            _userRepository = MockUserRepository.GetUserRepository(_users);
            _hashService = new Mock<IPasswordHasher>();
            _hashService.Setup(h => h.HashPassword(It.IsAny<string>())).Returns((string s) => "hashed:" + s);
            _publishEndpoint = new Mock<IPublishEndpoint>();
            _handler = new CreateUserCommandHandler(_userRepository.Object, _hashService.Object, _publishEndpoint.Object);
        }

        [Fact]
        public async Task CreateUser_WithNewEmail_AddsUserWithHashedPassword()
        {
            var command = new CreateUserCommand("example@example.com", "Ada", "Lovelace", "Passw0rd!");

            var result = await _handler.Handle(command, CancellationToken.None);

            result.IsSuccess.Should().BeTrue();
            result.ResponseCode.Should().Be(ResponseCodes.Success);

            var created = _users.Single(u => u.Email == "example@example.com");
            created.PasswordHash.Should().Be("hashed:Passw0rd!");
            created.PasswordHash.Should().NotBe("Passw0rd!");

            _publishEndpoint.Verify(p => p.Publish(It.IsAny<CacheInvalidatedEvent>(), It.IsAny<CancellationToken>()), Times.Once);
        }

        [Fact]
        public async Task CreateUser_WithExistingEmail_ReturnsEmailAlreadyExists_AndDoesNotAdd()
        {
            var command = new CreateUserCommand(MockUserRepository.ExistingEmail, "Ada", "Lovelace", "Passw0rd!");

            var result = await _handler.Handle(command, CancellationToken.None);

            result.IsSuccess.Should().BeFalse();
            result.ResponseCode.Should().Be(ResponseCodes.EmailAlreadyExists);
            _userRepository.Verify(r => r.AddAsync(It.IsAny<UserEntity>(), It.IsAny<CancellationToken>()), Times.Never);
            _publishEndpoint.Verify(p => p.Publish(It.IsAny<CacheInvalidatedEvent>(), It.IsAny<CancellationToken>()), Times.Never);
        }

        [Fact]
        public async Task CreateUser_WhenPublishFails_DoesNotTrackUser_SoRetryCannotInsertDuplicates()
        {
            _publishEndpoint
                .Setup(p => p.Publish(It.IsAny<CacheInvalidatedEvent>(), It.IsAny<CancellationToken>()))
                .ThrowsAsync(new InvalidOperationException("broker down"));

            var command = new CreateUserCommand("example@example.com", "Ada", "Lovelace", "Passw0rd!");

            var act = () => _handler.Handle(command, CancellationToken.None);

            await act.Should().ThrowAsync<InvalidOperationException>();
            _userRepository.Verify(r => r.AddAsync(It.IsAny<UserEntity>(), It.IsAny<CancellationToken>()), Times.Never);
        }
    }
}
