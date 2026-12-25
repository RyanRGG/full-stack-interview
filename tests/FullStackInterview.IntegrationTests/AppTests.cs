using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using FullStackInterview.Api;
using FullStackInterview.Infrastructure.Data;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Routing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using static FullStackInterview.IntegrationTests.ApiClient;

namespace FullStackInterview.IntegrationTests;

public sealed class SqliteAppTests(SqliteFixture fixture) : AppTests(fixture), IClassFixture<SqliteFixture>;

public sealed class PostgresAppTests : AppTests, IClassFixture<PostgresFixture>
{
    public PostgresAppTests(PostgresFixture fixture) : base(fixture) => PostgresFixture.SkipWithoutServer();
}

/// <summary>Every test here runs once per database provider.</summary>
public abstract class AppTests(AppFixture fixture)
{
    private TestApp App => fixture.App;
    private ApiClient NewClient() => new(App);

    private static object Preferences(string level = "senior", string[]? skills = null, int goal = 180) => new
    {
        targetLevel = level,
        skills = skills ?? ["sql", "csharp-dotnet"],
        interviewDate = DateTime.UtcNow.AddDays(30).ToString("yyyy-MM-dd"),
        weeklyGoalMinutes = goal,
    };

    private static async Task<JsonElement> ReadAsync(HttpResponseMessage response) =>
        await response.Content.ReadFromJsonAsync<JsonElement>();

    [Fact]
    public async Task Preferences_and_session_survive_a_restart()
    {
        var client = NewClient();
        var email = await client.SignUpAsync();
        Assert.False((await client.SessionAsync()).GetProperty("user").GetProperty("onboarded").GetBoolean());
        await Expect(HttpStatusCode.OK, client.PutAsync("/api/profile", Preferences()));

        var restarted = new ApiClient(fixture.StartApp(), client.Cookies);

        var user = (await restarted.SessionAsync()).GetProperty("user");
        Assert.Equal(email, user.GetProperty("email").GetString());
        Assert.True(user.GetProperty("onboarded").GetBoolean());
        var profile = await restarted.Http.GetFromJsonAsync<JsonElement>("/api/profile", TestContext.Current.CancellationToken);
        Assert.Equal("senior", profile.GetProperty("targetLevel").GetString());
        Assert.Equal(180, profile.GetProperty("weeklyGoalMinutes").GetInt32());
        Assert.Equal(["csharp-dotnet", "sql"], profile.GetProperty("skills").EnumerateArray().Select(s => s.GetString()));
    }

    [Fact]
    public async Task Only_the_listed_endpoints_are_public()
    {
        var open = App.Services.GetRequiredService<EndpointDataSource>().Endpoints.OfType<RouteEndpoint>()
            .Where(e => e.RoutePattern.RawText!.StartsWith("/api", StringComparison.Ordinal))
            .Where(e => e.Metadata.GetMetadata<IAuthorizeData>() is null || e.Metadata.GetMetadata<IAllowAnonymous>() is not null)
            .Select(e => e.RoutePattern.RawText).Order(StringComparer.Ordinal);
        string[] expected =
        [
            "/api/auth/confirm-email", "/api/auth/forgot-password", "/api/auth/login", "/api/auth/register",
            "/api/auth/resend-confirmation", "/api/auth/reset-password", "/api/auth/session", "/api/{**path}",
        ];
        Assert.Equal(expected, open);

        foreach (var path in new[] { "/api/profile", "/api/skills", "/api/questions", "/api/admin/questions", "/api/account/export", "/api/admin/summary" })
        {
            await Expect(HttpStatusCode.Unauthorized, NewClient().Http.GetAsync(path, TestContext.Current.CancellationToken));
        }
    }

