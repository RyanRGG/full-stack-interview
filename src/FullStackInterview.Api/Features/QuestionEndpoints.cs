using System.Linq.Expressions;
using System.Security.Claims;
using FullStackInterview.Domain.Profiles;
using FullStackInterview.Domain.Questions;
using FullStackInterview.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace FullStackInterview.Api.Features;

public sealed record QuestionFilter(
    string? Q, string? Track, string? Topic, Named<ExperienceLevel>? Level, int? Difficulty,
    Named<QuestionFormat>? Format, Named<SqlDialect>? Dialect, bool? Bookmarked, int? Page);

// What a learner sees before asking for the answer. These types have no place for a key, a reason,
// a rubric or an explanation, so one cannot be sent by mistake.
public sealed record QuestionRow(
    string Key, string Title, string Track, string Topic, string? Subtrack, ExperienceLevel Level, int Difficulty,
    QuestionFormat Format, SqlDialect? Dialect, bool Bookmarked);
public sealed record StudyTopic(string Slug, string Name);
public sealed record StudyQuestion(
    string Key, int Version, string Title, string Track, StudyTopic Topic, string? Subtrack, ExperienceLevel Level,
    int Difficulty, QuestionFormat Format, SqlDialect? Dialect, string? Runtime, string Prompt, string? Hint,
    IReadOnlyList<string> Options, IReadOnlyList<string> Tags, IReadOnlyList<StudyTopic> Prerequisites, bool Bookmarked);

// Sent only by the reveal endpoint.
public sealed record RevealRequest(int Version);
public sealed record RevealedOption(bool Correct, string? Rationale);
public sealed record RevealedReference(string Title, string Url);
public sealed record RevealedAnswer(
    IReadOnlyList<RevealedOption> Options, IReadOnlyList<string> Rubric, string? Answer, string Explanation,
    IReadOnlyList<RevealedReference> References);

public static class QuestionEndpoints
{
    private static readonly Expression<Func<QuestionVersion, bool>> IsPublished = v => v.Status == QuestionStatus.Published;

    public static void MapQuestionEndpoints(this RouteGroupBuilder api)
    {
        var questions = api.MapGroup("/questions").WithTags("Questions");
        questions.MapGet("", List);
        questions.MapGet("/{key}", Get);
        questions.MapPost("/{key}/reveal", Reveal);
        questions.MapPut("/{key}/bookmark", AddBookmark);
        questions.MapDelete("/{key}/bookmark", RemoveBookmark);
    }

    private static async Task<PagedResponse<QuestionRow>> List(
        [AsParameters] QuestionFilter filter, ClaimsPrincipal principal, AppDbContext db,
        CancellationToken cancellationToken)
    {
        var userId = principal.GetUserId();
        var query = db.QuestionVersions.AsNoTracking().Where(IsPublished);
        foreach (var word in Paging.Words(filter.Q))
        {
            query = query.Where(v => v.SearchText.Contains(word));
        }

        if (!string.IsNullOrEmpty(filter.Track))
        {
            query = query.Where(v => v.Topic!.Skill!.Slug == filter.Track);
        }

        if (!string.IsNullOrEmpty(filter.Topic))
        {
            query = query.Where(v => v.Topic!.Slug == filter.Topic);
        }

        if (filter.Level is { } level)
        {
            query = query.Where(v => v.Level == level.Value);
        }

        if (filter.Difficulty is { } difficulty)
        {
            query = query.Where(v => v.Difficulty == difficulty);
        }

        if (filter.Format is { } format)
        {
            query = query.Where(v => v.Format == format.Value);
        }

        if (filter.Dialect is { } dialect)
        {
            query = query.Where(v => v.Dialect == dialect.Value);
        }

        if (filter.Bookmarked == true)
        {
            query = query.Where(v => db.Bookmarks.Any(b => b.UserId == userId && b.QuestionId == v.QuestionId));
        }

        return await query
            .OrderBy(v => v.Topic!.Skill!.SortOrder).ThenBy(v => v.Topic!.SortOrder).ThenBy(v => v.Difficulty)
            .ThenBy(v => v.Question!.Key)
            .Select(v => new QuestionRow(
                v.Question!.Key, v.Title, v.Topic!.Skill!.Slug, v.Topic.Name, v.Topic.Subtrack, v.Level, v.Difficulty,
                v.Format, v.Dialect, db.Bookmarks.Any(b => b.UserId == userId && b.QuestionId == v.QuestionId)))
            .ToPageAsync(filter.Page, row => row, cancellationToken);
    }

