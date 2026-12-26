using TaskApi.Domain;
using TaskApi.Errors;

namespace TaskApi.Tasks;

public static class TaskEndpoints
{
    private const int MaxPageSize = 100;

    public static void MapTaskEndpoints(this IEndpointRouteBuilder api)
    {
        var tasks = api.MapGroup("/tasks").WithTags("Tasks");

        tasks.MapGet("/", (TaskService service, string? status, int? assigneeId, int page = 1, int pageSize = 20) =>
        {
            if (page < 1 || pageSize is < 1 or > MaxPageSize)
            {
                throw new ApiException(ErrorKind.Invalid, "invalid_page",
                    $"page starts at 1 and pageSize must be between 1 and {MaxPageSize}.");
            }

            return service.ListAsync(ParseStatus(status), assigneeId, page, pageSize);
        });

        tasks.MapPost("/", async (SaveTaskRequest request, TaskService service) =>
        {
            var task = await service.CreateAsync(request);
            return TypedResults.Created($"/api/tasks/{task.Id}", task);
        });

        tasks.MapGet("/{id:int}", (int id, TaskService service) => service.GetAsync(id));

        tasks.MapPut("/{id:int}", (int id, SaveTaskRequest request, TaskService service) =>
            service.UpdateAsync(id, request));

        tasks.MapDelete("/{id:int}", async (int id, TaskService service) =>
        {
            await service.DeleteAsync(id);
            return TypedResults.NoContent();
        });

        tasks.MapPost("/{id:int}/status", (int id, MoveTaskRequest request, TaskService service) =>
            service.MoveAsync(id, request.Status));

        tasks.MapGet("/{id:int}/status-history", (int id, TaskService service) => service.GetStatusHistoryAsync(id));

        tasks.MapPost("/{id:int}/subtasks", (int id, AddSubtaskRequest request, TaskService service) =>
            service.AddSubtaskAsync(id, request.Title));

        tasks.MapPut("/{id:int}/subtasks/{subtaskId:int}",
            (int id, int subtaskId, UpdateSubtaskRequest request, TaskService service) =>
                service.SetSubtaskDoneAsync(id, subtaskId, request.IsDone));
    }

    private static WorkStatus? ParseStatus(string? status) => status switch
    {
        null => null,
        "todo" => WorkStatus.Todo,
        "in_progress" => WorkStatus.InProgress,
        "done" => WorkStatus.Done,
        _ => throw new ApiException(ErrorKind.Invalid, "invalid_status", "status must be todo, in_progress or done.")
    };
}
