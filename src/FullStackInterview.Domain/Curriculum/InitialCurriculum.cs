namespace FullStackInterview.Domain.Curriculum;

/// <summary>The four launch tracks. Taxonomy only: questions are imported separately.</summary>
public static class InitialCurriculum
{
    public static IReadOnlyList<Skill> Create() =>
    [
        Track(1, "csharp-dotnet", "C# / .NET", "The language, the runtime and ASP.NET Core.",
        [
            .. Topics("C#", TopicTier.Fundamental,
                ("csharp-types-nullability", "Types and nullability"),
                ("csharp-strings-collections", "Strings and collections"),
                ("csharp-oop", "Methods, OOP and interfaces"),
                ("csharp-exceptions", "Exceptions and error handling"),
                ("csharp-generics", "Generics")),
            .. Topics("C#", TopicTier.Advanced,
                ("csharp-linq", "LINQ and deferred execution"),
                ("csharp-async", "async/await, tasks and threads"),
                ("csharp-synchronization", "Synchronization"),
                ("csharp-delegates-events", "Delegates and events"),
                ("csharp-memory", "IDisposable, memory and GC")),
            .. Topics(".NET", TopicTier.Fundamental,
                ("dotnet-pipeline", "ASP.NET Core request pipeline"),
                ("dotnet-dependency-injection", "Dependency injection"),
                ("dotnet-configuration-logging", "Configuration and logging"),
                ("dotnet-http-rest", "HTTP and REST")),
            .. Topics(".NET", TopicTier.Advanced,
                ("dotnet-api-design", "API design"),
                ("dotnet-auth", "Authentication and authorization"),
                ("dotnet-ef-core", "EF Core tracking, queries and transactions"),
                ("dotnet-caching-background", "Caching and background services"),
                ("dotnet-testing-resilience", "Integration testing and resilience")),
        ]),
        Track(2, "javascript", "JavaScript", "The language, the event loop and the browser.",
        [
            .. Topics(null, TopicTier.Fundamental,
                ("js-scope-coercion", "Variables, scope and coercion"),
                ("js-arrays-objects", "Arrays and objects"),
                ("js-functions", "Functions"),
                ("js-dom", "The DOM"),
                ("js-equality-modules", "Equality and modules")),
            .. Topics(null, TopicTier.Advanced,
                ("js-closures-prototypes", "Closures and prototypes"),
                ("js-promises-async", "Promises and async/await"),
                ("js-event-loop", "The event loop"),
                ("js-errors-immutability", "Error handling and immutability"),
                ("js-performance-browser", "Performance and browser APIs")),
        ]),
        Track(3, "typescript", "TypeScript", "Static types, and what remains at runtime.",
        [
            .. Topics(null, TopicTier.Fundamental,
                ("ts-types-interfaces", "Types and interfaces"),
                ("ts-unions-narrowing", "Unions, intersections and narrowing"),
                ("ts-classes-enums", "Classes and enums")),
            .. Topics(null, TopicTier.Advanced,
                ("ts-generics", "Generics"),
                ("ts-mapped-conditional", "Mapped, conditional and utility types"),
                ("ts-unknown-any-strict", "unknown, any and strict null checks"),
                ("ts-structural-declarations", "Structural typing and declaration files"),
                ("ts-runtime-validation", "Runtime validation and safe API models")),
        ]),
        Track(4, "sql", "SQL", "Querying, modeling and tuning, with PostgreSQL and T-SQL differences labeled.",
        [
            .. Topics(null, TopicTier.Fundamental,
                ("sql-select-filtering", "SELECT and filtering"),
                ("sql-joins", "Joins"),
                ("sql-aggregation", "Aggregation and GROUP BY"),
                ("sql-null", "NULL semantics"),
                ("sql-dml", "INSERT, UPDATE and DELETE")),
            .. Topics(null, TopicTier.Advanced,
                ("sql-ctes-subqueries", "CTEs and subqueries"),
                ("sql-window-functions", "Window functions"),
                ("sql-indexes-plans", "Indexes and query plans"),
                ("sql-modeling", "Normalization and data modeling"),
                ("sql-transactions-locking", "Transactions, isolation and locking")),
        ]),
    ];

    private static Skill Track(int order, string slug, string name, string description, List<Topic> topics)
    {
        for (var i = 0; i < topics.Count; i++)
        {
            topics[i].SortOrder = i + 1;
        }

        return new Skill { Slug = slug, Name = name, Description = description, SortOrder = order, Topics = topics };
    }

    private static IEnumerable<Topic> Topics(string? subtrack, TopicTier tier, params (string Slug, string Name)[] items) =>
        items.Select(item => new Topic { Slug = item.Slug, Name = item.Name, Subtrack = subtrack, Tier = tier });
}
