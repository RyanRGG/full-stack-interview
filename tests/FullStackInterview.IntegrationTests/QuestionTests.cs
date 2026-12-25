using System.Net;
using System.Net.Http.Json;
using System.Runtime.CompilerServices;
using System.Text.Json;
using System.Text.Json.Nodes;
using FullStackInterview.Api;
using FullStackInterview.Domain.Questions;
using FullStackInterview.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using static FullStackInterview.IntegrationTests.ApiClient;

namespace FullStackInterview.IntegrationTests;

public sealed class SqliteQuestionTests(SqliteFixture fixture) : QuestionTests(fixture), IClassFixture<SqliteFixture>;

public sealed class PostgresQuestionTests : QuestionTests, IClassFixture<PostgresFixture>
{
    public PostgresQuestionTests(PostgresFixture fixture) : base(fixture) => PostgresFixture.SkipWithoutServer();
}

/// <summary>Every test here runs once per database provider. Each uses its own copy of the example questions.</summary>
public abstract class QuestionTests(AppFixture fixture)
{
    private static readonly string[] Checks = ["correct", "explanation", "difficulty", "original", "environment"];
    private static CancellationToken Cancel => TestContext.Current.CancellationToken;
    private readonly string _id = Guid.NewGuid().ToString("N")[..8];

    private static string Content([CallerFilePath] string source = "") =>
        Path.GetFullPath(Path.Combine(Path.GetDirectoryName(source)!, "../../content"));

    /// <summary>The example file, with ids and a tag that only this test uses.</summary>
    private JsonObject Example()
    {
        var file = JsonNode.Parse(File.ReadAllText(Path.Combine(Content(), "schema/example.json")))!.AsObject();
        foreach (var question in file["questions"]!.AsArray())
        {
            question!["id"] = $"{question["id"]}-{_id}";
            question["tags"] = new JsonArray($"tag-{_id}");
        }

        return file;
    }

    private JsonObject One(string id, Action<JsonObject>? change = null)
    {
        var file = Example();
        var question = file["questions"]!.AsArray().Single(q => (string?)q!["id"] == Key(id))!.DeepClone().AsObject();
        change?.Invoke(question);
        file["questions"] = new JsonArray(question);
        return file;
    }

    private string Key(string id) => $"{id}-{_id}";

    private async Task<ApiClient> LearnerAsync()
    {
        var client = new ApiClient(fixture.App);
        await client.SignUpAsync();
        return client;
    }

    private async Task<ApiClient> AdminAsync()
    {
        var client = new ApiClient(fixture.App);
        var email = await client.SignUpAsync();
        await using var scope = fixture.App.Services.CreateAsyncScope();
        Assert.Equal(0, await AdminCommands.SetAdminAsync(scope.ServiceProvider, email, grant: true));
        await Expect(HttpStatusCode.NoContent, client.LoginAsync(email));
        return client;
    }

    private static async Task<JsonElement> ImportAsync(
        ApiClient admin, JsonNode file, bool dryRun = false, HttpStatusCode expected = HttpStatusCode.OK)
    {
        var response = await Expect(expected, admin.PostAsync($"/api/admin/questions/import?dryRun={dryRun}", file));
        return await response.Content.ReadFromJsonAsync<JsonElement>(Cancel);
    }

    private static Task<JsonElement> GetAsync(ApiClient client, string path) =>
        client.Http.GetFromJsonAsync<JsonElement>(path, Cancel);

    private static async Task<JsonElement> LatestAsync(ApiClient admin, string key) =>
        (await GetAsync(admin, $"/api/admin/questions/{key}")).GetProperty("versions")[0];

    private static async Task<HttpResponseMessage> MoveAsync(ApiClient admin, string key, string status, string[]? checks = null)
    {
        var latest = await LatestAsync(admin, key);
        return await admin.PostAsync($"/api/admin/questions/{key}/versions/{latest.GetProperty("number").GetInt32()}/status",
            new { revision = latest.GetProperty("revision").GetInt32(), status, checks });
    }

    private static async Task PublishAsync(ApiClient admin, params string[] keys)
    {
        foreach (var key in keys)
        {
            await Expect(HttpStatusCode.NoContent, MoveAsync(admin, key, "inReview"));
            await Expect(HttpStatusCode.NoContent, MoveAsync(admin, key, "published", Checks));
        }
    }

