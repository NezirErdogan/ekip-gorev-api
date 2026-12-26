using TaskApi.Domain;
using TaskApi.Errors;

namespace TaskApi.Tests;

public class TaskItemTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 26, 12, 0, 0, TimeSpan.Zero);
    private static readonly User Manager = new() { Id = 1, Name = "Ayşe", Role = Role.Manager };
    private static readonly User Assignee = new() { Id = 2, Name = "Mehmet", Role = Role.Member };
    private static readonly User OtherMember = new() { Id = 3, Name = "Zeynep", Role = Role.Member };

    private readonly TaskItem _task = new("Write the report", Assignee.Id, Priority.Medium, new DateOnly(2027, 1, 5));

    [Fact]
    public void Moves_one_step_at_a_time_and_records_each_change()
    {
        _task.MoveTo(WorkStatus.InProgress, Assignee, Now);
        _task.MoveTo(WorkStatus.Done, Manager, Now.AddHours(3));

        Assert.Equal(Now, _task.StartedAt);
        Assert.Equal(Now.AddHours(3), _task.CompletedAt);
        Assert.Collection(_task.StatusChanges,
            first => Assert.Equal((WorkStatus.Todo, WorkStatus.InProgress, Assignee.Id), (first.From, first.To, first.ChangedById)),
            second => Assert.Equal((WorkStatus.InProgress, WorkStatus.Done, Manager.Id), (second.From, second.To, second.ChangedById)));
    }

    [Fact]
    public void Cannot_skip_a_step()
    {
        AssertRejected("invalid_status_change", () => _task.MoveTo(WorkStatus.Done, Assignee, Now));
        Assert.Empty(_task.StatusChanges);
    }

    [Fact]
    public void Cannot_move_back()
    {
        _task.MoveTo(WorkStatus.InProgress, Assignee, Now);

        AssertRejected("invalid_status_change", () => _task.MoveTo(WorkStatus.Todo, Assignee, Now));
    }

    [Fact]
    public void Cannot_be_done_with_an_open_subtask()
    {
        _task.AddSubtask("Draft").IsDone = true;
        var review = _task.AddSubtask("Review");
        _task.MoveTo(WorkStatus.InProgress, Assignee, Now);

        AssertRejected("open_subtasks", () => _task.MoveTo(WorkStatus.Done, Assignee, Now));

        review.IsDone = true;
        _task.MoveTo(WorkStatus.Done, Assignee, Now);
        Assert.Equal(WorkStatus.Done, _task.Status);
    }

    [Fact]
    public void Only_the_assignee_or_a_manager_can_move_it()
    {
        AssertRejected("not_allowed_to_move", () => _task.MoveTo(WorkStatus.InProgress, OtherMember, Now));

        _task.MoveTo(WorkStatus.InProgress, Manager, Now);
        Assert.Equal(WorkStatus.InProgress, _task.Status);
    }

    [Fact]
    public void Subtasks_are_locked_once_the_task_is_done()
    {
        _task.MoveTo(WorkStatus.InProgress, Assignee, Now);
        _task.MoveTo(WorkStatus.Done, Assignee, Now);

        AssertRejected("task_already_done", () => _task.AddSubtask("Forgotten step"));
    }

    private static void AssertRejected(string code, Action action)
    {
        Assert.Equal(code, Assert.Throws<ApiException>(action).Code);
    }
}
