using System.Security.Claims;
using System.Text.Json;
using FullStackInterview.Domain.Questions;
using FullStackInterview.Infrastructure.Data;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace FullStackInterview.Api.Features;

public sealed record AdminQuestionFilter(string? Q, string? Track, Named<QuestionStatus>? Status, int? Page);
public sealed record AdminQuestionRow(
    string Key, string Title, string Track, string Topic, QuestionOrigin Origin,
    int? PublishedVersion, int? OpenVersion, QuestionStatus? OpenStatus);
public sealed record AdminEvent(string Action, string? By, DateTimeOffset At);
public sealed record AdminVersion(
    int Number, QuestionStatus Status, int Revision, QuestionInput Content, IReadOnlyList<AdminEvent> Events);
public sealed record AdminQuestion(string Key, IReadOnlyList<AdminVersion> Versions);
public sealed record CreateQuestionRequest(string? Key, QuestionInput? Content);
public sealed record EditVersionRequest(int Revision, QuestionInput? Content);
public sealed record ChangeStatusRequest(int Revision, QuestionStatus? Status, string[]? Checks);

/// <summary>Authoring and moderation. These responses contain answer keys, so the whole group is for administrators.</summary>
public static class AdminQuestionEndpoints
{
    /// <summary>What a person confirms before publishing. The plan calls a question reviewed only after all of these.</summary>
    public static readonly string[] ReviewChecks = ["correct", "explanation", "difficulty", "original", "environment"];

    public static void MapAdminQuestionEndpoints(this RouteGroupBuilder admin)
    {
        var questions = admin.MapGroup("/questions");
        questions.MapGet("", List);
        questions.MapPost("", Create);
        questions.MapPost("/import", Import).WithMetadata(new RequestSizeLimitAttribute(5 * 1024 * 1024));
        questions.MapGet("/{key}", Get);
        questions.MapPost("/{key}/versions", AddVersion);
        questions.MapPut("/{key}/versions/{number:int}", Edit);
        questions.MapPost("/{key}/versions/{number:int}/status", ChangeStatus);
    }

    private static async Task<PagedResponse<AdminQuestionRow>> List(
        [AsParameters] AdminQuestionFilter filter, AppDbContext db, CancellationToken cancellationToken)
    {
        var query = db.Questions.AsNoTracking();
        foreach (var word in Paging.Words(filter.Q))
        {
            query = query.Where(q => q.Key.Contains(word) || q.Versions.Any(v => v.SearchText.Contains(word)));
        }

        if (!string.IsNullOrEmpty(filter.Track))
        {
            query = query.Where(q => q.Versions.OrderByDescending(v => v.Number).First().Topic!.Skill!.Slug == filter.Track);
        }

        // "Archived" means that nothing is live or in progress, not that some old version was replaced.
        query = filter.Status?.Value switch
        {
            null => query,
            QuestionStatus.Archived => query.Where(q => q.Versions.All(v => v.Status == QuestionStatus.Archived)),
            { } status => query.Where(q => q.Versions.Any(v => v.Status == status)),
        };

        return await query.OrderBy(q => q.Key).Select(q => new
        {
            q.Key,
            Latest = q.Versions.OrderByDescending(v => v.Number)
                .Select(v => new { v.Title, Track = v.Topic!.Skill!.Slug, Topic = v.Topic!.Name, v.Origin }).First(),
            Published = q.Versions.Where(v => v.Status == QuestionStatus.Published).Select(v => (int?)v.Number).FirstOrDefault(),
            Open = q.Versions.Where(v => v.Status == QuestionStatus.Draft || v.Status == QuestionStatus.InReview)
                .Select(v => new { v.Number, v.Status }).FirstOrDefault(),
        }).ToPageAsync(filter.Page, q => new AdminQuestionRow(
            q.Key, q.Latest.Title, q.Latest.Track, q.Latest.Topic, q.Latest.Origin,
            q.Published, q.Open?.Number, q.Open?.Status), cancellationToken);
    }

    private static async Task<IResult> Get(string key, AppDbContext db, CancellationToken cancellationToken)
    {
        if (await LoadAsync(db, key, cancellationToken) is not { } question)
        {
            return Results.NotFound();
        }

        var actors = question.Versions.SelectMany(v => v.Events).Select(e => e.ActorId).OfType<Guid>().Distinct().ToList();
        var emails = await db.Users.Where(u => actors.Contains(u.Id))
            .ToDictionaryAsync(u => u.Id, u => u.Email, cancellationToken);
        return Results.Ok(new AdminQuestion(question.Key,
        [
            .. question.Versions.OrderByDescending(v => v.Number).Select(v => new AdminVersion(
                v.Number, v.Status, v.Revision, v.ToInput(),
                [.. v.Events.OrderByDescending(e => e.Id).Select(e => new AdminEvent(
                    e.Action, e.ActorId is { } id ? emails.GetValueOrDefault(id) : null, e.At))])),
        ]));
    }

    private static async Task<IResult> Create(
        CreateQuestionRequest request, ClaimsPrincipal principal, AppDbContext db, TimeProvider time,
        CancellationToken cancellationToken)
    {
        var topics = await db.GetTopicRefsAsync(cancellationToken);
        var content = (request.Content ?? new QuestionInput()).Normalize();
        var errors = content.Validate(topics);
        if (!QuestionInput.IsKey(request.Key))
        {
            errors["key"] = [$"Use up to {QuestionInput.MaxKeyLength} lowercase letters, digits and single hyphens."];
        }
        else if (await db.Questions.AnyAsync(q => q.Key == request.Key, cancellationToken))
        {
            errors["key"] = ["Another question already uses this id."];
        }

        if (errors.Count > 0)
        {
            return Results.ValidationProblem(errors);
        }

        var question = new Question { Key = request.Key! };
        question.AddDraft(content, topics, principal.GetUserId(), time.GetUtcNow());
        db.Questions.Add(question);
        return await SaveAsync(db, cancellationToken);
    }

