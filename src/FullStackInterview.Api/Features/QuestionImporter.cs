using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Serialization;
using FullStackInterview.Domain.Questions;
using FullStackInterview.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace FullStackInterview.Api.Features;

public sealed record ImportFile(string Name, JsonElement Content);

public sealed record ImportError(string Location, string? Id, string Field, string Message);

public sealed record ImportReport(
    bool DryRun, IReadOnlyList<string> Created, IReadOnlyList<string> NewVersions, IReadOnlyList<string> Unchanged,
    IReadOnlyList<ImportError> Errors);

/// <summary>One entry of an import file. The format is described in docs/content-format.md.</summary>
public sealed record ImportedQuestion : QuestionInput
{
    public string? Id { get; init; }
    public int? Version { get; init; }
    public string? Track { get; init; }
    public string? ReviewState { get; init; }
}

/// <summary>
/// Adds questions from JSON as drafts. An import is all or nothing, can be repeated safely, and
/// cannot publish.
/// </summary>
public static class QuestionImporter
{
    public const int SchemaVersion = 1;
    public const int MaxQuestions = 500;

    private static readonly JsonSerializerOptions Format = new(JsonSerializerDefaults.Web)
    {
        PropertyNameCaseInsensitive = false,
        NumberHandling = JsonNumberHandling.Strict,
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
        AllowDuplicateProperties = false,

        // Fingerprints leave out absent fields, so adding an optional field later does not change them.
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
    };

    public static async Task<ImportReport> ImportAsync(
        AppDbContext db, IReadOnlyList<ImportFile> files, bool dryRun, Guid? actor, DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        var errors = new List<ImportError>();
        var entries = files.SelectMany(file => Read(file, errors)).ToList();
        if (entries.Count > MaxQuestions)
        {
            errors.Add(new ImportError("", null, "questions", $"Import up to {MaxQuestions} questions at a time."));
            return new ImportReport(dryRun, [], [], [], errors);
        }

        var topics = await db.GetTopicRefsAsync(cancellationToken);
        var keys = entries.Select(e => e.Item.Id).OfType<string>().Distinct().ToList();
        var stored = await db.Questions.Include(q => q.Versions).AsSplitQuery()
            .Where(q => keys.Contains(q.Key)).ToDictionaryAsync(q => q.Key, cancellationToken);

        var (created, newVersions, unchanged) = (new List<string>(), new List<string>(), new List<string>());
        var seen = new HashSet<string>();
        foreach (var (location, item) in entries)
        {
            var before = errors.Count;
            void Error(string field, string message) => errors.Add(new ImportError(location, item.Id, field, message));

            if (!QuestionInput.IsKey(item.Id))
            {
                Error("id", $"Use up to {QuestionInput.MaxKeyLength} lowercase letters, digits and single hyphens.");
            }
            else if (!seen.Add(item.Id!))
            {
                Error("id", "This id appears more than once in the import.");
            }

            if (item.ReviewState != "draft")
            {
                Error("reviewState", "Imported questions must be \"draft\". Review and publish them in the app.");
            }

            if (item.Topic is not null && topics.TryGetValue(item.Topic, out var topic) && topic.Track != item.Track)
            {
                Error("track", $"The topic \"{item.Topic}\" belongs to \"{topic.Track}\".");
            }

            foreach (var (field, messages) in item.Validate(topics))
            {
                Error(field, messages[0]);
            }

            var question = item.Id is null ? null : stored.GetValueOrDefault(item.Id);
            var hash = Convert.ToHexStringLower(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(item, Format)));
            if (question?.Versions.SingleOrDefault(v => v.Number == item.Version) is { } existing)
            {
                if (existing.ImportHash != hash)
                {
                    Error("version", $"Version {item.Version} already exists with different content. " +
                        $"The next version is {question.NextNumber}.");
                }
                else if (errors.Count == before)
                {
                    unchanged.Add(item.Id!);
                }

                continue;
            }

            var next = question?.NextNumber ?? 1;
            if (item.Version != next)
            {
                Error("version", $"The next version is {next}.");
            }
            else if (question?.Open is { } open)
            {
                Error("version", $"Version {open.Number} is still open. Publish or archive it first.");
            }

            if (errors.Count > before)
            {
                continue;
            }

            (question is null ? created : newVersions).Add(item.Id!);
            if (question is null)
            {
                question = new Question { Key = item.Id! };
                db.Questions.Add(question);
            }

            question.AddDraft(item, topics, actor, now, hash);
        }

        if (errors.Count > 0)
        {
            db.ChangeTracker.Clear();
            return new ImportReport(dryRun, [], [], [], errors);
        }

        if (dryRun)
        {
            db.ChangeTracker.Clear();
        }
        else
        {
            await db.SaveChangesAsync(cancellationToken);
        }

        return new ImportReport(dryRun, created, newVersions, unchanged, []);
    }

    /// <summary>Topics that questions may use, by slug.</summary>
    public static Task<Dictionary<string, TopicRef>> GetTopicRefsAsync(
        this AppDbContext db, CancellationToken cancellationToken) =>
        db.Topics.Select(t => new { t.Slug, t.Id, Track = t.Skill!.Slug })
            .ToDictionaryAsync(t => t.Slug, t => new TopicRef(t.Id, t.Track), cancellationToken);

    private static List<(string Location, ImportedQuestion Item)> Read(ImportFile file, List<ImportError> errors)
    {
        var entries = new List<(string, ImportedQuestion)>();
        var root = file.Content;
        if (root.ValueKind != JsonValueKind.Object
            || !root.TryGetProperty("schemaVersion", out var version)
            || version.ValueKind != JsonValueKind.Number || !version.TryGetInt32(out var number) || number != SchemaVersion)
        {
            errors.Add(new ImportError(file.Name, null, "schemaVersion", $"The file needs \"schemaVersion\": {SchemaVersion}."));
            return entries;
        }

        if (!root.TryGetProperty("questions", out var questions) || questions.ValueKind != JsonValueKind.Array)
        {
            errors.Add(new ImportError(file.Name, null, "questions", "The file needs a list of questions."));
            return entries;
        }

        foreach (var name in root.EnumerateObject().Select(p => p.Name).Except(["$schema", "schemaVersion", "questions"]))
        {
            errors.Add(new ImportError(file.Name, null, name, "This field is not part of the format."));
        }

        var index = 0;
        foreach (var element in questions.EnumerateArray())
        {
            var location = $"{file.Name}: question {++index}";
            try
            {
                var item = element.Deserialize<ImportedQuestion>(Format)
                    ?? throw new JsonException("Expected a question.", "$", null, null);
                entries.Add((location, (ImportedQuestion)item.Normalize()));
            }
            catch (JsonException error)
            {
                var id = element.ValueKind == JsonValueKind.Object && element.TryGetProperty("id", out var value)
                    && value.ValueKind == JsonValueKind.String ? value.GetString() : null;
                errors.Add(new ImportError(location, id, error.Path?.TrimStart('$', '.') ?? "",
                    "This field is unknown, repeated or has the wrong type."));
            }
        }

        return entries;
    }
}
