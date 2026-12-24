using System.Net.Mail;
using System.Security.Claims;
using FullStackInterview.Api.Security;
using FullStackInterview.Infrastructure.Data;
using FullStackInterview.Infrastructure.Identity;
using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace FullStackInterview.Api.Features;

public sealed record RegisterRequest(string? Email, string? Password);
public sealed record LoginRequest(string? Email, string? Password, bool Remember = false);
public sealed record EmailRequest(string? Email);
public sealed record ConfirmEmailRequest(Guid UserId, string? Token);
public sealed record ResetPasswordRequest(Guid UserId, string? Token, string? Password);
public sealed record SessionUser(string Email, bool IsAdmin, bool Onboarded);
public sealed record SessionResponse(SessionUser? User, string CsrfToken);

public static class AuthEndpoints
{
    // Bounds the cost of hashing attacker-supplied input.
    private const int MaxPasswordLength = 128;

    public static void MapAuthEndpoints(this RouteGroupBuilder api)
    {
        var auth = api.MapGroup("/auth").WithTags("Auth");
        auth.MapGet("/session", GetSession).AllowAnonymous();
        auth.MapPost("/logout", async (SignInManager<AppUser> signIn) =>
        {
            await signIn.SignOutAsync();
            return Results.NoContent();
        });

        var open = auth.MapGroup("").AllowAnonymous().RequireRateLimiting(SecuritySetup.AuthRateLimit);
        open.MapPost("/register", Register);
        open.MapPost("/confirm-email", ConfirmEmail);
        open.MapPost("/resend-confirmation", ResendConfirmation);
        open.MapPost("/login", Login);
        open.MapPost("/forgot-password", ForgotPassword);
        open.MapPost("/reset-password", ResetPassword);
    }

    /// <summary>Who is signed in, plus the CSRF token for that identity. Fetch again after signing in or out.</summary>
    private static async Task<SessionResponse> GetSession(
        HttpContext http, IAntiforgery antiforgery, AppDbContext db, CancellationToken cancellationToken)
    {
        SessionUser? user = null;
        if (http.User.Identity?.IsAuthenticated == true)
        {
            var id = http.User.GetUserId();
            user = await db.Users.Where(u => u.Id == id)
                .Select(u => new SessionUser(u.Email!, false, u.Profile.OnboardedAt != null))
                .SingleOrDefaultAsync(cancellationToken);
            user = user is null ? null : user with { IsAdmin = http.User.IsInRole(Roles.Admin) };
        }

        return new SessionResponse(user, antiforgery.GetAndStoreTokens(http).RequestToken!);
    }

    // The response is the same whether or not the address is already registered.
    private static async Task<IResult> Register(
        RegisterRequest request, UserManager<AppUser> users, AccountEmails emails, TimeProvider time)
    {
        var email = request.Email?.Trim() ?? "";
        var user = new AppUser { UserName = email, Email = email, CreatedAt = time.GetUtcNow() };

        var errors = await ValidatePasswordAsync(users, user, request.Password);
        if (!IsEmail(email))
        {
            errors["email"] = ["Enter a valid email address."];
        }

        if (errors.Count > 0)
        {
            return Results.ValidationProblem(errors);
        }

        var existing = await users.FindByEmailAsync(email);
        if (existing is null)
        {
            try
            {
                var result = await users.CreateAsync(user, request.Password!);
                if (result.Succeeded)
                {
                    await emails.SendConfirmationAsync(user);
                    return Results.Accepted();
                }

                if (!result.Errors.All(e => e.Code.StartsWith("Duplicate", StringComparison.Ordinal)))
                {
                    throw new InvalidOperationException(
                        "Creating the account failed: " + string.Join(", ", result.Errors.Select(e => e.Code)));
                }
            }
            catch (DbUpdateException) when (IsRegistered(users, email))
            {
                // A simultaneous request registered the same address first, and has sent the confirmation.
            }

            return Results.Accepted();
        }

        // Spend the same time as creating an account would.
        users.PasswordHasher.HashPassword(user, request.Password!);
        await emails.SendAlreadyRegisteredAsync(existing);
        return Results.Accepted();
    }

    private static async Task<IResult> ConfirmEmail(ConfirmEmailRequest request, UserManager<AppUser> users)
    {
        var token = AccountEmails.DecodeToken(request.Token);
        var user = await users.FindByIdAsync(request.UserId.ToString());
        if (user is null || token is null || !(await users.ConfirmEmailAsync(user, token)).Succeeded)
        {
            return InvalidLink();
        }

        return Results.NoContent();
    }

