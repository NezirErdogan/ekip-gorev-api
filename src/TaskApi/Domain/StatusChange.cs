namespace TaskApi.Domain;

public class StatusChange
{
    public int Id { get; private set; }
    public int TaskItemId { get; private set; }
    public required WorkStatus From { get; init; }
    public required WorkStatus To { get; init; }
    public required int ChangedById { get; init; }
    public User? ChangedBy { get; private set; }
    public required DateTimeOffset ChangedAt { get; init; }
}
