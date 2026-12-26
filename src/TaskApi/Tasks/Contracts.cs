using TaskApi.Domain;
using TaskApi.Users;

namespace TaskApi.Tasks;

public record SaveTaskRequest(string Title, int AssigneeId, Priority Priority, DateOnly DueDate);

public record MoveTaskRequest(WorkStatus Status);

public record AddSubtaskRequest(string Title);

public record UpdateSubtaskRequest(bool IsDone);

public record SubtaskResponse(int Id, string Title, bool IsDone);

public record TaskResponse(
    int Id,
    string Title,
    UserResponse Assignee,
    Priority Priority,
    DateOnly DueDate,
    WorkStatus Status,
    IReadOnlyList<SubtaskResponse> Subtasks)
{
    public static TaskResponse From(TaskItem task) => new(
        task.Id,
        task.Title,
        UserResponse.From(task.Assignee!),
        task.Priority,
        task.DueDate,
        task.Status,
        [.. task.Subtasks.OrderBy(s => s.Id).Select(s => new SubtaskResponse(s.Id, s.Title, s.IsDone))]);
}

public record StatusChangeResponse(WorkStatus From, WorkStatus To, UserResponse ChangedBy, DateTimeOffset ChangedAt);

public record Page<T>(IReadOnlyList<T> Items, int PageNumber, int PageSize, int TotalCount);
