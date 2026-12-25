using System.Text.RegularExpressions;
using FullStackInterview.Domain.Profiles;

namespace FullStackInterview.Domain.Questions;

public sealed record OptionInput(string? Text, bool Correct = false, string? Rationale = null);

public sealed record ReferenceInput(string? Title, string? Url);

/// <summary>A topic that questions may use.</summary>
public sealed record TopicRef(int Id, string Track);

/// <summary>
/// Question content as an administrator or an import file supplies it, before validation. The names
/// match the published schema in content/schema.
/// </summary>
public partial record QuestionInput
{
    public const int MaxKeyLength = 80;

    public string? Topic { get; init; }
    public string? Level { get; init; }
    public int? Difficulty { get; init; }
    public string? Format { get; init; }
    public string? Dialect { get; init; }
    public string? Runtime { get; init; }
    public string? Origin { get; init; }
    public string? Title { get; init; }
    public string? Prompt { get; init; }
    public string? Hint { get; init; }
    public IReadOnlyList<OptionInput?>? Options { get; init; }
    public IReadOnlyList<string?>? Rubric { get; init; }
    public string? Answer { get; init; }
    public string? Explanation { get; init; }
    public IReadOnlyList<string?>? Tags { get; init; }
    public IReadOnlyList<string?>? Prerequisites { get; init; }
    public IReadOnlyList<ReferenceInput?>? References { get; init; }

    public static bool IsKey(string? value) => value is { Length: <= MaxKeyLength } && KeyPattern().IsMatch(value);

    /// <summary>Trims text and turns blanks into nulls, so that equal content compares as equal.</summary>
    public QuestionInput Normalize() => this with
    {
        Topic = Clean(Topic),
        Level = Clean(Level),
        Format = Clean(Format),
        Dialect = Clean(Dialect),
        Runtime = Clean(Runtime),
        Origin = Clean(Origin),
        Title = Clean(Title),
        Prompt = Clean(Prompt),
        Hint = Clean(Hint),
        Options = [.. (Options ?? []).Select(o => new OptionInput(Clean(o?.Text), o?.Correct ?? false, Clean(o?.Rationale)))],
        Rubric = [.. (Rubric ?? []).Select(Clean)],
        Answer = Clean(Answer),
        Explanation = Clean(Explanation),
        Tags = [.. (Tags ?? []).Select(Clean)],
        Prerequisites = [.. (Prerequisites ?? []).Select(Clean)],
        References = [.. (References ?? []).Select(r => new ReferenceInput(Clean(r?.Title), Clean(r?.Url)))],
    };

