using FullStackInterview.Api.Security;
using FullStackInterview.Domain.Questions;
using FullStackInterview.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace FullStackInterview.Api.Features;

public sealed record TrackCoverage(string Name, int Published);
public sealed record AdminSummary(
    int Accounts, int ConfirmedAccounts, int OnboardedAccounts, int Drafts, int InReview,
    IReadOnlyList<TrackCoverage> Published);

public static class AdminEndpoints
{
    public static void MapAdminEndpoints(this RouteGroupBuilder api)
    {
        var admin = api.MapGroup("/admin").RequireAuthorization(SecuritySetup.AdminPolicy).WithTags("Admin");
        admin.MapAdminQuestionEndpoints();
        admin.MapGet("/summary", async (AppDbContext db, CancellationToken cancellationToken) => new AdminSummary(
            await db.Users.CountAsync(cancellationToken),
            await db.Users.CountAsync(u => u.EmailConfirmed, cancellationToken),
            await db.Profiles.CountAsync(p => p.OnboardedAt != null, cancellationToken),
            await db.QuestionVersions.CountAsync(v => v.Status == QuestionStatus.Draft, cancellationToken),
            await db.QuestionVersions.CountAsync(v => v.Status == QuestionStatus.InReview, cancellationToken),
            await db.Skills.OrderBy(s => s.SortOrder).Select(s => new TrackCoverage(s.Name,
                db.QuestionVersions.Count(v => v.Status == QuestionStatus.Published && v.Topic!.SkillId == s.Id)))
                .ToListAsync(cancellationToken)));
    }
}
