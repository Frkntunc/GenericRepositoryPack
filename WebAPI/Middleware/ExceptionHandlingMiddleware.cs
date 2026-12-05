using Shared.Constants;
using Shared.Contracts;
using Shared.Exceptions;
using Shared.Helpers;

namespace WebAPI.Middleware;

public class ExceptionHandlingMiddleware
{
    private readonly RequestDelegate _next;
    private readonly ILogger<ExceptionHandlingMiddleware> _logger;

    public ExceptionHandlingMiddleware(
        RequestDelegate next,
        ILogger<ExceptionHandlingMiddleware> logger)
    {
        _next = next;
        _logger = logger;
    }

    public async Task InvokeAsync(HttpContext context)
    {
        try
        {
            await _next(context);
        }
        catch (Exception ex)
        {
            await HandleExceptionAsync(context, ex);
        }
    }

    private async Task HandleExceptionAsync(HttpContext context, Exception ex)
    {
        var responseCode = ResponseCodes.UnexpectedError;
        var errors = new List<string>();

        if (ex is BaseAppException bex)
        {
            responseCode = bex.ResponseCode;
        }

        if (ex is ValidationException vex)
        {
            errors.AddRange(vex.Errors);
        }

        var httpStatus = ResponseCodeMapper.GetHttpStatus(responseCode);
        var message = MessageResolver.GetResponseMessage(responseCode);

        // İş/doğrulama hataları beklenen durumlardır; sadece sunucu hataları Error seviyesinde loglanır.
        if (httpStatus >= 500)
        {
            _logger.LogError(ex, "GlobalException. ResponseCode: {ResponseCode}, LocalizedMessage: {LocalizedMessage}",
                responseCode, message);
        }
        else
        {
            _logger.LogWarning("Handled application exception. ResponseCode: {ResponseCode}, Errors: {Errors}",
                responseCode, errors);
        }

        if (context.Response.HasStarted)
        {
            // Yanıt gövdesi yazılmaya başladıysa durum kodu artık değiştirilemez.
            return;
        }

        var apiResponse = new ApiResponse
        {
            Success = false,
            Status = httpStatus,
            Message = message,
            ResponseCode = responseCode,
            Errors = errors
        };

        context.Response.ContentType = "application/json";
        context.Response.StatusCode = httpStatus;
        await context.Response.WriteAsJsonAsync(apiResponse);
    }
}