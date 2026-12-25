using FullStackInterview.Domain.Curriculum;
using FullStackInterview.Domain.Profiles;

namespace FullStackInterview.Domain.Questions;

public enum QuestionFormat
{
    SingleChoice,
    MultipleChoice,
    CodeReading,
    Debugging,
    Written,
}

public enum QuestionStatus
{
    Draft,
    InReview,
    Published,
    Archived,
}

public enum SqlDialect
{
    Standard,
    Postgresql,
    Tsql,
}

public enum QuestionOrigin
{
    Human,
    AiDraft,
}

public class AnswerOption
{
    public required string Text { get; set; }
    public bool Correct { get; set; }
    public string? Rationale { get; set; }
}

public class RubricCriterion
{
    public required string Text { get; set; }
}

public class Reference
{
    public required string Title { get; set; }
    public required string Url { get; set; }
}

/// <summary>A question's lasting identity. Everything a learner reads belongs to a version.</summary>
public class Question
{
    public int Id { get; set; }

    /// <summary>The public id, such as "sql-not-in-with-null". Never changes.</summary>
    public required string Key { get; set; }

    public List<QuestionVersion> Versions { get; private set; } = [];

    public QuestionVersion? Published => Versions.SingleOrDefault(v => v.Status == QuestionStatus.Published);

    /// <summary>The one version still being worked on, if there is one.</summary>
    public QuestionVersion? Open => Versions.SingleOrDefault(v => v.IsOpen);

    public int NextNumber => Versions.Count == 0 ? 1 : Versions.Max(v => v.Number) + 1;

    /// <summary>Adds a draft. The content must already be normalized and valid.</summary>
    public QuestionVersion AddDraft(
        QuestionInput content, IReadOnlyDictionary<string, TopicRef> topics, Guid? actor, DateTimeOffset now,
        string? importHash = null)
    {
        if (Open is not null)
        {
            throw new InvalidOperationException("A question can have only one open version.");
        }

        var version = new QuestionVersion { Number = NextNumber, ImportHash = importHash };
        version.SetContent(content, topics);
        version.Record(importHash is null ? "created" : "imported", actor, now);
        Versions.Add(version);
        return version;
    }
}

/// <summary>Content is editable only while the version is a draft, so anything reviewed or published is fixed.</summary>
public class QuestionVersion
{
    public int Id { get; set; }
    public int QuestionId { get; set; }
    public Question? Question { get; set; }
    public int Number { get; set; }
    public QuestionStatus Status { get; private set; } = QuestionStatus.Draft;

    /// <summary>Goes up with every change, so nobody edits or approves something they have not seen.</summary>
    public int Revision { get; private set; }

    /// <summary>Fingerprint of the import file entry that created this version.</summary>
    public string? ImportHash { get; set; }

    public int TopicId { get; private set; }
    public Topic? Topic { get; private set; }
    public ExperienceLevel Level { get; private set; }
    public int Difficulty { get; private set; }
    public QuestionFormat Format { get; private set; }
    public SqlDialect? Dialect { get; private set; }
    public string? Runtime { get; private set; }
    public QuestionOrigin Origin { get; private set; }
    public string Title { get; private set; } = "";
    public string Prompt { get; private set; } = "";
    public string? Hint { get; private set; }
    public List<AnswerOption> Options { get; private set; } = [];
    public List<RubricCriterion> Rubric { get; private set; } = [];
    public string? Answer { get; private set; }
    public string Explanation { get; private set; } = "";
    public List<string> Tags { get; private set; } = [];
    public List<string> Prerequisites { get; private set; } = [];
    public List<Reference> References { get; private set; } = [];

    /// <summary>
    /// Lowercase text that learners can search. It leaves out hints, answers and explanations:
    /// otherwise a search could reveal what they contain.
    /// </summary>
    public string SearchText { get; private set; } = "";

    public List<QuestionEvent> Events { get; private set; } = [];

    public bool IsOpen => Status is QuestionStatus.Draft or QuestionStatus.InReview;

