namespace TaskApi.Domain;

public class Subtask(string title)
{
    public int Id { get; private set; }
    public string Title { get; private set; } = title;
    public bool IsDone { get; set; }
}
