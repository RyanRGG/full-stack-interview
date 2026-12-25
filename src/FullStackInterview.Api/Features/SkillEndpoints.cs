using FullStackInterview.Domain.Curriculum;
using FullStackInterview.Domain.Questions;
using FullStackInterview.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace FullStackInterview.Api.Features;

public sealed record TopicResponse(string Slug, string Name, string? Subtrack, TopicTier Tier, int Questions);
public sealed record SkillResponse(string Slug, string Name, string Description, IReadOnlyList<TopicResponse> Topics);

public static class SkillEndpoints
{
    public static void MapSkillEndpoints(this RouteGroupBuilder api) =>
        api.MapGet("/skills", async (AppDbContext db, CancellationToken cancellationToken) =>
        {
            var skills = await db.Skills.AsNoTracking().Include(s => s.Topics)
                .OrderBy(s => s.SortOrder).ToListAsync(cancellationToken);
            var counts = await db.QuestionVersions.Where(v => v.Status == QuestionStatus.Published)
                .GroupBy(v => v.TopicId).Select(g => new { g.Key, Count = g.Count() })
                .ToDictionaryAsync(g => g.Key, g => g.Count, cancellationToken);
            return skills.Select(s => new SkillResponse(s.Slug, s.Name, s.Description,
                [.. s.Topics.OrderBy(t => t.SortOrder).Select(t =>
                    new TopicResponse(t.Slug, t.Name, t.Subtrack, t.Tier, counts.GetValueOrDefault(t.Id)))]));
        }).WithTags("Curriculum");
}
