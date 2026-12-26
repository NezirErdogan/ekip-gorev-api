using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.EntityFrameworkCore;
using TaskApi;
using TaskApi.Data;
using TaskApi.Errors;
using TaskApi.Reports;
using TaskApi.Tasks;
using TaskApi.Users;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddDbContext<AppDbContext>(options =>
    options.UseSqlite(builder.Configuration.GetConnectionString("Default")));
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddSingleton<Clock>();
builder.Services.AddScoped<CurrentUser>();
builder.Services.AddScoped<TaskService>();
builder.Services.AddScoped<WorkloadReport>();
builder.Services.AddOpenApi(options => options.AddUserIdHeader());

builder.Services.ConfigureHttpJsonOptions(options =>
{
    var json = options.SerializerOptions;
    json.Converters.Add(new JsonStringEnumConverter(JsonNamingPolicy.SnakeCaseLower, allowIntegerValues: false));
    json.RespectNullableAnnotations = true;
    json.RespectRequiredConstructorParameters = true;
    json.UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow;
});

// Lets ErrorHandler answer unreadable requests in the same format as every other error.
builder.Services.Configure<RouteHandlerOptions>(options => options.ThrowOnBadRequest = true);
builder.Services.AddProblemDetails();
builder.Services.AddExceptionHandler<ErrorHandler>();

var app = builder.Build();

using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
    await db.Database.MigrateAsync();

    if (args is ["seed", .. var seedArgs])
    {
        var taskCount = seedArgs is [var count] ? int.Parse(count) : SampleData.DefaultTaskCount;
        await SampleData.AddAsync(db, app.Services.GetRequiredService<Clock>(), taskCount);
        Console.WriteLine($"Added {taskCount} sample tasks.");
        return;
    }
}

app.UseExceptionHandler();
app.UseStatusCodePages();
app.UseSwaggerUI(options => options.SwaggerEndpoint("/openapi/v1.json", "Team Task API"));
app.UseWhen(
    context => context.Request.Path.StartsWithSegments("/api"),
    branch => branch.UseMiddleware<CurrentUserMiddleware>());

app.MapOpenApi();

var api = app.MapGroup("/api");
api.MapTaskEndpoints();
api.MapGet("/users", (AppDbContext db) =>
        db.Users.OrderBy(user => user.Id).Select(user => UserResponse.From(user)).ToListAsync())
    .WithTags("Users");
api.MapGet("/reports/workload", (WorkloadReport report) => report.GetAsync())
    .WithTags("Reports");

app.Run();
