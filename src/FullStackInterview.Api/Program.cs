using System.Text.Json.Serialization;
using FullStackInterview.Api;
using FullStackInterview.Api.Features;
using FullStackInterview.Api.Security;
using FullStackInterview.Infrastructure.Data;
using FullStackInterview.Infrastructure.Email;
using Microsoft.AspNetCore.DataProtection;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddAppDatabase(builder.Configuration);
builder.Services.AddAppEmail(builder.Configuration, builder.Environment);
builder.Services.AddAppSecurity(builder.Configuration, builder.Environment);

// Keys live in the database so that sessions survive restarts and are shared between instances.
builder.Services.AddDataProtection().SetApplicationName("FullStackInterview").PersistKeysToDbContext<AppDbContext>();

builder.Services.AddOptions<AppOptions>().BindConfiguration("App")
    .Validate(o => Uri.TryCreate(o.PublicUrl, UriKind.Absolute, out _), "App:PublicUrl must be an absolute URL.")
    .ValidateOnStart();
builder.Services.AddScoped<AccountEmails>();

builder.Services.ConfigureHttpJsonOptions(o =>
    o.SerializerOptions.Converters.Add(
        new JsonStringEnumConverter(System.Text.Json.JsonNamingPolicy.CamelCase, allowIntegerValues: false)));
// Development otherwise turns malformed request bodies into 500 responses.
builder.Services.Configure<RouteHandlerOptions>(o => o.ThrowOnBadRequest = false);
builder.Services.AddProblemDetails();
builder.Services.AddOpenApi();
builder.Services.AddHealthChecks().AddDbContextCheck<AppDbContext>(tags: ["ready"]);

var app = builder.Build();

if (await AdminCommands.TryRunAsync(app, args) is { } exitCode)
{
    return exitCode;
}

if (app.Configuration.GetValue<bool>("Database:MigrateOnStartup"))
{
    await using var scope = app.Services.CreateAsyncScope();
    await scope.ServiceProvider.GetRequiredService<AppDbContext>().MigrateAndSeedAsync();
}

app.UseExceptionHandler();
app.UseStatusCodePages();
if (!app.Environment.IsDevelopment())
{
    app.UseHsts();
    app.UseHttpsRedirection();
}

app.UseSecurityHeaders();
app.UseStaticFiles(new StaticFileOptions
{
    OnPrepareResponse = context =>
        // Vite puts a content hash in every file name under /assets.
        context.Context.Response.Headers.CacheControl =
            context.Context.Request.Path.StartsWithSegments("/assets")
                ? "public, max-age=31536000, immutable"
                : "no-cache",
});

app.UseRouting();
app.UseRateLimiter();
app.UseAuthentication();
app.UseAuthorization();
app.UseApiAntiforgery();

app.MapHealthChecks("/health/live", new() { Predicate = _ => false });
app.MapHealthChecks("/health/ready", new() { Predicate = check => check.Tags.Contains("ready") });
if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
}

// Private by default: an endpoint is public only where it says AllowAnonymous.
var api = app.MapGroup("/api").RequireAuthorization();
api.MapAuthEndpoints();
api.MapAccountEndpoints();
api.MapProfileEndpoints();
api.MapSkillEndpoints();
api.MapQuestionEndpoints();
api.MapAdminEndpoints();
api.Map("/{**path}", () => Results.Problem(statusCode: StatusCodes.Status404NotFound)).AllowAnonymous();

app.MapFallbackToFile("index.html", new StaticFileOptions
{
    OnPrepareResponse = context => context.Context.Response.Headers.CacheControl = "no-cache",
});

await app.RunAsync();
return 0;

public partial class Program;
