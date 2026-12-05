using ApplicationService.Features.Commands.CommandRequests.Users;
using ApplicationService.Features.Queries.QueryRequests.User;
using MediatR;
using Microsoft.AspNetCore.Mvc;
using Shared.Static;
using WebAPI.CustomAttribute;
using WebAPI.Middleware;

namespace WebAPI.Controllers;

[ApiController]
[Route("api/[controller]")]
public class UserController : BaseController
{
    private readonly IMediator _mediator;

    public UserController(IMediator mediator)
    {
        _mediator = mediator;
    }

    [HttpGet]
    [HasPermission(Permissions.GetUsers)]
    public async Task<IActionResult> Get(
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = GetAllUsersQuery.DefaultPageSize,
        CancellationToken cancellationToken = default)
    {
        var users = await _mediator.Send(new GetAllUsersQuery(page, pageSize), cancellationToken);

        return CheckResponse(users);
    }

    [HasPermission(Permissions.GetUser)]
    [HttpGet("{id:long}")]
    public async Task<IActionResult> GetUser([FromRoute] long id, CancellationToken cancellationToken)
    {
        var user = await _mediator.Send(new GetUserByIdQuery(id), cancellationToken);

        return CheckResponse(user);
    }

    [HasPermission(Permissions.CreateUser)]
    [HttpPost]
    //[Idempotent(60)] // Create butonuna art arda basıldığında tek bir kullanıcı oluşturulsun (Idempotency-Key) / 1 dk cache
    public async Task<IActionResult> Create([FromBody] CreateUserCommand command, CancellationToken cancellationToken)
    {
        var result = await _mediator.Send(command, cancellationToken);

        return CheckResponse(result);
    }
}
