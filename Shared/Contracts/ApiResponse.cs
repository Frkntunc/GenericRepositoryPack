using System;
using System.Collections.Generic;
using System.Linq;
namespace Shared.Contracts
{
    public class ApiResponse
    {
        public ApiResponse()
        {
        }

        public bool Success { get; set; }
        public int Status { get; set; }
        public string Message { get; set; } = string.Empty;
        public string ResponseCode { get; set; } = string.Empty;
        public List<string> Errors { get; set; } = new List<string>();
    }

    public class ApiResponse<T> : ApiResponse
    {
        public T? Data { get; set; }
    }

}
