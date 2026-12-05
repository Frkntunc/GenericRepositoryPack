using ApplicationService.Features.Commands.CommandRequests.Users;
using ApplicationService.Features.Commands.CommandValidators.Users;
using ApplicationService.Features.Common;
using ApplicationService.Features.Common.Application.Common.Behaviors;
using ApplicationService.Services.Common;
using FluentAssertions;
using FluentValidation;
using MediatR;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using Shared.Constants;
using Shared.DTOs.Common;
using Shared.Exceptions;
using AppValidationException = Shared.Exceptions.ValidationException;

namespace UnitTest.Application.Common
{
    public class ValidationBehaviorTests
    {
        private static ValidationBehavior<CreateUserCommand, ServiceResponse> CreateBehavior() =>
            new(new IValidator<CreateUserCommand>[] { new CreateUserCommandValidator() });

        [Fact]
        public async Task InvalidRequest_ThrowsAppValidationException_WithFieldErrors_AndSkipsHandler()
        {
            var handlerCalled = false;
            var command = new CreateUserCommand("not-an-email", "", "Lovelace", "123");

            var act = () => CreateBehavior().Handle(command, () =>
            {
                handlerCalled = true;
                return Task.FromResult(ServiceResponse.Success(ResponseCodes.Success));
            }, CancellationToken.None);

            var ex = (await act.Should().ThrowAsync<AppValidationException>()).Which;
            ex.ResponseCode.Should().Be(ResponseCodes.ValidationError);
            ex.Errors.Should().Contain(e => e.StartsWith("Email:"));
            ex.Errors.Should().Contain(e => e.StartsWith("FirstName:"));
            ex.Errors.Should().Contain(e => e.StartsWith("Password:"));
            handlerCalled.Should().BeFalse();
        }

        [Fact]
        public async Task ValidRequest_CallsHandler()
        {
            var command = new CreateUserCommand("ada@example.com", "Ada", "Lovelace", "Passw0rd!");

            var result = await CreateBehavior().Handle(command,
                () => Task.FromResult(ServiceResponse.Success(ResponseCodes.Success)), CancellationToken.None);

            result.IsSuccess.Should().BeTrue();
        }
    }

    public class RetryAndDeadLetterBehaviorTests
    {
        private readonly Mock<IDeadLetterService> _deadLetter = new();

        private RetryAndDeadLetterBehavior<CreateUserCommand, ServiceResponse> CreateBehavior() =>
            new(NullLogger<RetryAndDeadLetterBehavior<CreateUserCommand, ServiceResponse>>.Instance, _deadLetter.Object);

        private static CreateUserCommand Command => new("ada@example.com", "Ada", "Lovelace", "Passw0rd!");

        [Theory]
        [MemberData(nameof(NonTransientExceptions))]
        public async Task NonTransientException_IsNotRetried_AndNotSentToDeadLetter(Exception exception)
        {
            var calls = 0;

            var act = () => CreateBehavior().Handle(Command, () =>
            {
                calls++;
                throw exception;
            }, CancellationToken.None);

            await act.Should().ThrowAsync<Exception>();
            calls.Should().Be(1);
            _deadLetter.Verify(d => d.SendAsync(It.IsAny<CreateUserCommand>(), It.IsAny<Exception>(), It.IsAny<CancellationToken>()), Times.Never);
        }

        public static IEnumerable<object[]> NonTransientExceptions() => new[]
        {
            new object[] { new AppValidationException(ResponseCodes.ValidationError) },
            new object[] { new BusinessException(ResponseCodes.EmailAlreadyExists) },
            new object[] { new FluentValidation.ValidationException("invalid") },
            new object[] { new OperationCanceledException() },
        };

        [Fact]
        public async Task TransientException_IsRetried_UntilSuccess()
        {
            var calls = 0;

            var result = await CreateBehavior().Handle(Command, () =>
            {
                calls++;
                if (calls == 1)
                    throw new TimeoutException("transient");
                return Task.FromResult(ServiceResponse.Success(ResponseCodes.Success));
            }, CancellationToken.None);

            result.IsSuccess.Should().BeTrue();
            calls.Should().Be(2);
        }
    }
}
