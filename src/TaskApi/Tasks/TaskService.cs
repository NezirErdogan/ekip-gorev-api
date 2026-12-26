using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using TaskApi.Data;
using TaskApi.Domain;
using TaskApi.Errors;
using TaskApi.Users;

namespace TaskApi.Tasks;

public class TaskService(AppDbContext db, CurrentUser currentUser, Clock clock)
{
    public const int ActiveTaskLimit = 3;

    public async Task<Page<TaskResponse>> ListAsync(WorkStatus? status, int? assigneeId, int page, int pageSize)
    {
        var query = db.Tasks.AsNoTracking();
        if (status is not null) query = query.Where(task => task.Status == status);
        if (assigneeId is not null) query = query.Where(task => task.AssigneeId == assigneeId);

        var totalCount = await query.CountAsync();
        var tasks = await query
            .Include(task => task.Assignee)
            .Include(task => task.Subtasks)
            .OrderBy(task => task.DueDate).ThenBy(task => task.Id)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync();

        return new Page<TaskResponse>([.. tasks.Select(TaskResponse.From)], page, pageSize, totalCount);
    }

    public async Task<TaskResponse> GetAsync(int id)
    {
        var task = await db.Tasks.AsNoTracking()
            .Include(task => task.Assignee)
            .Include(task => task.Subtasks)
            .FirstOrDefaultAsync(task => task.Id == id);

        return TaskResponse.From(task ?? throw TaskNotFound(id));
    }

    public async Task<IReadOnlyList<StatusChangeResponse>> GetStatusHistoryAsync(int id)
    {
        if (!await db.Tasks.AnyAsync(task => task.Id == id)) throw TaskNotFound(id);

        var changes = await db.StatusChanges.AsNoTracking()
            .Include(change => change.ChangedBy)
            .Where(change => change.TaskItemId == id)
            .OrderBy(change => change.Id)
            .ToListAsync();

        return [.. changes.Select(change => new StatusChangeResponse(
            change.From, change.To, UserResponse.From(change.ChangedBy!), change.ChangedAt))];
    }

    public async Task<TaskResponse> CreateAsync(SaveTaskRequest request)
    {
        await EnsureUserExistsAsync(request.AssigneeId);

        var task = new TaskItem(request.Title, request.AssigneeId, request.Priority, request.DueDate);
        db.Tasks.Add(task);
        await db.SaveChangesAsync();

        return await GetAsync(task.Id);
    }

    public async Task<TaskResponse> UpdateAsync(int id, SaveTaskRequest request)
    {
        await using var transaction = await BeginWriteAsync();
        var task = await FindAsync(id);
        await EnsureUserExistsAsync(request.AssigneeId);
        if (task.Status == WorkStatus.InProgress && task.AssigneeId != request.AssigneeId)
        {
            await EnsureCanTakeActiveTaskAsync(request.AssigneeId);
        }

        task.Update(request.Title, request.AssigneeId, request.Priority, request.DueDate);
        return await SaveAsync(task, transaction);
    }

    public async Task DeleteAsync(int id)
    {
        var deletedCount = await db.Tasks.Where(task => task.Id == id).ExecuteDeleteAsync();
        if (deletedCount == 0) throw TaskNotFound(id);
    }

    public async Task<TaskResponse> MoveAsync(int id, WorkStatus target)
    {
        await using var transaction = await BeginWriteAsync();
        var task = await FindAsync(id);
        task.MoveTo(target, currentUser.User, clock.Now);
        if (target == WorkStatus.InProgress) await EnsureCanTakeActiveTaskAsync(task.AssigneeId);

        return await SaveAsync(task, transaction);
    }

    public async Task<TaskResponse> AddSubtaskAsync(int id, string title)
    {
        await using var transaction = await BeginWriteAsync();
        var task = await FindAsync(id);
        task.AddSubtask(title);

        return await SaveAsync(task, transaction);
    }

    public async Task<TaskResponse> SetSubtaskDoneAsync(int id, int subtaskId, bool isDone)
    {
        await using var transaction = await BeginWriteAsync();
        var task = await FindAsync(id);
        task.SetSubtaskDone(subtaskId, isDone);

        return await SaveAsync(task, transaction);
    }

    // SQLite takes the write lock here (BEGIN IMMEDIATE), before the rules read anything.
    // Two requests can therefore never both see the last free slot of the active task limit.
    private Task<IDbContextTransaction> BeginWriteAsync() => db.Database.BeginTransactionAsync();

    private async Task<TaskResponse> SaveAsync(TaskItem task, IDbContextTransaction transaction)
    {
        await db.SaveChangesAsync();
        await transaction.CommitAsync();
        return await GetAsync(task.Id);
    }

    private async Task<TaskItem> FindAsync(int id)
    {
        return await db.Tasks.Include(task => task.Subtasks).FirstOrDefaultAsync(task => task.Id == id)
            ?? throw TaskNotFound(id);
    }

    private async Task EnsureCanTakeActiveTaskAsync(int assigneeId)
    {
        var activeCount = await db.Tasks.CountAsync(
            task => task.AssigneeId == assigneeId && task.Status == WorkStatus.InProgress);
        if (activeCount >= ActiveTaskLimit)
        {
            throw new ApiException(ErrorKind.Conflict, "active_task_limit",
                $"User {assigneeId} already has {activeCount} tasks In Progress; the limit is {ActiveTaskLimit}.");
        }
    }

    private async Task EnsureUserExistsAsync(int userId)
    {
        if (!await db.Users.AnyAsync(user => user.Id == userId))
        {
            throw new ApiException(ErrorKind.Invalid, "unknown_assignee", $"There is no user {userId} to assign.");
        }
    }

    private static ApiException TaskNotFound(int id) =>
        new(ErrorKind.NotFound, "task_not_found", $"There is no task {id}.");
}
