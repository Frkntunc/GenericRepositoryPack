using ApplicationService.Features.Commands.CommandRequests.Users;
using FluentValidation;
using Shared.Constants;

namespace ApplicationService.Features.Commands.CommandValidators.Users
{
    public class CreateUserCommandValidator : AbstractValidator<CreateUserCommand>
    {
        public const int PasswordMinLength = 8;

        public CreateUserCommandValidator()
        {
            RuleFor(u => u.FirstName)
                .NotEmpty()
                .WithErrorCode(ResponseCodes.FirstNameRequired);

            RuleFor(u => u.LastName)
                .NotEmpty()
                .WithErrorCode(ResponseCodes.LastNameRequired);

            RuleFor(u => u.Email)
                .NotEmpty()
                .WithErrorCode(ResponseCodes.EmailCannotBeEmpty)
                .EmailAddress()
                .WithErrorCode(ResponseCodes.EnterValidEmail);

            RuleFor(u => u.Password)
                .NotEmpty()
                .WithErrorCode(ResponseCodes.PasswordRequired)
                .MinimumLength(PasswordMinLength)
                .WithErrorCode(ResponseCodes.PasswordTooShort);
        }
    }
}
