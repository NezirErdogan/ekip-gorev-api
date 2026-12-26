namespace TaskApi.Domain;

public enum Role
{
    Manager,
    Member
}

public class User
{
    public int Id { get; init; }
    public required string Name { get; init; }
    public required Role Role { get; init; }
}
