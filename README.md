# Team Task API

A REST API where a small software team tracks its tasks. Built with C# / .NET 10, EF Core and SQLite for the Intellium backend internship case study. It enforces the status rules of the brief, records every status change and reports the workload of each user.

## Setup

You need only the [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0).

```bash
git clone https://github.com/NezirErdogan/ekip-gorev-api.git
cd ekip-gorev-api
dotnet run --project src/TaskApi
```

The API runs at http://localhost:5080. The database file is created on the first start with the four users in it.

| Command | What it does |
| --- | --- |
| `dotnet test` | Runs the tests |
| `dotnet run --project src/TaskApi -- seed` | Adds 10,000 sample tasks and exits |
| `dotnet run --project src/TaskApi -- seed 500` | Adds the given number of sample tasks |

To start again with an empty database, stop the API and delete `src/TaskApi/tasks.db`.

## Trying it out

- **Swagger:** open http://localhost:5080/swagger, press **Authorize** and enter a user id. Every request is then sent as that user.
- **`requests.http`:** ready-made requests for Visual Studio, Rider or the VS Code REST Client, including ones that break a rule on purpose.

### Sending requests as different users

Every `/api` request needs the id of the user in the `X-User-Id` header. Without it, or with an unknown id, the answer is 401.

| Id | User | Role |
| --- | --- | --- |
| 1 | Ayşe | Manager |
| 2 | Mehmet | Member |
| 3 | Zeynep | Member |
| 4 | Can | Member |

```bash
curl -H "X-User-Id: 2" http://localhost:5080/api/tasks
```

## Endpoints

| Method and address | What it does |
| --- | --- |
| `GET /api/users` | Lists the users |
| `GET /api/tasks?status=&assigneeId=&page=&pageSize=` | Lists tasks by due date, 20 per page by default, 100 at most |
| `POST /api/tasks` | Creates a task in To Do |
| `GET /api/tasks/{id}` | Returns a task with its subtasks |
| `PUT /api/tasks/{id}` | Updates title, assignee, priority and due date |
| `DELETE /api/tasks/{id}` | Deletes a task with its subtasks and history |
| `POST /api/tasks/{id}/status` | Moves a task to the given status |
| `GET /api/tasks/{id}/status-history` | Returns who changed the status, when, from what and to what |
| `POST /api/tasks/{id}/subtasks` | Adds a subtask |
| `PUT /api/tasks/{id}/subtasks/{subtaskId}` | Marks a subtask as done or not done |
| `GET /api/reports/workload` | Returns open tasks, overdue tasks and average completion time per user |

Values: `status` is `todo`, `in_progress` or `done`; `priority` is `low`, `medium` or `high`; dates are `YYYY-MM-DD`.

## Rejected requests

Every rejected request returns Problem Details with a fixed `code` for programs and a `detail` for people:

```json
{
  "title": "Conflict",
  "status": 409,
  "detail": "The task cannot be Done: 1 of 3 subtasks are not done.",
  "code": "open_subtasks"
}
```

| Status | When |
| --- | --- |
| 400 | The request is missing or has invalid values |
| 401 | The user is missing or unknown |
| 403 | The user is neither the assignee nor a manager |
| 404 | The task or subtask does not exist |
| 409 | The request is valid but breaks a rule: step order, open subtasks or the limit of three active tasks |

## Code layout

```
src/TaskApi/
  Domain/   Tasks and the rules that need only the task itself
  Tasks/    Task endpoints and the service that runs each operation
  Reports/  Workload report
  Users/    Finds out who makes the request
  Data/     Database, migrations and sample data
  Errors/   Turns rule violations into HTTP answers
tests/TaskApi.Tests/
```

The reasons behind the main choices are in [KARARLAR.md](KARARLAR.md).
