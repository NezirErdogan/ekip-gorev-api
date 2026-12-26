using TaskApi.Domain;

namespace TaskApi.Users;

public class CurrentUser
{
    private User? _user;

    public User User
    {
        get => _user ?? throw new InvalidOperationException("The current user is not set for this request.");
        set => _user = value;
    }
}