    private static string[] Strings(JsonElement list, string? property = null) =>
        [.. list.EnumerateArray().Select(e => (property is null ? e : e.GetProperty(property)).GetString()!)];

    [Fact]
    public async Task Import_can_be_rehearsed_and_repeated()
    {
        var admin = await AdminAsync();
        var key = Key("example-written");

        var rehearsal = await ImportAsync(admin, Example(), dryRun: true);
        Assert.Equal(4, rehearsal.GetProperty("created").GetArrayLength());
        await Expect(HttpStatusCode.NotFound, admin.Http.GetAsync($"/api/admin/questions/{key}", Cancel));

        Assert.Equal(4, (await ImportAsync(admin, Example())).GetProperty("created").GetArrayLength());
        var again = await ImportAsync(admin, Example());
        Assert.Equal(0, again.GetProperty("created").GetArrayLength());
        Assert.Equal(4, again.GetProperty("unchanged").GetArrayLength());

        var version = Assert.Single((await GetAsync(admin, $"/api/admin/questions/{key}")).GetProperty("versions").EnumerateArray());
        Assert.Equal("draft", version.GetProperty("status").GetString());
        Assert.Equal("imported", Assert.Single(version.GetProperty("events").EnumerateArray()).GetProperty("action").GetString());
    }

    [Fact]
    public async Task Import_reports_every_problem_and_saves_nothing()
    {
        var admin = await AdminAsync();
        var cases = new (string Field, string Source, Action<JsonObject> Break)[]
        {
            ("id", "example-written", q => q["id"] = "Not An Id"),
            ("version", "example-written", q => q["version"] = 2),
            ("version", "example-written", q => q["version"] = "1"),
            ("reviewState", "example-written", q => q["reviewState"] = "published"),
            ("track", "example-written", q => q["track"] = "javascript"),
            ("topic", "example-written", q => q["topic"] = "no-such-topic"),
            ("prerequisites", "example-written", q => q["prerequisites"] = new JsonArray("no-such-topic")),
            ("level", "example-written", q => q["level"] = "wizard"),
            ("difficulty", "example-written", q => q["difficulty"] = 6),
            ("difficulty", "example-written", q => q["difficulty"] = 2.5),
            ("format", "example-written", q => q["format"] = "4"),
            ("dialect", "example-written", q => q.Remove("dialect")),
            ("runtime", "example-multiple-choice", q => q.Remove("runtime")),
            ("dialect", "example-multiple-choice", q => q["dialect"] = "tsql"),
            ("options", "example-written", q => q["options"] = new JsonArray(new JsonObject { ["text"] = "a", ["correct"] = true })),
            ("answer", "example-written", q => q.Remove("answer")),
            ("rubric", "example-written", q => q.Remove("rubric")),
            ("rubric", "example-single-choice", q => q["rubric"] = new JsonArray("a", "b")),
            ("options", "example-single-choice", q => q.Remove("options")),
            ("options", "example-single-choice", q => q["options"]![1]!["correct"] = false),
            ("options", "example-single-choice", q => q["options"]![0]!["correct"] = true),
            ("options", "example-multiple-choice", q => q["options"]![0]!["correct"] = false),
            ("options", "example-multiple-choice", q => q["options"]![2]!["correct"] = true),
            ("prompt", "example-debugging", q => q["prompt"] = "No code here"),
            ("explanation", "example-debugging", q => q["explanation"] = "  "),
            ("title", "example-debugging", q => q["title"] = "bad\u0000title"),
            ("references", "example-debugging", q => q["references"] =
                new JsonArray(new JsonObject { ["title"] = "x", ["url"] = "javascript:alert(1)" })),
            ("status", "example-debugging", q => q["status"] = "published"),
        };
        foreach (var (field, source, change) in cases)
        {
            var report = await ImportAsync(admin, One(source, change), expected: HttpStatusCode.UnprocessableEntity);
            Assert.True(Strings(report.GetProperty("errors"), "field").Contains(field), $"{field}: {report}");
        }

        // One bad entry stops the good ones, and every bad entry is reported.
        var file = Example();
        file["questions"]![0]!["difficulty"] = 0;
        file["questions"]![1]!["topic"] = "nope";
        file["questions"]!.AsArray().Add(file["questions"]![2]!.DeepClone());
        var mixed = await ImportAsync(admin, file, expected: HttpStatusCode.UnprocessableEntity);
        Assert.Equal(["difficulty", "topic", "track", "id"],
            Strings(mixed.GetProperty("errors"), "field").Append("track").Distinct().OrderBy(f => Array.IndexOf(["difficulty", "topic", "track", "id"], f)));
        await ImportAsync(admin, new JsonObject { ["schemaVersion"] = 2 }, expected: HttpStatusCode.UnprocessableEntity);
        await ImportAsync(admin, new JsonArray(), expected: HttpStatusCode.UnprocessableEntity);

        await using var scope = fixture.App.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        Assert.False(await db.Questions.AnyAsync(q => q.Key.EndsWith(_id), Cancel));
    }

