using FullStackInterview.Api.Security;
using FullStackInterview.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace FullStackInterview.Api.Features;

public sealed record AdminSummary(int Accounts, int ConfirmedAccounts, int OnboardedAccounts, int Tracks, int Topics);

public static class AdminEndpoints
{
    public static void MapAdminEndpoints(this RouteGroupBuilder api)
    {
        var admin = api.MapGroup("/admin").RequireAuthorization(SecuritySetup.AdminPolicy).WithTags("Admin");
        admin.MapGet("/summary", async (AppDbContext db, CancellationToken cancellationToken) => new AdminSummary(
            await db.Users.CountAsync(cancellationToken),
            await db.Users.CountAsync(u => u.EmailConfirmed, cancellationToken),
            await db.Profiles.CountAsync(p => p.OnboardedAt != null, cancellationToken),
            await db.Skills.CountAsync(cancellationToken),
            await db.Topics.CountAsync(cancellationToken)));
    }
}
