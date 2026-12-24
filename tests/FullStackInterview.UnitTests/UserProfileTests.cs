using FullStackInterview.Domain.Curriculum;
using FullStackInterview.Domain.Profiles;

namespace FullStackInterview.UnitTests;

public class UserProfileTests
{
    private static readonly DateTimeOffset Now = new(2026, 6, 15, 1, 0, 0, TimeSpan.Zero);
    private static readonly Dictionary<string, int> Known = new() { ["sql"] = 1, ["javascript"] = 2 };

    private static Dictionary<string, string[]> Set(
        UserProfile profile, ExperienceLevel? level = ExperienceLevel.Senior, string[]? skills = null,
        DateOnly? date = null, int? goal = 120, DateTimeOffset? now = null) =>
        profile.SetPreferences(level, skills ?? ["sql"], date, goal, Known, now ?? Now);

    [Fact]
    public void Valid_preferences_are_stored_and_complete_onboarding()
    {
        var profile = new UserProfile { UserId = Guid.NewGuid() };

        Assert.Empty(Set(profile, skills: ["sql", "javascript", "sql"], date: new DateOnly(2026, 7, 1)));

        Assert.Equal(ExperienceLevel.Senior, profile.TargetLevel);
        Assert.Equal([1, 2], profile.Skills.Select(s => s.SkillId).Order());
        Assert.Equal(new DateOnly(2026, 7, 1), profile.InterviewDate);
        Assert.Equal(Now, profile.OnboardedAt);
    }

    [Fact]
    public void Later_edits_keep_the_original_onboarding_time_and_replace_tracks()
    {
        var profile = new UserProfile();
        Set(profile, skills: ["sql"]);
        Set(profile, skills: ["javascript"], now: Now.AddDays(5));

        Assert.Equal(Now, profile.OnboardedAt);
        Assert.Equal(Now.AddDays(5), profile.UpdatedAt);
        Assert.Equal([2], profile.Skills.Select(s => s.SkillId));
    }

    [Fact]
    public void Any_invalid_field_leaves_the_profile_unchanged()
    {
        var profile = new UserProfile();
        Set(profile);

        var errors = Set(profile, level: ExperienceLevel.Junior, skills: ["cobol"], goal: 60);

        Assert.Equal(["skills"], errors.Keys);
        Assert.Equal(ExperienceLevel.Senior, profile.TargetLevel);
        Assert.Equal(120, profile.WeeklyGoalMinutes);
    }

    [Fact]
    public void Missing_values_are_all_reported()
    {
        var errors = new UserProfile().SetPreferences(null, null, null, null, Known, Now);
        Assert.Equal(["skills", "targetLevel", "weeklyGoalMinutes"], errors.Keys.Order());
    }

    [Theory]
    [InlineData(14, false)]
    [InlineData(15, true)]
    [InlineData(2400, true)]
    [InlineData(2401, false)]
    public void Weekly_goal_has_bounds(int minutes, bool valid) =>
        Assert.Equal(valid, Set(new UserProfile(), goal: minutes).Count == 0);

    [Theory]
    [InlineData(13, false)]
    [InlineData(14, true)] // Still today west of UTC.
    [InlineData(15, true)]
    public void Interview_date_cannot_have_passed(int day, bool valid) =>
        Assert.Equal(valid, Set(new UserProfile(), date: new DateOnly(2026, 6, day)).Count == 0);

    [Fact]
    public void A_saved_date_can_be_kept_after_it_passes()
    {
        var profile = new UserProfile();
        var date = new DateOnly(2026, 6, 20);
        Set(profile, date: date);

        Assert.Empty(Set(profile, date: date, goal: 60, now: Now.AddDays(60)));
        Assert.Equal(60, profile.WeeklyGoalMinutes);
    }
}

public class InitialCurriculumTests
{
    [Fact]
    public void Has_the_four_launch_tracks_with_unique_slugs_that_fit_their_columns()
    {
        var tracks = InitialCurriculum.Create();
        var topics = tracks.SelectMany(t => t.Topics).ToList();

        Assert.Equal(["csharp-dotnet", "javascript", "typescript", "sql"], tracks.Select(t => t.Slug));
        Assert.Equal(topics.Count, topics.Select(t => t.Slug).Distinct().Count());
        Assert.All(topics, t => Assert.True(t.Slug.Length <= 60 && t.Name.Length <= 100));
        Assert.All(tracks, t => Assert.True(t.Description.Length <= 300));
        Assert.All(tracks[0].Topics, t => Assert.True(t.Subtrack is "C#" or ".NET"));
    }
}
