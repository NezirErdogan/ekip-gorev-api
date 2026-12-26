# Decisions

## 1. Rules live in the task, except the one that needs other tasks

- **Decision:** Step order, open subtasks and who may move a task are checked in `TaskItem.MoveTo`. The limit of three active tasks is checked in `TaskService`, because it has to count the user's other tasks. Endpoints contain no rules.
- **Why:** `Status` can only be changed through `MoveTo`, so no endpoint can skip a rule by accident. The same method writes the history entry, so a status change without a record is not possible. These rules can be tested without a database.
- **Alternative:** Putting every rule in the service. They would be in one file, but any code with access to a task could still set its status directly.
- **Cost:** The rules are in two places. Someone looking for the active task limit has to know that it is in the service.

## 2. The user comes in an `X-User-Id` header

- **Decision:** A middleware reads the header, loads the user and answers 401 if the header is missing or the user does not exist.
- **Why:** The brief asks for something simple instead of a login. A header works the same for every endpoint, including GET and DELETE, and stays separate from the task data. In Swagger it is entered once with the Authorize button.
- **Alternative:** A `userId` field in the body or in the query. Each endpoint would have to read it, and it could be confused with `assigneeId`.
- **Cost:** It is not secure: anyone can write any id. A real system would take the user from a signed token; only the middleware would change.

## 3. SQLite, with a write lock around every rule check

- **Decision:** The database is SQLite, used through EF Core. Every operation that checks a rule opens a transaction first, then reads, checks and saves.
- **Why:** The project has to run on a clean machine, and SQLite needs no server or password. SQLite allows one writer at a time, and here that is useful: the transaction takes the write lock before the rules read anything, which also answers the question at the end of this file.
- **Alternative:** PostgreSQL. It handles many writers better, but reviewers would need Docker or an installation.
- **Cost:** All writes wait for each other. This is no problem for a team of four, but it would be for thousands of users.

## 4. Start and completion times are kept on the task as well

- **Decision:** `StatusChanges` holds the full history. In addition, `Tasks` has `StartedAt` and `CompletedAt`.
- **Why:** The report needs the time between In Progress and Done. From the history alone it would have to join two rows for each completed task. Because tasks never move back, each time is written exactly once and cannot become outdated.
- **Alternative:** Keeping only the history and calculating the times in the report.
- **Cost:** The same time is stored twice. If moving back is ever allowed, the meaning of these two columns has to be decided again.

## 5. One project, grouped by topic

- **Decision:** One API project with folders such as `Tasks`, `Reports` and `Users`. There are no separate layers, no repository classes and no MediatR.
- **Why:** There are eleven endpoints and one database. EF Core's `DbContext` already does what a repository would do, so another layer would only pass calls along.
- **Alternative:** Clean Architecture with four projects.
- **Cost:** Nothing stops the domain from using EF Core except our own care. In a larger team, separate projects would enforce that.

## Workload report

The report is one SQL query in `Reports/WorkloadReport.cs`. It starts from `Users` and uses `LEFT JOIN`, so users without tasks are included. Open tasks, overdue tasks and the average are calculated in a single pass with `CASE`. I wrote it as SQL because the average of conditional time differences is easier to read there than in LINQ.

**Index:** `(AssigneeId, Status, DueDate, StartedAt, CompletedAt)`. It contains every task column the query reads, so SQLite answers from the index without opening the table (`SEARCH t USING COVERING INDEX`). The task list filter and the active task limit use the same index, because it starts with assignee and status.

**Measured with 10,000 tasks** (`seed` command, 6,494 of them Done, on my laptop):

| | Median |
| --- | --- |
| Query without an index | 7.1 ms |
| Query with an index on `AssigneeId` only | 1.7 ms |
| Query with the index above | 1.0 ms |
| Whole HTTP request | 6.6 ms |

Query times are from 200 runs, the HTTP time from 100 requests. The first request after starting is slower (130 ms), because .NET compiles the code then.

The cost of the index is a slightly slower write and a larger file. The team reads the board far more often than it changes a task, so this is a fair trade.

## Question: two tasks started at the same moment

**1. What happens in my code?**
Mehmet gets only one of the two. `MoveAsync` opens its transaction before reading anything, and SQLite gives the write lock to one request. The other one waits. When its turn comes, it counts again, sees three active tasks and answers 409 `active_task_limit`. Who sent the request does not matter: the limit is counted for the assignee, so Ayşe's request counts for Mehmet too.

**2. How do I prevent going over the limit?**
The count and the save must not be separated. If both requests counted first and saved later, both would see two active tasks and both would succeed. The test `Simultaneous_requests_cannot_exceed_the_limit` starts ten tasks at once and expects exactly three to succeed. When I moved the check outside the transaction to try it, all ten succeeded.

This depends on SQLite's single writer. On PostgreSQL I would lock Mehmet's row in `Users` with `SELECT … FOR UPDATE` before counting, so that only requests about the same person wait for each other.

## Extra features

- **Safe limit under simultaneous requests:** The question above, in working code with a test. Without it the limit would hold only while nobody clicks at the same time.
- **Swagger with an Authorize button:** The rules depend on who makes the request, so switching users has to be easy when trying the API.

## Cases the brief does not cover

- **Subtasks of a Done task are locked.** Adding or reopening one would create a Done task with unfinished work.
- **Reassigning can be used to get around the permission rule.** Everybody may update a task, so Zeynep can assign Mehmet's task to herself and then move it. The brief allows both steps, so I did not block it.
- **Every field is required when creating a task,** because the brief lists them as the minimum. A past due date is accepted, so that work that is already late can be entered.
- **"Overdue" uses the date in Türkiye,** not the server's. Otherwise a task would become overdue three hours late on a server that runs in UTC. A task due today is not overdue.
- **A completed task counts for its current assignee** in the report, even if somebody else was assigned when it was finished.
- **Unknown fields in a request are rejected.** Sending `status` to the update endpoint returns 400 instead of being ignored silently.

## Left out on purpose

- **Login and JWT:** The brief says they are not expected.
- **Soft delete:** A deleted task disappears with its history and from the report. If the team needs an audit trail, this is the first thing I would change.
- **Caching the report:** It takes a few milliseconds, so a cache would only add the risk of showing old numbers.
