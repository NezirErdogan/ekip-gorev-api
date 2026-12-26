using Microsoft.EntityFrameworkCore;
using TaskApi.Data;
using TaskApi.Domain;

namespace TaskApi.Reports;

public record UserWorkload(
    int UserId,
    string Name,
    int OpenTaskCount,
    int OverdueTaskCount,
    double? AverageCompletionHours);

public class WorkloadReport(AppDbContext db, Clock clock)
{
    private const int CompletionWindowDays = 30;

    // LEFT JOIN keeps users without tasks. AverageCompletionHours is null when nothing was completed.
    public Task<List<UserWorkload>> GetAsync()
    {
        var done = (int)WorkStatus.Done;
        var today = clock.Today;
        var completedSince = clock.Now.AddDays(-CompletionWindowDays).ToUnixTimeSeconds();

        return db.Database.SqlQuery<UserWorkload>($"""
            SELECT
                u.Id AS UserId,
                u.Name,
                COUNT(CASE WHEN t.Status <> {done} THEN 1 END) AS OpenTaskCount,
                COUNT(CASE WHEN t.Status <> {done} AND t.DueDate < {today} THEN 1 END) AS OverdueTaskCount,
                ROUND(AVG(CASE WHEN t.CompletedAt >= {completedSince} THEN t.CompletedAt - t.StartedAt END) / 3600, 1)
                    AS AverageCompletionHours
            FROM Users u
            LEFT JOIN Tasks t ON t.AssigneeId = u.Id
            GROUP BY u.Id, u.Name
            """).ToListAsync();
    }
}
