using FullStackInterview.Domain.Curriculum;
using FullStackInterview.Domain.Profiles;
using FullStackInterview.Infrastructure.Identity;
using Microsoft.AspNetCore.DataProtection.EntityFrameworkCore;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

namespace FullStackInterview.Infrastructure.Data;

/// <summary>
/// The shared model. Each provider has a derived context so that it can own its migrations;
/// application code depends only on this type.
/// </summary>
public abstract class AppDbContext(DbContextOptions options)
    : IdentityDbContext<AppUser, IdentityRole<Guid>, Guid>(options), IDataProtectionKeyContext
{
    public DbSet<Skill> Skills => Set<Skill>();
    public DbSet<Topic> Topics => Set<Topic>();
    public DbSet<UserProfile> Profiles => Set<UserProfile>();
    public DbSet<DataProtectionKey> DataProtectionKeys => Set<DataProtectionKey>();

    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder);

        builder.Entity<AppUser>()
            .HasOne(user => user.Profile)
            .WithOne()
            .HasForeignKey<UserProfile>(profile => profile.UserId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.Entity<UserProfile>(profile =>
        {
            profile.HasKey(p => p.UserId);
            profile.Property(p => p.TargetLevel).HasConversion<string>().HasMaxLength(20);
            profile.HasMany(p => p.Skills).WithOne().HasForeignKey(s => s.UserId).OnDelete(DeleteBehavior.Cascade);
        });

        builder.Entity<UserSkill>(userSkill =>
        {
            userSkill.HasKey(s => new { s.UserId, s.SkillId });
            userSkill.HasOne(s => s.Skill).WithMany().HasForeignKey(s => s.SkillId).OnDelete(DeleteBehavior.Restrict);
        });

        builder.Entity<Skill>(skill =>
        {
            skill.HasIndex(s => s.Slug).IsUnique();
            skill.Property(s => s.Slug).HasMaxLength(60);
            skill.Property(s => s.Name).HasMaxLength(100);
            skill.Property(s => s.Description).HasMaxLength(300);
            skill.HasMany(s => s.Topics).WithOne().HasForeignKey(t => t.SkillId).OnDelete(DeleteBehavior.Restrict);
        });

        builder.Entity<Topic>(topic =>
        {
            topic.HasIndex(t => t.Slug).IsUnique();
            topic.Property(t => t.Slug).HasMaxLength(60);
            topic.Property(t => t.Name).HasMaxLength(100);
            topic.Property(t => t.Subtrack).HasMaxLength(30);
            topic.Property(t => t.Tier).HasConversion<string>().HasMaxLength(20);
        });
    }
}

public sealed class SqliteAppDbContext(DbContextOptions<SqliteAppDbContext> options) : AppDbContext(options);

public sealed class PostgresAppDbContext(DbContextOptions<PostgresAppDbContext> options) : AppDbContext(options);
