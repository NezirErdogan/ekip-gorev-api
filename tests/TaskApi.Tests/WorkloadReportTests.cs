using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;

namespace TaskApi.Tests;

public sealed class WorkloadReportTests : IDisposable
{
    private const int Mehmet = 2;
    private const int Can = 4;

    private readonly ApiFactory _api = new();

    public void Dispose() => _api.Dispose();

    [Fact]
    public async Task Counts_open_and_overdue_tasks_and_averages_recent_completions()
    {
        var mehmet = _api.ClientFor(Mehmet);
        await CompleteTaskAsync(mehmet, hours: 100);
        _api.Time.Advance(TimeSpan.FromDays(31));

        await CompleteTaskAsync(mehmet, hours: 2);
        await CompleteTaskAsync(mehmet, hours: 5);
        var today = _api.Services.GetRequiredService<Clock>().Today;
        await mehmet.CreateTaskAsync(Mehmet, today.AddDays(-1).ToString("yyyy-MM-dd"));
        await mehmet.CreateTaskAsync(Mehmet, today.ToString("yyyy-MM-dd"));

        var workload = await GetWorkloadAsync(Mehmet);

        Assert.Equal(2, workload.GetProperty("openTaskCount").GetInt32());
        Assert.Equal(1, workload.GetProperty("overdueTaskCount").GetInt32());
        Assert.Equal(3.5, workload.GetProperty("averageCompletionHours").GetDouble());
    }

    [Fact]
    public async Task Includes_users_without_tasks()
    {
        var workload = await GetWorkloadAsync(Can);

        Assert.Equal(0, workload.GetProperty("openTaskCount").GetInt32());
        Assert.Equal(JsonValueKind.Null, workload.GetProperty("averageCompletionHours").ValueKind);
    }

    private async Task CompleteTaskAsync(HttpClient client, int hours)
    {
        var taskId = await client.CreateTaskAsync(Mehmet);
        await client.MoveAsync(taskId, "in_progress");
        _api.Time.Advance(TimeSpan.FromHours(hours));
        (await client.MoveAsync(taskId, "done")).EnsureSuccessStatusCode();
    }

    private async Task<JsonElement> GetWorkloadAsync(int userId)
    {
        var report = await _api.ClientFor(userId).GetFromJsonAsync<JsonElement>("/api/reports/workload");
        return report.EnumerateArray().Single(user => user.GetProperty("userId").GetInt32() == userId);
    }
}
