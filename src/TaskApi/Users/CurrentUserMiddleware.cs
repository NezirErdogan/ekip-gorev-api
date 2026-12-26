using TaskApi.Data;
using TaskApi.Errors;

namespace TaskApi.Users;

public class CurrentUserMiddleware(RequestDelegate next)
{
    public const string HeaderName = "X-User-Id";

    public async Task InvokeAsync(HttpContext context, AppDbContext db, CurrentUser currentUser)
    {
        if (!int.TryParse(context.Request.Headers[HeaderName], out var userId))
        {
            throw new ApiException(ErrorKind.Unauthenticated, "user_required",
                $"Send the id of the user making the request in the {HeaderName} header.");
        }

        currentUser.User = await db.Users.FindAsync(userId)
            ?? throw new ApiException(ErrorKind.Unauthenticated, "unknown_user", $"There is no user {userId}.");

        await next(context);
    }
}