    /// <summary>Replaces a draft's content. The content must already be normalized and valid.</summary>
    public void Edit(QuestionInput content, IReadOnlyDictionary<string, TopicRef> topics, Guid? actor, DateTimeOffset now)
    {
        if (Status != QuestionStatus.Draft)
        {
            throw new InvalidOperationException("Only drafts can be edited.");
        }

        SetContent(content, topics);
        Record("edited", actor, now);
    }

    public bool CanBecome(QuestionStatus next) => (Status, next) switch
    {
        (QuestionStatus.Draft, QuestionStatus.InReview) => true,
        (QuestionStatus.InReview, QuestionStatus.Draft or QuestionStatus.Published) => true,
        (not QuestionStatus.Archived, QuestionStatus.Archived) => true,
        _ => false,
    };

    public void Become(QuestionStatus next, Guid? actor, DateTimeOffset now)
    {
        if (!CanBecome(next))
        {
            throw new InvalidOperationException($"A version cannot go from {Status} to {next}.");
        }

        Status = next;
        Record(next switch
        {
            QuestionStatus.InReview => "submitted",
            QuestionStatus.Draft => "returned",
            QuestionStatus.Published => "published",
            _ => "archived",
        }, actor, now);
    }

    public QuestionInput ToInput() => new()
    {
        Topic = Topic!.Slug,
        Level = QuestionInput.Name(Level),
        Difficulty = Difficulty,
        Format = QuestionInput.Name(Format),
        Dialect = Dialect is { } dialect ? QuestionInput.Name(dialect) : null,
        Runtime = Runtime,
        Origin = QuestionInput.Name(Origin),
        Title = Title,
        Prompt = Prompt,
        Hint = Hint,
        Options = [.. Options.Select(o => new OptionInput(o.Text, o.Correct, o.Rationale))],
        Rubric = [.. Rubric.Select(c => c.Text)],
        Answer = Answer,
        Explanation = Explanation,
        Tags = [.. Tags],
        Prerequisites = [.. Prerequisites],
        References = [.. References.Select(r => new ReferenceInput(r.Title, r.Url))],
    };

    internal void SetContent(QuestionInput content, IReadOnlyDictionary<string, TopicRef> topics)
    {
        TopicId = topics[content.Topic!].Id;
        Level = QuestionInput.Parse<ExperienceLevel>(content.Level)!.Value;
        Difficulty = content.Difficulty!.Value;
        Format = QuestionInput.Parse<QuestionFormat>(content.Format)!.Value;
        Dialect = QuestionInput.Parse<SqlDialect>(content.Dialect);
        Runtime = content.Runtime;
        Origin = QuestionInput.Parse<QuestionOrigin>(content.Origin)!.Value;
        Title = content.Title!;
        Prompt = content.Prompt!;
        Hint = content.Hint;
        Options = [.. content.Options!.Select(o => new AnswerOption { Text = o!.Text!, Correct = o.Correct, Rationale = o.Rationale })];
        Rubric = [.. content.Rubric!.Select(c => new RubricCriterion { Text = c! })];
        Answer = content.Answer;
        Explanation = content.Explanation!;
        Tags = [.. content.Tags!.Select(t => t!).Distinct()];
        Prerequisites = [.. content.Prerequisites!.Select(p => p!).Distinct()];
        References = [.. content.References!.Select(r => new Reference { Title = r!.Title!, Url = r.Url! })];
        SearchText = string.Join('\n', [Title, Prompt, .. Tags]).ToLowerInvariant();
    }

    internal void Record(string action, Guid? actor, DateTimeOffset now)
    {
        Revision++;
        Events.Add(new QuestionEvent { Action = action, ActorId = actor, At = now });
    }
}

/// <summary>One step in a version's history.</summary>
public class QuestionEvent
{
    public int Id { get; set; }
    public int VersionId { get; set; }
    public required string Action { get; set; }

    /// <summary>Null for the operator command, and after that administrator's account is deleted.</summary>
    public Guid? ActorId { get; set; }

    public DateTimeOffset At { get; set; }
}

public class Bookmark
{
    public Guid UserId { get; set; }
    public int QuestionId { get; set; }
    public Question? Question { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
}
