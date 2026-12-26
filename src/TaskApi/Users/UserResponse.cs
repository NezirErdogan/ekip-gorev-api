using TaskApi.Domain;

namespace TaskApi.Users;

public record UserResponse(int Id, string Name, Role Role)
{
    public static UserResponse From(User user) => new(user.Id, user.Name, user.Role);
}
