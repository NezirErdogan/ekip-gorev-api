using Microsoft.AspNetCore.Diagnostics;

namespace TaskApi.Errors;

public class ErrorHandler(IProblemDetailsService problemDetails) : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(
        HttpContext context, Exception exception, CancellationToken cancellationToken)
    {
        (int Status, string Code, string Detail)? error = exception switch
        {
            ApiException e => (StatusOf(e.Kind), e.Code, e.Message),
            BadHttpRequestException e => (e.StatusCode, "invalid_request", (e.InnerException ?? e).Message),
            _ => null
        };
        if (error is not { } known) return false;

        context.Response.StatusCode = known.Status;
        return await problemDetails.TryWriteAsync(new ProblemDetailsContext
        {
            HttpContext = context,
            ProblemDetails =
            {
                Status = known.Status,
                Detail = known.Detail,
                Extensions = { ["code"] = known.Code }
            }
        });
    }

    private static int StatusOf(ErrorKind kind) => kind switch
    {
        ErrorKind.Invalid => StatusCodes.Status400BadRequest,
        ErrorKind.Unauthenticated => StatusCodes.Status401Unauthorized,
        ErrorKind.Forbidden => StatusCodes.Status403Forbidden,
        ErrorKind.NotFound => StatusCodes.Status404NotFound,
        ErrorKind.Conflict => StatusCodes.Status409Conflict,
        _ => StatusCodes.Status500InternalServerError
    };
}