    [Fact]
    public async Task Learners_see_and_change_only_their_own_data()
    {
        var (alice, bob) = (NewClient(), NewClient());
        await alice.SignUpAsync();
        var bobEmail = await bob.SignUpAsync();
        await Expect(HttpStatusCode.OK, alice.PutAsync("/api/profile", Preferences("staff", ["sql"])));
        await Expect(HttpStatusCode.OK, bob.PutAsync("/api/profile", Preferences("junior", ["javascript"])));

        var profile = await alice.Http.GetFromJsonAsync<JsonElement>("/api/profile", TestContext.Current.CancellationToken);
        Assert.Equal("staff", profile.GetProperty("targetLevel").GetString());
        var export = await alice.Http.GetStringAsync("/api/account/export", TestContext.Current.CancellationToken);
        Assert.Contains("\"sql\"", export);
        Assert.DoesNotContain(bobEmail, export);
        Assert.DoesNotContain("hash", export, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task Invalid_preferences_are_rejected_by_field()
    {
        var client = NewClient();
        await client.SignUpAsync();
        var response = await Expect(HttpStatusCode.BadRequest,
            client.PutAsync("/api/profile", new { targetLevel = (string?)null, skills = new[] { "cobol" }, weeklyGoalMinutes = 1 }));

        var errors = (await ReadAsync(response)).GetProperty("errors");
        Assert.Equal(["skills", "targetLevel", "weeklyGoalMinutes"], errors.EnumerateObject().Select(e => e.Name).Order());
        await Expect(HttpStatusCode.BadRequest, client.PutAsync("/api/profile", Preferences("wizard")));
        Assert.False((await client.SessionAsync()).GetProperty("user").GetProperty("onboarded").GetBoolean());
    }

    [Fact]
    public async Task Admin_access_comes_only_from_the_operator_command()
    {
        var client = NewClient();
        var email = NewEmail();
        await Expect(HttpStatusCode.Accepted, client.PostAsync("/api/auth/register",
            new { email, password = Password, isAdmin = true, role = "Admin", roles = new[] { "Admin" } }));
        await using (var scope = App.Services.CreateAsyncScope())
        {
            Assert.Equal(1, await AdminCommands.SetAdminAsync(scope.ServiceProvider, email, grant: true)); // Unconfirmed.
        }

        await Expect(HttpStatusCode.NoContent,
            client.PostAsync("/api/auth/confirm-email", Link((await App.Email.WaitAsync(email)).Body)));
        await Expect(HttpStatusCode.NoContent, client.LoginAsync(email));
        await Expect(HttpStatusCode.Forbidden, client.Http.GetAsync("/api/admin/summary", TestContext.Current.CancellationToken));

        await SetAdmin(true);
        await Expect(HttpStatusCode.NoContent, client.LoginAsync(email));
        Assert.True((await client.SessionAsync()).GetProperty("user").GetProperty("isAdmin").GetBoolean());
        var summary = await client.Http.GetFromJsonAsync<JsonElement>("/api/admin/summary", TestContext.Current.CancellationToken);
        Assert.Equal(4, summary.GetProperty("published").GetArrayLength());

        await SetAdmin(false);
        await Expect(HttpStatusCode.Unauthorized, client.Http.GetAsync("/api/admin/summary", TestContext.Current.CancellationToken));

        async Task SetAdmin(bool grant)
        {
            await using var scope = App.Services.CreateAsyncScope();
            Assert.Equal(0, await AdminCommands.SetAdminAsync(scope.ServiceProvider, email, grant));
        }
    }

    [Fact]
    public async Task Changes_without_a_csrf_token_are_refused()
    {
        var client = NewClient();
        var email = await client.SignUpAsync();
        var cancel = TestContext.Current.CancellationToken;

        await Expect(HttpStatusCode.BadRequest, client.Http.PutAsJsonAsync("/api/profile", Preferences(), cancel));
        await Expect(HttpStatusCode.BadRequest, client.Http.PostAsync("/api/auth/logout", null, cancel));
        await Expect(HttpStatusCode.BadRequest,
            NewClient().Http.PostAsJsonAsync("/api/auth/login", new { email, password = Password }, cancel));
        Assert.Equal(email, (await client.SessionAsync()).GetProperty("user").GetProperty("email").GetString());
    }

    [Fact]
    public async Task Sign_in_needs_a_confirmed_email_and_the_right_password()
    {
        var client = NewClient();
        var email = NewEmail();
        await Expect(HttpStatusCode.Accepted, client.PostAsync("/api/auth/register", new { email, password = Password }));

        await Expect(HttpStatusCode.Forbidden, client.LoginAsync(email));
        await Expect(HttpStatusCode.Unauthorized, client.LoginAsync(email, "wrong password"));
        await Expect(HttpStatusCode.Unauthorized, client.LoginAsync(NewEmail()));

        await Expect(HttpStatusCode.Accepted, client.PostAsync("/api/auth/resend-confirmation", new { email }));
        var link = Link((await App.Email.WaitAsync(email, 2)).Body);
        await Expect(HttpStatusCode.BadRequest, client.PostAsync("/api/auth/confirm-email", link with { Token = "bm9wZQ" }));
        await Expect(HttpStatusCode.NoContent, client.PostAsync("/api/auth/confirm-email", link));
        await Expect(HttpStatusCode.NoContent, client.LoginAsync(email));

        await Expect(HttpStatusCode.NoContent, client.PostAsync("/api/auth/logout"));
        Assert.Equal(JsonValueKind.Null, (await client.SessionAsync()).GetProperty("user").ValueKind);
        await Expect(HttpStatusCode.Unauthorized, client.Http.GetAsync("/api/profile", TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task Repeated_wrong_passwords_lock_the_account()
    {
        var client = NewClient();
        var email = await client.SignUpAsync();
        for (var i = 0; i < 8; i++)
        {
            await Expect(HttpStatusCode.Unauthorized, NewClient().LoginAsync(email, "wrong password"));
        }

        await Expect(HttpStatusCode.Unauthorized, NewClient().LoginAsync(email));
    }

    [Fact]
    public async Task Registration_validates_input_and_does_not_reveal_existing_accounts()
    {
        var client = NewClient();
        var response = await Expect(HttpStatusCode.BadRequest,
            client.PostAsync("/api/auth/register", new { email = "not-an-email", password = "short" }));
        Assert.Equal(["email", "password"],
            (await ReadAsync(response)).GetProperty("errors").EnumerateObject().Select(e => e.Name).Order());

        var email = await client.SignUpAsync();
        var other = NewClient();
        await Expect(HttpStatusCode.Accepted,
            other.PostAsync("/api/auth/register", new { email = email.ToUpperInvariant(), password = "a different password" }));
        Assert.Contains("already has an account", (await App.Email.WaitAsync(email, 2)).Body);
        await Expect(HttpStatusCode.Unauthorized, other.LoginAsync(email, "a different password"));
    }

    [Fact]
    public async Task Simultaneous_registrations_create_one_account()
    {
        var email = NewEmail();
        await Task.WhenAll(Enumerable.Range(0, 5).Select(_ => Expect(HttpStatusCode.Accepted,
            NewClient().PostAsync("/api/auth/register", new { email, password = Password }))));

        await using var scope = App.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        Assert.Equal(1, await db.Users.CountAsync(u => u.Email == email, TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task Password_reset_works_once_and_ends_other_sessions()
    {
        var client = NewClient();
        var email = await client.SignUpAsync();
        var anonymous = NewClient();
        var unknown = NewEmail();
        await Expect(HttpStatusCode.Accepted, anonymous.PostAsync("/api/auth/forgot-password", new { email = unknown }));
        await Expect(HttpStatusCode.Accepted, anonymous.PostAsync("/api/auth/forgot-password", new { email }));
        var link = Link((await App.Email.WaitAsync(email, 2)).Body);
        Assert.Equal(0, App.Email.CountFor(unknown));

        object Reset(string password) => new { link.UserId, link.Token, password };
        await Expect(HttpStatusCode.BadRequest, anonymous.PostAsync("/api/auth/reset-password", Reset("short")));
        await Expect(HttpStatusCode.NoContent, anonymous.PostAsync("/api/auth/reset-password", Reset("brand new password")));
        await Expect(HttpStatusCode.BadRequest, anonymous.PostAsync("/api/auth/reset-password", Reset("another password")));

        await Expect(HttpStatusCode.Unauthorized, client.Http.GetAsync("/api/profile", TestContext.Current.CancellationToken));
        await Expect(HttpStatusCode.Unauthorized, anonymous.LoginAsync(email));
        await Expect(HttpStatusCode.NoContent, anonymous.LoginAsync(email, "brand new password"));
    }

    [Fact]
    public async Task Changing_the_password_keeps_this_session_and_ends_others()
    {
        var (here, elsewhere) = (NewClient(), NewClient());
        var email = await here.SignUpAsync();
        await Expect(HttpStatusCode.NoContent, elsewhere.LoginAsync(email));

        await Expect(HttpStatusCode.BadRequest,
            here.PostAsync("/api/account/password", new { currentPassword = "wrong password", password = "brand new password" }));
        await Expect(HttpStatusCode.NoContent,
            here.PostAsync("/api/account/password", new { currentPassword = Password, password = "brand new password" }));

        var cancel = TestContext.Current.CancellationToken;
        await Expect(HttpStatusCode.OK, here.Http.GetAsync("/api/profile", cancel));
        await Expect(HttpStatusCode.Unauthorized, elsewhere.Http.GetAsync("/api/profile", cancel));

        await Expect(HttpStatusCode.NoContent, elsewhere.LoginAsync(email, "brand new password"));
        await Expect(HttpStatusCode.NoContent, here.PostAsync("/api/account/sign-out-others"));
        await Expect(HttpStatusCode.OK, here.Http.GetAsync("/api/profile", cancel));
        await Expect(HttpStatusCode.Unauthorized, elsewhere.Http.GetAsync("/api/profile", cancel));
    }

    [Fact]
    public async Task Deleting_an_account_needs_the_password_and_removes_its_data()
    {
        var client = NewClient();
        var email = await client.SignUpAsync();
        await Expect(HttpStatusCode.OK, client.PutAsync("/api/profile", Preferences()));
        await Expect(HttpStatusCode.BadRequest, client.PostAsync("/api/account/delete", new { password = "wrong password" }));

        await using var scope = App.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var cancel = TestContext.Current.CancellationToken;
        var id = await db.Users.Where(u => u.Email == email).Select(u => u.Id).SingleAsync(cancel);

        await Expect(HttpStatusCode.NoContent, client.PostAsync("/api/account/delete", new { password = Password }));

        Assert.False(await db.Users.AnyAsync(u => u.Id == id, cancel));
        Assert.False(await db.Profiles.AnyAsync(p => p.UserId == id, cancel));
        Assert.False(await db.Set<Domain.Profiles.UserSkill>().AnyAsync(s => s.UserId == id, cancel));
        await Expect(HttpStatusCode.Unauthorized, client.LoginAsync(email));
    }

    [Fact]
    public async Task Auth_requests_are_rate_limited()
    {
        var client = new ApiClient(fixture.StartApp(authRequestsPerMinute: 2));
        await Expect(HttpStatusCode.Unauthorized, client.LoginAsync(NewEmail()));
        await Expect(HttpStatusCode.Unauthorized, client.LoginAsync(NewEmail()));
        await Expect(HttpStatusCode.TooManyRequests, client.LoginAsync(NewEmail()));
    }

    [Fact]
    public async Task Seeding_twice_adds_nothing_and_keeps_edits()
    {
        await using var scope = App.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var cancel = TestContext.Current.CancellationToken;
        var topics = await db.Topics.CountAsync(cancel);
        var topic = await db.Topics.SingleAsync(t => t.Slug == "sql-joins", cancel);
        topic.Name = "Joins, edited";
        await db.SaveChangesAsync(cancel);
        db.ChangeTracker.Clear();

        await db.MigrateAndSeedAsync(cancel);

        Assert.Equal(topics, await db.Topics.CountAsync(cancel));
        Assert.Equal("Joins, edited", (await db.Topics.SingleAsync(t => t.Slug == "sql-joins", cancel)).Name);
        Assert.False(db.Database.HasPendingModelChanges());
    }

    [Fact]
    public async Task Health_checks_and_unknown_api_routes_respond()
    {
        var http = NewClient().Http;
        var cancel = TestContext.Current.CancellationToken;
        await Expect(HttpStatusCode.OK, http.GetAsync("/health/live", cancel));
        var ready = await Expect(HttpStatusCode.OK, http.GetAsync("/health/ready", cancel));
        Assert.Contains("frame-ancestors 'none'", ready.Headers.GetValues("Content-Security-Policy").Single());
        await Expect(HttpStatusCode.NotFound, http.GetAsync("/api/nope", cancel));
    }
}
