using FullStackInterview.Domain.Profiles;
using Microsoft.AspNetCore.Identity;

namespace FullStackInterview.Infrastructure.Identity;

public class AppUser : IdentityUser<Guid>
{
    public DateTimeOffset CreatedAt { get; set; }
    public UserProfile Profile { get; set; } = new();
}

public static class Roles
{
    /// <summary>Granted only through the grant-admin command. Every other account is a learner.</summary>
    public const string Admin = "Admin";
}