    /// <summary>Starts a draft from the latest version. The published version stays live until the draft replaces it.</summary>
    private static async Task<IResult> AddVersion(
        string key, ClaimsPrincipal principal, AppDbContext db, TimeProvider time, CancellationToken cancellationToken)
    {
        if (await LoadAsync(db, key, cancellationToken) is not { } question)
        {
            return Results.NotFound();
        }

        if (question.Open is not null)
        {
            return Conflict("This question already has an open version.");
        }

        var topics = await db.GetTopicRefsAsync(cancellationToken);
        var latest = question.Versions.MaxBy(v => v.Number)!;
        question.AddDraft(latest.ToInput(), topics, principal.GetUserId(), time.GetUtcNow());
        return await SaveAsync(db, cancellationToken);
    }

    private static async Task<IResult> Edit(
        string key, int number, EditVersionRequest request, ClaimsPrincipal principal, AppDbContext db,
        TimeProvider time, CancellationToken cancellationToken)
    {
        var question = await LoadAsync(db, key, cancellationToken);
        if (question?.Versions.SingleOrDefault(v => v.Number == number) is not { } version)
        {
            return Results.NotFound();
        }

        if (version.Revision != request.Revision)
        {
            return Stale();
        }

        if (version.Status != QuestionStatus.Draft)
        {
            return Conflict("Only drafts can be edited.");
        }

        var topics = await db.GetTopicRefsAsync(cancellationToken);
        var content = (request.Content ?? new QuestionInput()).Normalize();
        var errors = content.Validate(topics);
        if (errors.Count > 0)
        {
            return Results.ValidationProblem(errors);
        }

        version.Edit(content, topics, principal.GetUserId(), time.GetUtcNow());
        return await SaveAsync(db, cancellationToken);
    }

    private static async Task<IResult> ChangeStatus(
        string key, int number, ChangeStatusRequest request, ClaimsPrincipal principal, AppDbContext db,
        TimeProvider time, CancellationToken cancellationToken)
    {
        var question = await LoadAsync(db, key, cancellationToken);
        if (question?.Versions.SingleOrDefault(v => v.Number == number) is not { } version)
        {
            return Results.NotFound();
        }

        if (version.Revision != request.Revision)
        {
            return Stale();
        }

        if (request.Status is not { } next || !version.CanBecome(next))
        {
            return Conflict("This version can't move to that status.");
        }

        if (next == QuestionStatus.Published && ReviewChecks.Except(request.Checks ?? []).Any())
        {
            return Results.ValidationProblem(new Dictionary<string, string[]>
            {
                ["checks"] = ["Confirm every review check before publishing."],
            });
        }

        var (actor, now) = (principal.GetUserId(), time.GetUtcNow());
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        if (next == QuestionStatus.Published && question.Published is { } previous)
        {
            // Saved first, because the database allows only one published version at any moment.
            previous.Become(QuestionStatus.Archived, actor, now);
            if (await SaveAsync(db, cancellationToken) is IStatusCodeHttpResult { StatusCode: StatusCodes.Status409Conflict } conflict)
            {
                return (IResult)conflict;
            }
        }

        version.Become(next, actor, now);
        var result = await SaveAsync(db, cancellationToken);
        if (result is not IStatusCodeHttpResult { StatusCode: StatusCodes.Status409Conflict })
        {
            await transaction.CommitAsync(cancellationToken);
        }

        return result;
    }

    private static async Task<IResult> Import(
        JsonElement body, bool dryRun, ClaimsPrincipal principal, AppDbContext db, TimeProvider time,
        CancellationToken cancellationToken)
    {
        try
        {
            var report = await QuestionImporter.ImportAsync(
                db, [new ImportFile("File", body)], dryRun, principal.GetUserId(), time.GetUtcNow(), cancellationToken);
            return Results.Json(report, statusCode: report.Errors.Count > 0
                ? StatusCodes.Status422UnprocessableEntity
                : StatusCodes.Status200OK);
        }
        catch (DbUpdateException)
        {
            return Conflict("Someone changed these questions during the import. Nothing was imported. Try again.");
        }
    }

    private static Task<Question?> LoadAsync(AppDbContext db, string key, CancellationToken cancellationToken) =>
        db.Questions.Include(q => q.Versions).ThenInclude(v => v.Topic)
            .Include(q => q.Versions).ThenInclude(v => v.Events).AsSplitQuery()
            .SingleOrDefaultAsync(q => q.Key == key, cancellationToken);

    /// <summary>Concurrency tokens and unique indexes turn simultaneous changes into a conflict.</summary>
    private static async Task<IResult> SaveAsync(AppDbContext db, CancellationToken cancellationToken)
    {
        try
        {
            await db.SaveChangesAsync(cancellationToken);
            return Results.NoContent();
        }
        catch (DbUpdateException)
        {
            return Stale();
        }
    }

    private static IResult Stale() => Conflict("Someone changed this question after you opened it. Reload to see the latest version.");

    private static IResult Conflict(string title) => Results.Problem(statusCode: StatusCodes.Status409Conflict, title: title);
}
