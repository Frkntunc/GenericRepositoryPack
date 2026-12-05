using ApplicationService.Features.Common;
using ApplicationService.Features.Common.Application.Common.Behaviors;
using MediatR;
using Shared.DTOs.Common;

namespace ApplicationService.Features.Commands.CommandRequests.Users
{
    [EnableRetryAndDlq]
    public class CreateUserCommand : Command, IRequest<ServiceResponse>
    {
        public string Email { get; }
        public string FirstName { get; }
        public string LastName { get; }
        public string Password { get; }

        public CreateUserCommand(string email, string firstName, string lastName, string password)
        {
            Email = email;
            FirstName = firstName;
            LastName = lastName;
            Password = password;
        }
    }

}
