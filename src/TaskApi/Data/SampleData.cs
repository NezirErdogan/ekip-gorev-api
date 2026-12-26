using TaskApi.Domain;

namespace TaskApi.Data;

public static class SampleData
{
    public const int DefaultTaskCount = 10_000;

    public static async Task AddAsync(AppDbContext db, Clock clock, int taskCount)
    {
        // A fixed seed gives everybody the same data, so report timings can be compared.
        var random = new Random(42);
        var users = db.Users.OrderBy(user => user.Id).ToArray();
        var manager = users.First(user => user.Role == Role.Manager);

        for (var number = 1; number <= taskCount; number++)
        {
            db.Tasks.Add(CreateTask(number, users, manager, clock, random));
        }

        await db.SaveChangesAsync();
    }

    private static TaskItem CreateTask(int number, User[] users, User manager, Clock clock, Random random)
    {
        var task = new TaskItem(
            $"Sample task {number}",
            users[random.Next(users.Length)].Id,
            (Priority)random.Next(3),
            clock.Today.AddDays(random.Next(-30, 60)));

        var status = random.Next(100) switch
        {
            < 25 => WorkStatus.Todo,
            < 35 => WorkStatus.InProgress,
            _ => WorkStatus.Done
        };

        var subtaskCount = random.Next(4);
        for (var i = 1; i <= subtaskCount; i++)
        {
            task.AddSubtask($"Step {i}").IsDone = status == WorkStatus.Done || random.Next(2) == 0;
        }

        if (status == WorkStatus.Todo) return task;

        var startedAt = clock.Now.AddHours(-random.Next(10 * 24, 90 * 24));
        task.MoveTo(WorkStatus.InProgress, manager, startedAt);
        if (status == WorkStatus.Done)
        {
            task.MoveTo(WorkStatus.Done, manager, startedAt.AddHours(random.Next(1, 10 * 24)));
        }

        return task;
    }
}
