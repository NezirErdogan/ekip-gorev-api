using TaskApi.Errors;

namespace TaskApi.Domain;

public enum WorkStatus
{
    Todo,
    InProgress,
    Done
}

public enum Priority
{
    Low,
    Medium,
    High
}

public class TaskItem
{
    public const int MaxTitleLength = 200;

    public TaskItem(string title, int assigneeId, Priority priority, DateOnly dueDate)
    {
        Title = ValidTitle(title);
        AssigneeId = assigneeId;
        Priority = priority;
        DueDate = dueDate;
    }

    public int Id { get; private set; }
    public string Title { get; private set; }
    public int AssigneeId { get; private set; }
    public User? Assignee { get; private set; }
    public Priority Priority { get; private set; }
    public DateOnly DueDate { get; private set; }
    public WorkStatus Status { get; private set; } = WorkStatus.Todo;
    public DateTimeOffset? StartedAt { get; private set; }
    public DateTimeOffset? CompletedAt { get; private set; }
    public List<Subtask> Subtasks { get; } = [];
    public List<StatusChange> StatusChanges { get; } = [];

    public void Update(string title, int assigneeId, Priority priority, DateOnly dueDate)
    {
        Title = ValidTitle(title);
        AssigneeId = assigneeId;
        Priority = priority;
        DueDate = dueDate;
    }

    public void MoveTo(WorkStatus target, User actor, DateTimeOffset now)
    {
        if (actor.Id != AssigneeId && actor.Role != Role.Manager)
        {
            throw new ApiException(ErrorKind.Forbidden, "not_allowed_to_move",
                "Only the assignee or a manager can change the status of this task.");
        }

        if (target != Status + 1)
        {
            throw new ApiException(ErrorKind.Conflict, "invalid_status_change",
                "A task moves one step at a time, from To Do to In Progress to Done, and never back.");
        }

        var openSubtasks = Subtasks.Count(subtask => !subtask.IsDone);
        if (target == WorkStatus.Done && openSubtasks > 0)
        {
            throw new ApiException(ErrorKind.Conflict, "open_subtasks",
                $"The task cannot be Done: {openSubtasks} of {Subtasks.Count} subtasks are not done.");
        }

        StatusChanges.Add(new StatusChange
        {
            From = Status,
            To = target,
            ChangedById = actor.Id,
            ChangedAt = now
        });
        Status = target;

        if (target == WorkStatus.InProgress) StartedAt = now;
        if (target == WorkStatus.Done) CompletedAt = now;
    }

    public Subtask AddSubtask(string title)
    {
        EnsureNotDone();
        var subtask = new Subtask(ValidTitle(title));
        Subtasks.Add(subtask);
        return subtask;
    }

    public void SetSubtaskDone(int subtaskId, bool isDone)
    {
        EnsureNotDone();
        var subtask = Subtasks.Find(subtask => subtask.Id == subtaskId)
            ?? throw new ApiException(ErrorKind.NotFound, "subtask_not_found",
                $"Task {Id} has no subtask {subtaskId}.");
        subtask.IsDone = isDone;
    }

    // An open subtask on a Done task would break the rule that MoveTo enforces.
    private void EnsureNotDone()
    {
        if (Status == WorkStatus.Done)
        {
            throw new ApiException(ErrorKind.Conflict, "task_already_done",
                "The subtasks of a Done task cannot be changed.");
        }
    }

    private static string ValidTitle(string title)
    {
        var trimmed = title.Trim();
        if (trimmed.Length is 0 or > MaxTitleLength)
        {
            throw new ApiException(ErrorKind.Invalid, "invalid_title",
                $"The title must have between 1 and {MaxTitleLength} characters.");
        }

        return trimmed;
    }
}
