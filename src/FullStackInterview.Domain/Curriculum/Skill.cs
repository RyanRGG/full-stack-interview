namespace FullStackInterview.Domain.Curriculum;

/// <summary>A selectable learning track, such as "C# / .NET" or "SQL".</summary>
public class Skill
{
    public int Id { get; set; }
    public required string Slug { get; set; }
    public required string Name { get; set; }
    public required string Description { get; set; }
    public int SortOrder { get; set; }
    public List<Topic> Topics { get; set; } = [];
}