    private static async Task<IResult> Get(
        string key, ClaimsPrincipal principal, AppDbContext db, CancellationToken cancellationToken)
    {
        if (await FindPublishedAsync(db, key, cancellationToken) is not { } version)
        {
            return Results.NotFound();
        }

        var topic = version.Topic!;
        var userId = principal.GetUserId();
        var prerequisites = await db.Topics.Where(t => version.Prerequisites.Contains(t.Slug)).OrderBy(t => t.SortOrder)
            .Select(t => new StudyTopic(t.Slug, t.Name)).ToListAsync(cancellationToken);
        return Results.Ok(new StudyQuestion(
            key, version.Number, version.Title, topic.Skill!.Slug, new StudyTopic(topic.Slug, topic.Name), topic.Subtrack,
            version.Level, version.Difficulty, version.Format, version.Dialect, version.Runtime, version.Prompt,
            version.Hint, [.. version.Options.Select(o => o.Text)], version.Tags, prerequisites,
            await db.Bookmarks.AnyAsync(b => b.UserId == userId && b.QuestionId == version.QuestionId, cancellationToken)));
    }

    /// <summary>
    /// Study mode's deliberate reveal. It is a POST so that no link, prefetch or cache can trigger or keep it.
    /// Phase 3 must refuse it while the learner has the question in an open assessment.
    /// </summary>
    private static async Task<IResult> Reveal(
        string key, RevealRequest request, AppDbContext db, CancellationToken cancellationToken)
    {
        if (await FindPublishedAsync(db, key, cancellationToken) is not { } version)
        {
            return Results.NotFound();
        }

        // Option positions could differ between versions.
        if (version.Number != request.Version)
        {
            return Results.Problem(
                statusCode: StatusCodes.Status409Conflict,
                title: "This question was updated while you had it open. Reload to see the new version.");
        }

        return Results.Ok(new RevealedAnswer(
            [.. version.Options.Select(o => new RevealedOption(o.Correct, o.Rationale))],
            [.. version.Rubric.Select(c => c.Text)], version.Answer, version.Explanation,
            [.. version.References.Select(r => new RevealedReference(r.Title, r.Url))]));
    }

    private static async Task<IResult> AddBookmark(
        string key, ClaimsPrincipal principal, AppDbContext db, TimeProvider time, CancellationToken cancellationToken)
    {
        var userId = principal.GetUserId();
        if (await FindPublishedAsync(db, key, cancellationToken) is not { QuestionId: var questionId })
        {
            return Results.NotFound();
        }

        if (!await ExistsAsync())
        {
            db.Bookmarks.Add(new Bookmark { UserId = userId, QuestionId = questionId, CreatedAt = time.GetUtcNow() });
            try
            {
                await db.SaveChangesAsync(cancellationToken);
            }
            catch (DbUpdateException)
            {
                // A double tap can send two requests at once. Either one is enough.
                db.ChangeTracker.Clear();
                if (!await ExistsAsync())
                {
                    throw;
                }
            }
        }

        return Results.NoContent();

        Task<bool> ExistsAsync() =>
            db.Bookmarks.AnyAsync(b => b.UserId == userId && b.QuestionId == questionId, cancellationToken);
    }

    private static async Task<IResult> RemoveBookmark(
        string key, ClaimsPrincipal principal, AppDbContext db, CancellationToken cancellationToken)
    {
        var userId = principal.GetUserId();
        await db.Bookmarks.Where(b => b.UserId == userId && b.Question!.Key == key).ExecuteDeleteAsync(cancellationToken);
        return Results.NoContent();
    }

    private static Task<QuestionVersion?> FindPublishedAsync(
        AppDbContext db, string key, CancellationToken cancellationToken) =>
        db.QuestionVersions.AsNoTracking().Include(v => v.Topic!.Skill).Where(IsPublished)
            .SingleOrDefaultAsync(v => v.Question!.Key == key, cancellationToken);
}
