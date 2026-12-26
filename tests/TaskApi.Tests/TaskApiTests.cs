using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

namespace TaskApi.Tests;

public sealed class TaskApiTests : IDisposable
{
    private const int Ayse = 1;
    private const int Mehmet = 2;
    private const int Zeynep = 3;

    private readonly ApiFactory _api = new();

    public void Dispose() => _api.Dispose();

    [Fact]
    public async Task Rejects_requests_without_a_known_user()
    {
        var anonymous = await _api.CreateClient().GetAsync("/api/tasks");
        var unknown = await _api.ClientFor(99).GetAsync("/api/tasks");

        Assert.Equal((HttpStatusCode.Unauthorized, "user_required"), (anonymous.StatusCode, await anonymous.ErrorCodeAsync()));
        Assert.Equal((HttpStatusCode.Unauthorized, "unknown_user"), (unknown.StatusCode, await unknown.ErrorCodeAsync()));
    }

    [Theory]
    [InlineData("""{ "assigneeId": 2, "priority": "low", "dueDate": "2027-01-15" }""", "invalid_request")]
    [InlineData("""{ "title": " ", "assigneeId": 2, "priority": "low", "dueDate": "2027-01-15" }""", "invalid_title")]
    [InlineData("""{ "title": "Task", "assigneeId": 99, "priority": "low", "dueDate": "2027-01-15" }""", "unknown_assignee")]
    [InlineData("""{ "title": "Task", "assigneeId": 2, "priority": "urgent", "dueDate": "2027-01-15" }""", "invalid_request")]
    public async Task Rejects_invalid_tasks_with_a_reason(string body, string expectedCode)
    {
        var content = new StringContent(body, System.Text.Encoding.UTF8, "application/json");

        var response = await _api.ClientFor(Mehmet).PostAsync("/api/tasks", content);

        Assert.Equal((HttpStatusCode.BadRequest, expectedCode), (response.StatusCode, await response.ErrorCodeAsync()));
    }

    [Fact]
    public async Task Status_changes_are_recorded_with_user_and_time()
    {
        var taskId = await _api.ClientFor(Mehmet).CreateTaskAsync(Mehmet);
        await _api.ClientFor(Mehmet).MoveAsync(taskId, "in_progress");
        _api.Time.Advance(TimeSpan.FromHours(2));
        await _api.ClientFor(Ayse).MoveAsync(taskId, "done");

        var history = await _api.ClientFor(Zeynep).GetFromJsonAsync<JsonElement>($"/api/tasks/{taskId}/status-history");

        Assert.Equal(2, history.GetArrayLength());
        Assert.Equal("in_progress", history[1].GetProperty("from").GetString());
        Assert.Equal("done", history[1].GetProperty("to").GetString());
        Assert.Equal(Ayse, history[1].GetProperty("changedBy").GetProperty("id").GetInt32());
        Assert.Equal(_api.Time.GetUtcNow(), history[1].GetProperty("changedAt").GetDateTimeOffset());
    }

    [Fact]
    public async Task Another_member_cannot_move_the_task()
    {
        var taskId = await _api.ClientFor(Mehmet).CreateTaskAsync(Mehmet);

        var response = await _api.ClientFor(Zeynep).MoveAsync(taskId, "in_progress");

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task A_user_cannot_have_more_than_three_active_tasks()
    {
        var mehmet = _api.ClientFor(Mehmet);
        await StartTasksAsync(Mehmet, 3);
        var fourth = await mehmet.CreateTaskAsync(Mehmet);

        var response = await _api.ClientFor(Ayse).MoveAsync(fourth, "in_progress");

        Assert.Equal((HttpStatusCode.Conflict, "active_task_limit"), (response.StatusCode, await response.ErrorCodeAsync()));
        var task = await mehmet.GetFromJsonAsync<JsonElement>($"/api/tasks/{fourth}");
        Assert.Equal("todo", task.GetProperty("status").GetString());
    }

    [Fact]
    public async Task Reassigning_an_active_task_cannot_exceed_the_limit()
    {
        await StartTasksAsync(Mehmet, 3);
        var zeynepTask = (await StartTasksAsync(Zeynep, 1))[0];

        var response = await _api.ClientFor(Ayse).PutAsJsonAsync($"/api/tasks/{zeynepTask}",
            new { title = "Task", assigneeId = Mehmet, priority = "high", dueDate = "2027-01-15" });

        Assert.Equal((HttpStatusCode.Conflict, "active_task_limit"), (response.StatusCode, await response.ErrorCodeAsync()));
    }

    [Fact]
    public async Task Simultaneous_requests_cannot_exceed_the_limit()
    {
        var mehmet = _api.ClientFor(Mehmet);
        var ayse = _api.ClientFor(Ayse);
        var taskIds = new List<int>();
        for (var i = 0; i < 10; i++) taskIds.Add(await mehmet.CreateTaskAsync(Mehmet));

        var responses = await Task.WhenAll(taskIds.Select((id, index) =>
            Task.Run(() => (index % 2 == 0 ? mehmet : ayse).MoveAsync(id, "in_progress"))));

        Assert.Equal(3, responses.Count(response => response.StatusCode == HttpStatusCode.OK));
        Assert.Equal(7, responses.Count(response => response.StatusCode == HttpStatusCode.Conflict));
    }

    [Fact]
    public async Task Lists_tasks_by_page_and_filter()
    {
        var client = _api.ClientFor(Ayse);
        for (var i = 0; i < 3; i++) await client.CreateTaskAsync(Mehmet);
        await client.CreateTaskAsync(Zeynep);
        await StartTasksAsync(Mehmet, 1);

        var page = await client.GetFromJsonAsync<JsonElement>("/api/tasks?status=todo&assigneeId=2&page=2&pageSize=2");

        Assert.Equal(3, page.GetProperty("totalCount").GetInt32());
        Assert.Equal(1, page.GetProperty("items").GetArrayLength());
    }

    [Fact]
    public async Task Deletes_a_task_with_its_subtasks_and_history()
    {
        var client = _api.ClientFor(Mehmet);
        var taskId = (await StartTasksAsync(Mehmet, 1))[0];
        await client.PostAsJsonAsync($"/api/tasks/{taskId}/subtasks", new { title = "Subtask" });

        var deleted = await client.DeleteAsync($"/api/tasks/{taskId}");
        var missing = await client.GetAsync($"/api/tasks/{taskId}");

        Assert.Equal(HttpStatusCode.NoContent, deleted.StatusCode);
        Assert.Equal((HttpStatusCode.NotFound, "task_not_found"), (missing.StatusCode, await missing.ErrorCodeAsync()));
    }

    private async Task<List<int>> StartTasksAsync(int assigneeId, int count)
    {
        var client = _api.ClientFor(assigneeId);
        var taskIds = new List<int>();
        for (var i = 0; i < count; i++)
        {
            var taskId = await client.CreateTaskAsync(assigneeId);
            (await client.MoveAsync(taskId, "in_progress")).EnsureSuccessStatusCode();
            taskIds.Add(taskId);
        }

        return taskIds;
    }
}
