using System.Text.Json;
using FullStackInterview.Api.Features;
using FullStackInterview.Infrastructure.Data;
using FullStackInterview.Infrastructure.Identity;
using Microsoft.AspNetCore.Identity;

namespace FullStackInterview.Api;

/// <summary>
/// Operator commands. Administrator access is granted here, by someone with access to the server,
/// and nowhere in the web application.
/// </summary>
public static class AdminCommands
{
    /// <summary>Returns an exit code if the arguments name a command, otherwise null.</summary>
    public static async Task<int?> TryRunAsync(WebApplication app, string[] args)
    {
        if (args is not [var command, .. var rest] || command.StartsWith('-'))
        {
            return null;
        }

        await using var scope = app.Services.CreateAsyncScope();
        switch (command, rest)
        {
            case ("migrate", []):
                await scope.ServiceProvider.GetRequiredService<AppDbContext>().MigrateAndSeedAsync();
                Console.WriteLine("Database is up to date.");
                return 0;
            case ("grant-admin", [var email]):
                return await SetAdminAsync(scope.ServiceProvider, email, grant: true);
            case ("revoke-admin", [var email]):
                return await SetAdminAsync(scope.ServiceProvider, email, grant: false);
            case ("import-questions", [var path]):
                return await ImportQuestionsAsync(scope.ServiceProvider, path, dryRun: false);
            case ("import-questions", [var path, "--dry-run"]):
                return await ImportQuestionsAsync(scope.ServiceProvider, path, dryRun: true);
            default:
                Console.Error.WriteLine("Usage: migrate | grant-admin <email> | revoke-admin <email> | import-questions <path> [--dry-run]");
                return 2;
        }
    }

    public static async Task<int> SetAdminAsync(IServiceProvider services, string email, bool grant)
    {
        var users = services.GetRequiredService<UserManager<AppUser>>();
        var roles = services.GetRequiredService<RoleManager<IdentityRole<Guid>>>();

        var user = await users.FindByEmailAsync(email);
        if (user is null || !user.EmailConfirmed)
        {
            Console.Error.WriteLine("No account with that confirmed email. Register and confirm it first.");
            return 1;
        }

        if (grant && !await roles.RoleExistsAsync(Roles.Admin))
        {
            Check(await roles.CreateAsync(new IdentityRole<Guid>(Roles.Admin)));
        }

        if (await users.IsInRoleAsync(user, Roles.Admin) != grant)
        {
            Check(grant
                ? await users.AddToRoleAsync(user, Roles.Admin)
                : await users.RemoveFromRoleAsync(user, Roles.Admin));

            // Ends existing sessions, so the change also applies to anyone already signed in.
            Check(await users.UpdateSecurityStampAsync(user));
        }

        Console.WriteLine(grant ? "Administrator access granted." : "Administrator access revoked.");
        return 0;
    }

    /// <summary>Imports one JSON file, or every JSON file in a folder, as drafts.</summary>
    public static async Task<int> ImportQuestionsAsync(IServiceProvider services, string path, bool dryRun)
    {
        var paths = Directory.Exists(path) ? Directory.GetFiles(path, "*.json").Order().ToArray() : [path];
        var files = new List<ImportFile>();
        foreach (var file in paths)
        {
            try
            {
                await using var stream = File.OpenRead(file);
                files.Add(new ImportFile(Path.GetFileName(file), await JsonSerializer.DeserializeAsync<JsonElement>(stream)));
            }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException or JsonException)
            {
                Console.Error.WriteLine($"{file}: {error.Message}");
                return 1;
            }
        }

        if (files.Count == 0)
        {
            Console.Error.WriteLine("That folder has no JSON files.");
            return 1;
        }

        var report = await QuestionImporter.ImportAsync(
            services.GetRequiredService<AppDbContext>(), files, dryRun, actor: null,
            services.GetRequiredService<TimeProvider>().GetUtcNow(), CancellationToken.None);
        foreach (var error in report.Errors)
        {
            Console.Error.WriteLine($"{error.Location} ({error.Id ?? "no id"}), {error.Field}: {error.Message}");
        }

        if (report.Errors.Count > 0)
        {
            Console.Error.WriteLine("Nothing was imported.");
            return 1;
        }

        Console.WriteLine($"{(dryRun ? "Dry run, nothing saved. " : "")}New: {report.Created.Count}. " +
            $"New versions: {report.NewVersions.Count}. Unchanged: {report.Unchanged.Count}.");
        return 0;
    }

    private static void Check(IdentityResult result)
    {
        if (!result.Succeeded)
        {
            throw new InvalidOperationException(string.Join(" ", result.Errors.Select(e => e.Description)));
        }
    }
}