    private static async Task<IResult> ResendConfirmation(
        EmailRequest request, UserManager<AppUser> users, AccountEmails emails)
    {
        if (await FindAsync(users, request.Email) is { EmailConfirmed: false } user)
        {
            await emails.SendConfirmationAsync(user);
        }

        return Results.Accepted();
    }

    private static async Task<IResult> Login(
        LoginRequest request, UserManager<AppUser> users, SignInManager<AppUser> signIn)
    {
        var password = request.Password ?? "";
        var user = password.Length > MaxPasswordLength ? null : await FindAsync(users, request.Email);
        if (user is null)
        {
            // Spend the same time as checking a real password would.
            users.PasswordHasher.HashPassword(new AppUser(), "not-a-real-password");
            return InvalidLogin();
        }

        var result = await signIn.CheckPasswordSignInAsync(user, password, lockoutOnFailure: true);
        if (!result.Succeeded)
        {
            return InvalidLogin();
        }

        // Only someone who knows the password learns that the address is unconfirmed.
        if (!user.EmailConfirmed)
        {
            return Results.Problem(
                statusCode: StatusCodes.Status403Forbidden,
                title: "Confirm your email address before signing in.",
                extensions: new Dictionary<string, object?> { ["code"] = "email_not_confirmed" });
        }

        await signIn.SignInAsync(user, isPersistent: request.Remember);
        return Results.NoContent();
    }

    private static async Task<IResult> ForgotPassword(
        EmailRequest request, UserManager<AppUser> users, AccountEmails emails)
    {
        if (await FindAsync(users, request.Email) is { } user)
        {
            await emails.SendPasswordResetAsync(user);
        }

        return Results.Accepted();
    }

    private static async Task<IResult> ResetPassword(ResetPasswordRequest request, UserManager<AppUser> users)
    {
        var token = AccountEmails.DecodeToken(request.Token);
        var user = await users.FindByIdAsync(request.UserId.ToString());
        if (user is null || token is null)
        {
            return InvalidLink();
        }

        var errors = await ValidatePasswordAsync(users, user, request.Password);
        if (errors.Count > 0)
        {
            return Results.ValidationProblem(errors);
        }

        if (!(await users.ResetPasswordAsync(user, token, request.Password!)).Succeeded)
        {
            return InvalidLink();
        }

        // The link was delivered to this address, so it also proves ownership of it.
        user.EmailConfirmed = true;
        user.LockoutEnd = null;
        user.AccessFailedCount = 0;
        await users.UpdateAsync(user);
        return Results.NoContent();
    }

    public static async Task<Dictionary<string, string[]>> ValidatePasswordAsync(
        UserManager<AppUser> users, AppUser user, string? password)
    {
        if (password?.Length > MaxPasswordLength)
        {
            return new() { ["password"] = [$"Use at most {MaxPasswordLength} characters."] };
        }

        foreach (var validator in users.PasswordValidators)
        {
            var result = await validator.ValidateAsync(users, user, password ?? "");
            if (!result.Succeeded)
            {
                return new() { ["password"] = [$"Use at least {SecuritySetup.MinPasswordLength} characters."] };
            }
        }

        return [];
    }

    public static Guid GetUserId(this ClaimsPrincipal principal) =>
        Guid.Parse(principal.FindFirstValue(ClaimTypes.NameIdentifier)!);

    private static async Task<AppUser?> FindAsync(UserManager<AppUser> users, string? email) =>
        string.IsNullOrWhiteSpace(email) ? null : await users.FindByEmailAsync(email.Trim());

    private static bool IsRegistered(UserManager<AppUser> users, string email)
    {
        var normalized = users.NormalizeEmail(email);
        return users.Users.AsNoTracking().Any(u => u.NormalizedEmail == normalized);
    }

    private static bool IsEmail(string email) =>
        email.Length <= 254 && MailAddress.TryCreate(email, out var parsed) && parsed.Address == email;

    private static IResult InvalidLogin() => Results.Problem(
        statusCode: StatusCodes.Status401Unauthorized,
        title: "That email and password don't match, or there were too many attempts. Try again or reset your password.",
        extensions: new Dictionary<string, object?> { ["code"] = "invalid_login" });

    private static IResult InvalidLink() => Results.Problem(
        statusCode: StatusCodes.Status400BadRequest,
        title: "This link has expired or was already used. Request a new one.",
        extensions: new Dictionary<string, object?> { ["code"] = "invalid_link" });
}
