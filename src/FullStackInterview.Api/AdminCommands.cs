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
            default:
                Console.Error.WriteLine("Usage: migrate | grant-admin <email> | revoke-admin <email>");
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

    private static void Check(IdentityResult result)
    {
        if (!result.Succeeded)
        {
            throw new InvalidOperationException(string.Join(" ", result.Errors.Select(e => e.Description)));
        }
    }
}
