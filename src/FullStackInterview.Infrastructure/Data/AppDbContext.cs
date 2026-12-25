using FullStackInterview.Domain.Curriculum;
using FullStackInterview.Domain.Profiles;
using FullStackInterview.Domain.Questions;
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
    public DbSet<Question> Questions => Set<Question>();
    public DbSet<QuestionVersion> QuestionVersions => Set<QuestionVersion>();
    public DbSet<Bookmark> Bookmarks => Set<Bookmark>();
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
            skill.HasMany(s => s.Topics).WithOne(t => t.Skill).HasForeignKey(t => t.SkillId).OnDelete(DeleteBehavior.Restrict);
        });

        builder.Entity<Topic>(topic =>
        {
            topic.HasIndex(t => t.Slug).IsUnique();
            topic.Property(t => t.Slug).HasMaxLength(60);
            topic.Property(t => t.Name).HasMaxLength(100);
            topic.Property(t => t.Subtrack).HasMaxLength(30);
            topic.Property(t => t.Tier).HasConversion<string>().HasMaxLength(20);
        });

        builder.Entity<Question>(question =>
        {
            question.HasIndex(q => q.Key).IsUnique();
            question.Property(q => q.Key).HasMaxLength(QuestionInput.MaxKeyLength);
            question.Ignore(q => q.Published).Ignore(q => q.Open).Ignore(q => q.NextNumber);
            question.HasMany(q => q.Versions).WithOne(v => v.Question).HasForeignKey(v => v.QuestionId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        builder.Entity<QuestionVersion>(version =>
        {
            version.HasIndex(v => new { v.QuestionId, v.Number }).IsUnique();

            // The database itself allows one published and one open version per question.
            version.HasIndex(v => v.QuestionId, "IX_QuestionVersions_OnePublished").IsUnique()
                .HasFilter("\"Status\" = 'Published'");
            version.HasIndex(v => v.QuestionId, "IX_QuestionVersions_OneOpen").IsUnique()
                .HasFilter("\"Status\" IN ('Draft', 'InReview')");
            version.HasIndex(v => new { v.Status, v.TopicId });

            version.Property(v => v.Revision).IsConcurrencyToken();
            version.Property(v => v.Status).HasConversion<string>().HasMaxLength(20);
            version.Property(v => v.Level).HasConversion<string>().HasMaxLength(20);
            version.Property(v => v.Format).HasConversion<string>().HasMaxLength(20);
            version.Property(v => v.Dialect).HasConversion<string>().HasMaxLength(20);
            version.Property(v => v.Origin).HasConversion<string>().HasMaxLength(20);
            version.Property(v => v.Title).HasMaxLength(120);
            version.Property(v => v.Runtime).HasMaxLength(80);
            version.Property(v => v.ImportHash).HasMaxLength(64);
            version.Ignore(v => v.IsOpen);
            version.OwnsMany(v => v.Options, options => options.ToJson());
            version.OwnsMany(v => v.Rubric, rubric => rubric.ToJson());
            version.OwnsMany(v => v.References, references => references.ToJson());
            version.HasOne(v => v.Topic).WithMany().HasForeignKey(v => v.TopicId).OnDelete(DeleteBehavior.Restrict);
            version.HasMany(v => v.Events).WithOne().HasForeignKey(e => e.VersionId).OnDelete(DeleteBehavior.Cascade);
        });

        builder.Entity<QuestionEvent>(entry =>
        {
            entry.Property(e => e.Action).HasMaxLength(20);
            entry.HasOne<AppUser>().WithMany().HasForeignKey(e => e.ActorId).OnDelete(DeleteBehavior.SetNull);
        });

        builder.Entity<Bookmark>(bookmark =>
        {
            bookmark.HasKey(b => new { b.UserId, b.QuestionId });
            bookmark.HasOne<AppUser>().WithMany().HasForeignKey(b => b.UserId).OnDelete(DeleteBehavior.Cascade);
            bookmark.HasOne(b => b.Question).WithMany().HasForeignKey(b => b.QuestionId).OnDelete(DeleteBehavior.Cascade);
        });
    }
}

public sealed class SqliteAppDbContext(DbContextOptions<SqliteAppDbContext> options) : AppDbContext(options);

public sealed class PostgresAppDbContext(DbContextOptions<PostgresAppDbContext> options) : AppDbContext(options);
