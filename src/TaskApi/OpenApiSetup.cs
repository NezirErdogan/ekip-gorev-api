using Microsoft.AspNetCore.OpenApi;
using Microsoft.OpenApi;
using TaskApi.Users;

namespace TaskApi;

public static class OpenApiSetup
{
    private const string SchemeName = "UserId";

    // Gives Swagger UI an Authorize button that sends the user id with every request.
    public static void AddUserIdHeader(this OpenApiOptions options)
    {
        options.AddDocumentTransformer((document, _, _) =>
        {
            document.Info.Title = "Team Task API";
            document.Components ??= new OpenApiComponents();
            document.Components.SecuritySchemes ??= new Dictionary<string, IOpenApiSecurityScheme>();
            document.Components.SecuritySchemes[SchemeName] = new OpenApiSecurityScheme
            {
                Type = SecuritySchemeType.ApiKey,
                In = ParameterLocation.Header,
                Name = CurrentUserMiddleware.HeaderName,
                Description = "1 Ayşe (manager), 2 Mehmet, 3 Zeynep, 4 Can"
            };
            document.Security =
            [
                new OpenApiSecurityRequirement { [new OpenApiSecuritySchemeReference(SchemeName, document)] = [] }
            ];
            return Task.CompletedTask;
        });
    }
}