    [Fact]
    public async Task Import_adds_the_next_version_but_never_replaces_one()
    {
        var admin = await AdminAsync();
        var key = Key("example-written");
        await ImportAsync(admin, One("example-written"));

        var changed = await ImportAsync(admin, One("example-written", q => q["title"] = "Changed"), expected: HttpStatusCode.UnprocessableEntity);
        Assert.Equal(["version"], Strings(changed.GetProperty("errors"), "field"));
        JsonObject Second() => One("example-written", q => (q["version"], q["title"]) = (2, "Changed"));
        var early = await ImportAsync(admin, Second(), expected: HttpStatusCode.UnprocessableEntity);
        Assert.Contains("still open", early.GetProperty("errors")[0].GetProperty("message").GetString());

        await PublishAsync(admin, key);
        Assert.Equal([key], Strings((await ImportAsync(admin, Second())).GetProperty("newVersions")));
        var learner = await LearnerAsync();
        Assert.Equal(1, (await GetAsync(learner, $"/api/questions/{key}")).GetProperty("version").GetInt32());
    }

    [Fact]
    public async Task Learners_cannot_reach_unpublished_questions_or_admin_functions()
    {
        var (admin, learner) = (await AdminAsync(), await LearnerAsync());
        var key = Key("example-single-choice");
        await ImportAsync(admin, Example());

        async Task ExpectHidden()
        {
            await Expect(HttpStatusCode.NotFound, learner.Http.GetAsync($"/api/questions/{key}", Cancel));
            await Expect(HttpStatusCode.NotFound, learner.PostAsync($"/api/questions/{key}/reveal", new { version = 1 }));
            await Expect(HttpStatusCode.NotFound, learner.PutAsync($"/api/questions/{key}/bookmark", new { }));
            Assert.Equal(0, (await GetAsync(learner, $"/api/questions?q=tag-{_id}")).GetProperty("total").GetInt32());
        }

        await ExpectHidden();
        await Expect(HttpStatusCode.NoContent, MoveAsync(admin, key, "inReview"));
        await ExpectHidden();
        await Expect(HttpStatusCode.NoContent, MoveAsync(admin, key, "published", Checks));
        await Expect(HttpStatusCode.OK, learner.Http.GetAsync($"/api/questions/{key}", Cancel));
        await Expect(HttpStatusCode.NoContent, MoveAsync(admin, key, "archived"));
        await ExpectHidden();

        var path = $"/api/admin/questions/{key}";
        await Expect(HttpStatusCode.Forbidden, learner.Http.GetAsync("/api/admin/questions", Cancel));
        await Expect(HttpStatusCode.Forbidden, learner.Http.GetAsync(path, Cancel));
        await Expect(HttpStatusCode.Forbidden, learner.PostAsync("/api/admin/questions", new { }));
        await Expect(HttpStatusCode.Forbidden, learner.PostAsync("/api/admin/questions/import?dryRun=true", Example()));
        await Expect(HttpStatusCode.Forbidden, learner.PostAsync($"{path}/versions"));
        await Expect(HttpStatusCode.Forbidden, learner.PutAsync($"{path}/versions/1", new { revision = 1 }));
        await Expect(HttpStatusCode.Forbidden, learner.PostAsync($"{path}/versions/1/status", new { revision = 1, status = "archived" }));
        await Expect(HttpStatusCode.Unauthorized, new ApiClient(fixture.App).Http.GetAsync($"/api/questions/{key}", Cancel));
    }

