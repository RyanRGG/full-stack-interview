namespace FullStackInterview.Domain.Curriculum;

public enum TopicTier
{
    Fundamental,
    Advanced,
}

public class Topic
{
    public int Id { get; set; }
    public int SkillId { get; set; }
    public Skill? Skill { get; set; }
    public required string Slug { get; set; }
    public required string Name { get; set; }

    /// <summary>Optional grouping inside a track; separates C# from .NET.</summary>
    public string? Subtrack { get; set; }

    public TopicTier Tier { get; set; }
    public int SortOrder { get; set; }
}
