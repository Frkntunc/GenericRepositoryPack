using ApplicationService.Features.Queries.QueryRequests.User;
using FluentValidation;
using Shared.Constants;

namespace ApplicationService.Features.Queries.QueryValidators.User
{
    public class GetAllUsersQueryValidator : AbstractValidator<GetAllUsersQuery>
    {
        public GetAllUsersQueryValidator()
        {
            RuleFor(q => q.Page)
                .GreaterThanOrEqualTo(1)
                .WithErrorCode(ResponseCodes.InvalidPageNumber);

            RuleFor(q => q.PageSize)
                .InclusiveBetween(1, GetAllUsersQuery.MaxPageSize)
                .WithErrorCode(ResponseCodes.InvalidPageSize);
        }
    }
}