    [Fact]
    public async Task Answers_leave_the_server_only_through_the_reveal()
    {
        var (admin, learner) = (await AdminAsync(), await LearnerAsync());
        await ImportAsync(admin, Example());
        string[] keys = [Key("example-single-choice"), Key("example-multiple-choice"), Key("example-debugging"), Key("example-written")];
        await PublishAsync(admin, keys);

        string[] paths = ["/api/questions", $"/api/questions?q=tag-{_id}", "/api/skills", "/api/account/export", .. keys.Select(k => $"/api/questions/{k}")];
        foreach (var path in paths)
        {
            var body = await learner.Http.GetStringAsync(path, Cancel);
            Assert.DoesNotContain("SECRET", body);
            Assert.DoesNotContain("\"correct\"", body);
            Assert.DoesNotContain("\"rubric\"", body);
        }

        // A search must not confirm what a hidden answer or hint says.
        foreach (var word in new[] { "fixture-secret-explanation", "fixture-secret-answer", "fixture-secret-rubric", "fixture-hint" })
        {
            Assert.Equal(0, (await GetAsync(learner, $"/api/questions?q={word}")).GetProperty("total").GetInt32());
        }

        await Expect(HttpStatusCode.Conflict, learner.PostAsync($"/api/questions/{keys[0]}/reveal", new { version = 2 }));
        await Expect(HttpStatusCode.NotFound, learner.Http.GetAsync($"/api/questions/{keys[0]}/reveal", Cancel));
        var response = await Expect(HttpStatusCode.OK, learner.PostAsync($"/api/questions/{keys[0]}/reveal", new { version = 1 }));
        Assert.True(response.Headers.CacheControl!.NoStore);
        var answer = await response.Content.ReadFromJsonAsync<JsonElement>(Cancel);
        Assert.Equal([false, true], answer.GetProperty("options").EnumerateArray().Select(o => o.GetProperty("correct").GetBoolean()));
        Assert.Contains("SECRET", answer.GetProperty("explanation").GetString());
        var written = await learner.PostAsync($"/api/questions/{keys[3]}/reveal", new { version = 1 });
        Assert.Contains("FIXTURE-SECRET-RUBRIC", await written.Content.ReadAsStringAsync(Cancel));
    }

    [Fact]
    public async Task Publishing_an_update_keeps_the_old_version_unchanged()
    {
        var (admin, learner) = (await AdminAsync(), await LearnerAsync());
        var key = Key("example-written");
        var path = $"/api/admin/questions/{key}";
        await ImportAsync(admin, One("example-written"));
        await PublishAsync(admin, key);
        var before = (await LatestAsync(admin, key)).GetProperty("content").ToString();

        await Expect(HttpStatusCode.NoContent, admin.PostAsync($"{path}/versions"));
        await Expect(HttpStatusCode.Conflict, admin.PostAsync($"{path}/versions"));
        var draft = await LatestAsync(admin, key);
        var content = JsonNode.Parse(draft.GetProperty("content").GetRawText())!;
        content["title"] = "Second title";
        await Expect(HttpStatusCode.NoContent, admin.PutAsync($"{path}/versions/2", new { revision = 1, content }));
        Assert.Contains("Example fixture", (await GetAsync(learner, $"/api/questions/{key}")).GetProperty("title").GetString());

        await PublishAsync(admin, key);

        var live = await GetAsync(learner, $"/api/questions/{key}");
        Assert.Equal((2, "Second title"), (live.GetProperty("version").GetInt32(), live.GetProperty("title").GetString()));
        var versions = (await GetAsync(admin, path)).GetProperty("versions");
        Assert.Equal(["published", "archived"], Strings(versions, "status"));
        Assert.Equal(before, versions[1].GetProperty("content").ToString());
        Assert.Equal(["published", "submitted", "edited", "created"], Strings(versions[0].GetProperty("events"), "action"));
        Assert.Contains("@example.com", versions[0].GetProperty("events")[0].GetProperty("by").GetString());
        foreach (var number in new[] { 1, 2 })
        {
            var revision = versions[2 - number].GetProperty("revision").GetInt32();
            await Expect(HttpStatusCode.Conflict, admin.PutAsync($"{path}/versions/{number}", new { revision, content }));
        }
    }

