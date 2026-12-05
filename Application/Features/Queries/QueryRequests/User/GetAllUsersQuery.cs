using MediatR;
using Shared.DTOs.Common;
using Shared.DTOs.User;

namespace ApplicationService.Features.Queries.QueryRequests.User
{
    /// <summary>
    /// Sayfalı kullanıcı listesi. Tüm tabloyu tek seferde çekip cache'lemek büyük veri setlerinde
    /// bellek/ağ maliyeti doğurduğundan liste her zaman sayfalı döner.
    /// </summary>
    public class GetAllUsersQuery : IRequest<ServiceResponse<PagedResult<UserDto>>>
    {
        public const int DefaultPageSize = 20;
        public const int MaxPageSize = 100;

        public GetAllUsersQuery(int page = 1, int pageSize = DefaultPageSize)
        {
            Page = page;
            PageSize = pageSize;
        }

        public int Page { get; }
        public int PageSize { get; }
    }
}