    /// <summary>Checks normalized content. Returns errors keyed by field.</summary>
    public Dictionary<string, string[]> Validate(IReadOnlyDictionary<string, TopicRef> topics)
    {
        var errors = new Dictionary<string, string[]>();
        void Error(string field, string message) => errors.TryAdd(field, [message]);

        TopicRef? topic = null;
        if (Topic is null || !topics.TryGetValue(Topic, out topic))
        {
            Error("topic", "Choose a topic that exists.");
        }

        if (Parse<ExperienceLevel>(Level) is null)
        {
            Error("level", $"Use one of: {Names<ExperienceLevel>()}.");
        }

        if (Difficulty is null or < 1 or > 5)
        {
            Error("difficulty", "Use a whole number from 1 to 5.");
        }

        if (Parse<QuestionOrigin>(Origin) is null)
        {
            Error("origin", $"Use one of: {Names<QuestionOrigin>()}.");
        }

        Text("title", Title, 120);
        Text("prompt", Prompt, 6000);
        Text("explanation", Explanation, 8000);
        Text("hint", Hint, 1000, required: false);
        Text("answer", Answer, 8000, required: false);
        Text("runtime", Runtime, 80, required: false);
        if (Title?.Contains('\n') == true)
        {
            Error("title", "Keep the title on one line.");
        }

        ValidateDialect();
        ValidateAnswerKey();

        if (Tags!.Count > 10 || Tags.Any(t => t is not { Length: <= 40 } || !KeyPattern().IsMatch(t)))
        {
            Error("tags", "Use up to 10 tags of lowercase letters, digits and hyphens.");
        }

        if (Prerequisites!.Count > 5 || Prerequisites.Any(p => p is null || !topics.ContainsKey(p)))
        {
            Error("prerequisites", "Use up to 5 topics that exist.");
        }

        if (References!.Count > 5 || References.Any(r => r!.Title is not { Length: <= 200 } || HasControls(r.Title) || !IsHttps(r.Url)))
        {
            Error("references", "Use up to 5 references, each with a title and an https address.");
        }

        return errors;

        void Text(string field, string? value, int max, bool required = true)
        {
            if (value is null)
            {
                if (required)
                {
                    Error(field, "This is required.");
                }
            }
            else if (value.Length > max)
            {
                Error(field, $"Use {max} characters or fewer.");
            }
            else if (HasControls(value))
            {
                Error(field, "Remove the control characters.");
            }
        }

        void ValidateDialect()
        {
            if (topic?.Track == "sql")
            {
                if (Parse<SqlDialect>(Dialect) is null)
                {
                    Error("dialect", $"SQL questions need a dialect: {Names<SqlDialect>()}.");
                }
            }
            else if (topic is not null && Dialect is not null)
            {
                Error("dialect", "Only SQL questions have a dialect.");
            }

            if (topic?.Track == "typescript" && Runtime is null)
            {
                Error("runtime", "TypeScript questions must state the compiler version and strictness they assume.");
            }
        }

        void ValidateAnswerKey()
        {
            if (Parse<QuestionFormat>(Format) is not { } format)
            {
                Error("format", $"Use one of: {Names<QuestionFormat>()}.");
                return;
            }

            if (format is QuestionFormat.CodeReading or QuestionFormat.Debugging && Prompt?.Contains("```") != true)
            {
                Error("prompt", "This format needs a code block in the prompt.");
            }

            var choices = format is QuestionFormat.SingleChoice or QuestionFormat.MultipleChoice;
            if (choices && Rubric!.Count > 0)
            {
                Error("rubric", "Multiple-choice questions use options, not a rubric.");
            }

            if (format == QuestionFormat.Written && Options!.Count > 0)
            {
                Error("options", "Written questions use a rubric, not options.");
            }
            else if (Options!.Count > 0 && Rubric!.Count > 0)
            {
                Error("rubric", "Use options or a rubric, not both.");
            }
            else if (choices || Options.Count > 0)
            {
                ValidateOptions(format);
            }
            else
            {
                if (Rubric!.Count is < 2 or > 8 || Rubric.Any(c => c is not { Length: <= 500 } || HasControls(c)))
                {
                    Error("rubric", "Without options, a question needs a rubric of 2 to 8 points, up to 500 characters each.");
                }

                if (Answer is null)
                {
                    Error("answer", "Without options, a question needs a model answer.");
                }
            }
        }

        void ValidateOptions(QuestionFormat format)
        {
            var correct = Options!.Count(o => o!.Correct);
            if (Options!.Count is < 2 or > 6)
            {
                Error("options", "Use 2 to 6 options.");
            }
            else if (Options.Any(o => o!.Text is not { Length: <= 1000 } || HasControls(o.Text)
                || o.Rationale is { Length: > 1000 } || HasControls(o.Rationale)))
            {
                Error("options", "Every option needs text. Texts and reasons can have up to 1000 characters.");
            }
            else if (Options.DistinctBy(o => o!.Text).Count() != Options.Count)
            {
                Error("options", "Two options have the same text.");
            }
            else if (format == QuestionFormat.MultipleChoice && (correct < 2 || correct == Options.Count))
            {
                Error("options", "Mark at least two options as correct, and leave at least one that is not.");
            }
            else if (format != QuestionFormat.MultipleChoice && correct != 1)
            {
                Error("options", "Mark exactly one option as correct.");
            }
        }
    }

    /// <summary>Reads an enum by its published name. Numbers and other casings are refused.</summary>
    public static T? Parse<T>(string? name) where T : struct, Enum
    {
        foreach (var value in Enum.GetValues<T>())
        {
            if (Name(value) == name)
            {
                return value;
            }
        }

        return null;
    }

    internal static string Name<T>(T value) where T : struct, Enum
    {
        var name = value.ToString();
        return char.ToLowerInvariant(name[0]) + name[1..];
    }

    private static string Names<T>() where T : struct, Enum => string.Join(", ", Enum.GetValues<T>().Select(Name));

    private static string? Clean(string? value) =>
        string.IsNullOrWhiteSpace(value) ? null : value.ReplaceLineEndings("\n").Trim();

    private static bool HasControls(string? value) =>
        value?.Any(c => char.IsControl(c) && c is not ('\n' or '\t')) == true;

    private static bool IsHttps(string? value) =>
        value is { Length: <= 500 } && Uri.TryCreate(value, UriKind.Absolute, out var uri) && uri.Scheme == Uri.UriSchemeHttps;

    [GeneratedRegex(@"^[a-z0-9]+(-[a-z0-9]+)*\z")]
    private static partial Regex KeyPattern();
}