    [Fact]
    public async Task Publishing_needs_review_every_check_and_the_version_that_was_read()
    {
        var admin = await AdminAsync();
        var key = Key("example-written");
        var path = $"/api/admin/questions/{key}/versions/1/status";
        await ImportAsync(admin, One("example-written"));

        await Expect(HttpStatusCode.Conflict, MoveAsync(admin, key, "published", Checks)); // Still a draft.
        await Expect(HttpStatusCode.NoContent, MoveAsync(admin, key, "inReview"));
        await Expect(HttpStatusCode.BadRequest, MoveAsync(admin, key, "published"));
        await Expect(HttpStatusCode.BadRequest, MoveAsync(admin, key, "published", Checks[1..]));
        await Expect(HttpStatusCode.Conflict, admin.PostAsync(path, new { revision = 1, status = "published", checks = Checks }));

        // Two reviewers at once: one decision wins.
        var results = await Task.WhenAll(
            admin.PostAsync(path, new { revision = 2, status = "published", checks = Checks }),
            admin.PostAsync(path, new { revision = 2, status = "draft" }));
        Assert.Equal([HttpStatusCode.NoContent, HttpStatusCode.Conflict], results.Select(r => r.StatusCode).Order());
    }

    [Fact]
    public async Task Admins_can_write_a_question_in_the_app()
    {
        var admin = await AdminAsync();
        var content = One("example-single-choice")["questions"]![0]!.AsObject();
        foreach (var name in new[] { "id", "version", "track", "reviewState" })
        {
            content.Remove(name);
        }

        var key = $"written-here-{_id}";
        await Expect(HttpStatusCode.NoContent, admin.PostAsync("/api/admin/questions", new { key, content }));
        Assert.Equal("draft", (await LatestAsync(admin, key)).GetProperty("status").GetString());

        content["title"] = "";
        var response = await Expect(HttpStatusCode.BadRequest, admin.PostAsync("/api/admin/questions", new { key, content }));
        var errors = (await response.Content.ReadFromJsonAsync<JsonElement>(Cancel)).GetProperty("errors");
        Assert.Equal(["key", "title"], errors.EnumerateObject().Select(e => e.Name).Order());
        await Expect(HttpStatusCode.BadRequest, admin.PostAsync("/api/admin/questions"));

        var rows = await GetAsync(admin, $"/api/admin/questions?q={key}&status=draft&track=javascript");
        Assert.Equal([key], Strings(rows.GetProperty("items"), "key"));
        Assert.Equal(0, (await GetAsync(admin, $"/api/admin/questions?q={key}&status=archived")).GetProperty("total").GetInt32());
    }

    [Fact]
    public async Task Learners_can_filter_and_search()
    {
        var (admin, learner) = (await AdminAsync(), await LearnerAsync());
        await ImportAsync(admin, Example());
        var (single, multiple, debugging, written) =
            (Key("example-single-choice"), Key("example-multiple-choice"), Key("example-debugging"), Key("example-written"));
        await PublishAsync(admin, single, multiple, debugging, written);

        var cases = new (string Query, string[] Expected)[]
        {
            ("", [debugging, single, multiple, written]), // Track order.
            ("&track=sql", [written]),
            ("&topic=csharp-async", [debugging]),
            ("&level=mid", [multiple]),
            ("&difficulty=5", [written]),
            ("&format=singleChoice", [single]),
            ("&dialect=postgresql", [written]),
            ("&dialect=tsql", []),
            ("&level=staff&track=javascript", []),
            ("&bookmarked=true", []),
        };
        foreach (var (query, expected) in cases)
        {
            var page = await GetAsync(learner, $"/api/questions?q=TAG-{_id}{query}");
            Assert.Equal(expected, Strings(page.GetProperty("items"), "key"));
            Assert.Equal(expected.Length, page.GetProperty("total").GetInt32());
        }

        Assert.Equal([written], Strings((await GetAsync(learner, $"/api/questions?q=LEFT%20tag-{_id}%20join")).GetProperty("items"), "key"));
        foreach (var odd in new[] { "%25", "_", "'%3B--", "%5C", "%00" })
        {
            await Expect(HttpStatusCode.OK, learner.Http.GetAsync($"/api/questions?q={odd}&page=2147483647", Cancel));
        }

        Assert.Equal(0, (await GetAsync(learner, $"/api/questions?q=tag-{_id}%25")).GetProperty("total").GetInt32());
        await Expect(HttpStatusCode.BadRequest, learner.Http.GetAsync("/api/questions?level=wizard", Cancel));
        var topic = (await GetAsync(learner, "/api/skills")).EnumerateArray().SelectMany(s => s.GetProperty("topics").EnumerateArray())
            .Single(t => t.GetProperty("slug").GetString() == "sql-joins");
        Assert.True(topic.GetProperty("questions").GetInt32() >= 1);
    }

