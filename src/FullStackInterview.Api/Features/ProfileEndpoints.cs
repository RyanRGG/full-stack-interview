using System.Security.Claims;
using FullStackInterview.Domain.Profiles;
using FullStackInterview.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace FullStackInterview.Api.Features;

public sealed record ProfileRequest(
    ExperienceLevel? TargetLevel, string[]? Skills, DateOnly? InterviewDate, int? WeeklyGoalMinutes);

public sealed record ProfileResponse(
    ExperienceLevel? TargetLevel, IReadOnlyList<string> Skills, DateOnly? InterviewDate, int? WeeklyGoalMinutes,
    bool Onboarded);

public static class ProfileEndpoints
{
    // There is no user id in the route: a learner can only address their own profile.
    public static void MapProfileEndpoints(this RouteGroupBuilder api)
    {
        var profile = api.MapGroup("/profile").WithTags("Profile");
        profile.MapGet("", Get);
        profile.MapPut("", Put);
    }

    private static async Task<IResult> Get(
        ClaimsPrincipal principal, AppDbContext db, CancellationToken cancellationToken) =>
        await LoadAsync(db, principal.GetUserId(), cancellationToken) is { } profile
            ? Results.Ok(ToResponse(profile))
            : Results.Unauthorized();

    private static async Task<IResult> Put(
        ProfileRequest request, ClaimsPrincipal principal, AppDbContext db, TimeProvider time,
        CancellationToken cancellationToken)
    {
        if (await LoadAsync(db, principal.GetUserId(), cancellationToken) is not { } profile)
        {
            return Results.Unauthorized();
        }

        var known = await db.Skills.ToDictionaryAsync(s => s.Slug, s => s.Id, cancellationToken);
        var errors = profile.SetPreferences(
            request.TargetLevel, request.Skills, request.InterviewDate, request.WeeklyGoalMinutes,
            known, time.GetUtcNow());
        if (errors.Count > 0)
        {
            return Results.ValidationProblem(errors);
        }

        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException) when (!cancellationToken.IsCancellationRequested)
        {
            // Two saves at once can both add or remove the same track.
            db.ChangeTracker.Clear();
            if (await LoadAsync(db, principal.GetUserId(), cancellationToken) is null)
            {
                return Results.Unauthorized();
            }

            return Results.Problem(
                statusCode: StatusCodes.Status409Conflict,
                title: "Your preferences were changed somewhere else at the same time. Try saving again.");
        }

        var saved = await LoadAsync(db, principal.GetUserId(), cancellationToken);
        return Results.Ok(ToResponse(saved!));
    }

    private static Task<UserProfile?> LoadAsync(AppDbContext db, Guid userId, CancellationToken cancellationToken) =>
        db.Profiles.Include(p => p.Skills).ThenInclude(s => s.Skill)
            .SingleOrDefaultAsync(p => p.UserId == userId, cancellationToken);

    private static ProfileResponse ToResponse(UserProfile profile) => new(
        profile.TargetLevel,
        [.. profile.Skills.OrderBy(s => s.Skill!.SortOrder).Select(s => s.Skill!.Slug)],
        profile.InterviewDate,
        profile.WeeklyGoalMinutes,
        profile.OnboardedAt is not null);
}
