using FullStackInterview.Domain.Curriculum;
using FullStackInterview.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace FullStackInterview.Api.Features;

public sealed record TopicResponse(string Slug, string Name, string? Subtrack, TopicTier Tier);
public sealed record SkillResponse(string Slug, string Name, string Description, IReadOnlyList<TopicResponse> Topics);

public static class SkillEndpoints
{
    public static void MapSkillEndpoints(this RouteGroupBuilder api) =>
        api.MapGet("/skills", async (AppDbContext db, CancellationToken cancellationToken) =>
        {
            var skills = await db.Skills.AsNoTracking().Include(s => s.Topics)
                .OrderBy(s => s.SortOrder).ToListAsync(cancellationToken);
            return skills.Select(s => new SkillResponse(s.Slug, s.Name, s.Description,
                [.. s.Topics.OrderBy(t => t.SortOrder).Select(t => new TopicResponse(t.Slug, t.Name, t.Subtrack, t.Tier))]));
        }).WithTags("Curriculum");
}
