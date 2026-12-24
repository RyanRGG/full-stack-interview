using FullStackInterview.Domain.Curriculum;

namespace FullStackInterview.Domain.Profiles;

public enum ExperienceLevel
{
    Junior,
    Mid,
    Senior,
    Staff,
}

public class UserSkill
{
    public Guid UserId { get; set; }
    public int SkillId { get; set; }
    public Skill? Skill { get; set; }
}

public class UserProfile
{
    public const int MinWeeklyGoalMinutes = 15;
    public const int MaxWeeklyGoalMinutes = 40 * 60;

    public Guid UserId { get; set; }
    public ExperienceLevel? TargetLevel { get; private set; }
    public DateOnly? InterviewDate { get; private set; }
    public int? WeeklyGoalMinutes { get; private set; }
    public DateTimeOffset? OnboardedAt { get; private set; }
    public DateTimeOffset? UpdatedAt { get; private set; }
    public List<UserSkill> Skills { get; private set; } = [];

    /// <summary>
    /// Replaces the learner's preferences. Returns validation errors keyed by field, and
    /// changes nothing unless that dictionary is empty.
    /// </summary>
    /// <param name="knownSkills">Track ids by slug.</param>
    public Dictionary<string, string[]> SetPreferences(
        ExperienceLevel? targetLevel,
        IReadOnlyCollection<string>? skillSlugs,
        DateOnly? interviewDate,
        int? weeklyGoalMinutes,
        IReadOnlyDictionary<string, int> knownSkills,
        DateTimeOffset now)
    {
        var errors = new Dictionary<string, string[]>();

        if (targetLevel is null || !Enum.IsDefined(targetLevel.Value))
        {
            errors["targetLevel"] = ["Choose a target level."];
        }

        var slugs = (skillSlugs ?? []).Distinct().ToList();
        if (slugs.Count == 0)
        {
            errors["skills"] = ["Choose at least one track."];
        }
        else if (slugs.Any(slug => slug is null || !knownSkills.ContainsKey(slug)))
        {
            errors["skills"] = ["One of the selected tracks does not exist."];
        }

        if (weeklyGoalMinutes is null or < MinWeeklyGoalMinutes or > MaxWeeklyGoalMinutes)
        {
            errors["weeklyGoalMinutes"] =
                [$"Set a weekly goal between {MinWeeklyGoalMinutes} and {MaxWeeklyGoalMinutes} minutes."];
        }

        // "Today" is still yesterday (UTC) in some time zones. A date that was valid when it was
        // saved stays acceptable, so other settings can be edited after the interview.
        var earliest = DateOnly.FromDateTime(now.UtcDateTime).AddDays(-1);
        if (interviewDate is { } date && date != InterviewDate && date < earliest)
        {
            errors["interviewDate"] = ["Choose a date that has not passed."];
        }

        if (errors.Count > 0)
        {
            return errors;
        }

        TargetLevel = targetLevel;
        InterviewDate = interviewDate;
        WeeklyGoalMinutes = weeklyGoalMinutes;
        OnboardedAt ??= now;
        UpdatedAt = now;

        var ids = slugs.Select(slug => knownSkills[slug]).ToHashSet();
        Skills.RemoveAll(skill => !ids.Contains(skill.SkillId));
        foreach (var id in ids.Where(id => Skills.All(skill => skill.SkillId != id)))
        {
            Skills.Add(new UserSkill { UserId = UserId, SkillId = id });
        }

        return errors;
    }
}
