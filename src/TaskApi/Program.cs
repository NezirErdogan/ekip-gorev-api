using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.EntityFrameworkCore;
using TaskApi;
using TaskApi.Data;
using TaskApi.Errors;
using TaskApi.Tasks;
using TaskApi.Users;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddDbContext<AppDbContext>(options =>
    options.UseSqlite(builder.Configuration.GetConnectionString("Default")));
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddSingleton<Clock>();
builder.Services.AddScoped<CurrentUser>();
builder.Services.AddScoped<TaskService>();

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
    await scope.ServiceProvider.GetRequiredService<AppDbContext>().Database.MigrateAsync();
}

app.UseExceptionHandler();
app.UseStatusCodePages();
app.UseWhen(
    context => context.Request.Path.StartsWithSegments("/api"),
    branch => branch.UseMiddleware<CurrentUserMiddleware>());

var api = app.MapGroup("/api");
api.MapGet("/users", (AppDbContext db) => db.Users.OrderBy(user => user.Id).Select(user => UserResponse.From(user)).ToListAsync())
    .WithTags("Users");
api.MapTaskEndpoints();

app.Run();
