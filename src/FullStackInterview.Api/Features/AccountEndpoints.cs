using System.Security.Claims;
using System.Text.Json;
using FullStackInterview.Api.Security;
using FullStackInterview.Infrastructure.Data;
using FullStackInterview.Infrastructure.Identity;
using Microsoft.AspNetCore.Http.Json;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace FullStackInterview.Api.Features;

public sealed record ChangePasswordRequest(string? CurrentPassword, string? Password);
public sealed record DeleteAccountRequest(string? Password);

public static class AccountEndpoints
{
    public static void MapAccountEndpoints(this RouteGroupBuilder api)
    {
        var account = api.MapGroup("/account").WithTags("Account");
        account.MapPost("/password", ChangePassword).RequireRateLimiting(SecuritySetup.AuthRateLimit);
        account.MapPost("/delete", Delete).RequireRateLimiting(SecuritySetup.AuthRateLimit);
        account.MapPost("/sign-out-others", SignOutOthers);
        account.MapGet("/export", Export);
    }

    private static async Task<IResult> ChangePassword(
        ChangePasswordRequest request, ClaimsPrincipal principal,
        UserManager<AppUser> users, SignInManager<AppUser> signIn)
    {
        if (await users.GetUserAsync(principal) is not { } user)
        {
            return Results.Unauthorized();
        }

        var errors = await AuthEndpoints.ValidatePasswordAsync(users, user, request.Password);
        if (errors.Count > 0)
        {
            return Results.ValidationProblem(errors);
        }

        if (await CheckPasswordAsync(signIn, user, request.CurrentPassword) is { } problem)
        {
            return problem("currentPassword");
        }

        var result = await users.ChangePasswordAsync(user, request.CurrentPassword!, request.Password!);
        if (!result.Succeeded)
        {
            throw new InvalidOperationException(
                "Changing the password failed: " + string.Join(", ", result.Errors.Select(e => e.Code)));
        }

        // The new security stamp ends other sessions; this one continues.
        await signIn.RefreshSignInAsync(user);
        return Results.NoContent();
    }

    private static async Task<IResult> SignOutOthers(
        ClaimsPrincipal principal, UserManager<AppUser> users, SignInManager<AppUser> signIn)
    {
        if (await users.GetUserAsync(principal) is not { } user)
        {
            return Results.Unauthorized();
        }

        await users.UpdateSecurityStampAsync(user);
        await signIn.RefreshSignInAsync(user);
        return Results.NoContent();
    }

    private static async Task<IResult> Export(
        ClaimsPrincipal principal, AppDbContext db, IOptions<JsonOptions> json, TimeProvider time,
        CancellationToken cancellationToken)
    {
        var id = principal.GetUserId();
        var data = await db.Users.AsNoTracking().Where(u => u.Id == id).Select(u => new
        {
            ExportedAt = time.GetUtcNow(),
            Account = new { u.Email, u.EmailConfirmed, u.CreatedAt },
            Preferences = new
            {
                u.Profile.TargetLevel,
                Skills = u.Profile.Skills.Select(s => s.Skill!.Slug).ToList(),
                u.Profile.InterviewDate,
                u.Profile.WeeklyGoalMinutes,
                u.Profile.OnboardedAt,
                u.Profile.UpdatedAt,
            },
            Bookmarks = db.Bookmarks.Where(b => b.UserId == u.Id).OrderBy(b => b.Question!.Key)
                .Select(b => new { Question = b.Question!.Key, b.CreatedAt }).ToList(),
        }).SingleOrDefaultAsync(cancellationToken);
        if (data is null)
        {
            return Results.Unauthorized();
        }

        var options = new JsonSerializerOptions(json.Value.SerializerOptions) { WriteIndented = true };
        return Results.File(
            JsonSerializer.SerializeToUtf8Bytes(data, options), "application/json", "fullstackinterview-data.json");
    }

    // Profile, track choices, bookmarks, roles and logins are removed with the account by cascading foreign keys.
    private static async Task<IResult> Delete(
        DeleteAccountRequest request, ClaimsPrincipal principal,
        UserManager<AppUser> users, SignInManager<AppUser> signIn)
    {
        if (await users.GetUserAsync(principal) is not { } user)
        {
            return Results.Unauthorized();
        }

        if (await CheckPasswordAsync(signIn, user, request.Password) is { } problem)
        {
            return problem("password");
        }

        var result = await users.DeleteAsync(user);
        if (!result.Succeeded)
        {
            throw new InvalidOperationException(
                "Deleting the account failed: " + string.Join(", ", result.Errors.Select(e => e.Code)));
        }

        await signIn.SignOutAsync();
        return Results.NoContent();
    }

    /// <summary>Null if the password is right. Wrong attempts count toward lockout, as they do at sign-in.</summary>
    private static async Task<Func<string, IResult>?> CheckPasswordAsync(
        SignInManager<AppUser> signIn, AppUser user, string? password)
    {
        var result = await signIn.CheckPasswordSignInAsync(user, password ?? "", lockoutOnFailure: true);
        if (result.Succeeded)
        {
            return null;
        }

        var message = result.IsLockedOut
            ? "Too many attempts. Wait 10 minutes and try again."
            : "That password isn't right.";
        return field => Results.ValidationProblem(new Dictionary<string, string[]> { [field] = [message] });
    }
}