    [Fact]
    public async Task Bookmarks_are_private_repeatable_and_deleted_with_the_account()
    {
        var (admin, alice, bob) = (await AdminAsync(), await LearnerAsync(), await LearnerAsync());
        var key = Key("example-written");
        await ImportAsync(admin, One("example-written"));
        await PublishAsync(admin, key);
        var path = $"/api/questions/{key}/bookmark";

        await Task.WhenAll(Enumerable.Range(0, 4).Select(_ => Expect(HttpStatusCode.NoContent, alice.PutAsync(path, new { }))));

        Assert.True((await GetAsync(alice, $"/api/questions/{key}")).GetProperty("bookmarked").GetBoolean());
        Assert.Equal([key], Strings((await GetAsync(alice, "/api/questions?bookmarked=true")).GetProperty("items"), "key"));
        Assert.False((await GetAsync(bob, $"/api/questions/{key}")).GetProperty("bookmarked").GetBoolean());
        await Expect(HttpStatusCode.NoContent, bob.SendAsync(HttpMethod.Delete, path));
        Assert.Contains(key, await alice.Http.GetStringAsync("/api/account/export", Cancel));

        await Expect(HttpStatusCode.NoContent, alice.SendAsync(HttpMethod.Delete, path));
        await Expect(HttpStatusCode.NoContent, alice.SendAsync(HttpMethod.Delete, path));
        Assert.False((await GetAsync(alice, $"/api/questions/{key}")).GetProperty("bookmarked").GetBoolean());

        await Expect(HttpStatusCode.NoContent, alice.PutAsync(path, new { }));
        await Expect(HttpStatusCode.NoContent, alice.PostAsync("/api/account/delete", new { password = Password }));
        await using var scope = fixture.App.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        Assert.False(await db.Bookmarks.AnyAsync(b => b.Question!.Key == key, Cancel));
    }

    [Fact]
    public async Task Deleting_an_administrator_keeps_the_history()
    {
        var admin = await AdminAsync();
        await ImportAsync(admin, One("example-written"));
        await Expect(HttpStatusCode.NoContent, admin.PostAsync("/api/account/delete", new { password = Password }));

        var version = await LatestAsync(await AdminAsync(), Key("example-written"));
        Assert.Equal(JsonValueKind.Null, version.GetProperty("events")[0].GetProperty("by").ValueKind);
    }

    [Fact]
    public async Task The_operator_command_imports_drafts()
    {
        var path = Path.Combine(Path.GetTempPath(), $"fsi-import-{_id}.json");
        await File.WriteAllTextAsync(path, Example().ToJsonString(), Cancel);
        try
        {
            await using var scope = fixture.App.Services.CreateAsyncScope();
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            Assert.Equal(0, await AdminCommands.ImportQuestionsAsync(scope.ServiceProvider, path, dryRun: true));
            Assert.False(await db.Questions.AnyAsync(q => q.Key.EndsWith(_id), Cancel));
            Assert.Equal(0, await AdminCommands.ImportQuestionsAsync(scope.ServiceProvider, path, dryRun: false));
            Assert.Equal(4, await db.QuestionVersions.CountAsync(
                v => v.Question!.Key.EndsWith(_id) && v.Status == QuestionStatus.Draft, Cancel));
            Assert.Equal(1, await AdminCommands.ImportQuestionsAsync(scope.ServiceProvider, path + ".missing", dryRun: false));
        }
        finally
        {
            File.Delete(path);
        }
    }

    /// <summary>The question files are kept out of the public repository, so this skips where they are absent.</summary>
    [Fact]
    public async Task The_question_files_pass_the_import_checks()
    {
        var folder = Path.Combine(Content(), "questions");
        Assert.SkipWhen(!Directory.Exists(folder) || Directory.GetFiles(folder, "*.json").Length == 0,
            "content/questions has no files, so the question bank was not checked.");
        await using var scope = fixture.App.Services.CreateAsyncScope();
        Assert.Equal(0, await AdminCommands.ImportQuestionsAsync(scope.ServiceProvider, folder, dryRun: true));
    }
}
