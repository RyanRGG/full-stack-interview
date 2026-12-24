using FullStackInterview.Domain.Curriculum;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace FullStackInterview.Infrastructure.Data;

public static class DatabaseSetup
{
    public static IServiceCollection AddAppDatabase(this IServiceCollection services, IConfiguration configuration)
    {
        var provider = configuration["Database:Provider"];
        var connectionString = configuration.GetConnectionString("Default");
        if (string.IsNullOrWhiteSpace(connectionString))
        {
            throw new InvalidOperationException("ConnectionStrings:Default is not configured.");
        }

        switch (provider?.ToLowerInvariant())
        {
            case "sqlite":
                EnsureSqliteDirectory(connectionString);
                services.AddDbContext<AppDbContext, SqliteAppDbContext>(o => o.UseSqlite(connectionString));
                break;
            case "postgres":
                services.AddDbContext<AppDbContext, PostgresAppDbContext>(o => o.UseNpgsql(connectionString));
                break;
            default:
                throw new InvalidOperationException(
                    $"Database:Provider must be 'Sqlite' or 'Postgres', but was '{provider}'.");
        }

        return services;
    }

    /// <summary>Applies pending migrations, then adds any launch tracks and topics that are missing.</summary>
    public static async Task MigrateAndSeedAsync(this AppDbContext db, CancellationToken cancellationToken = default)
    {
        await db.Database.MigrateAsync(cancellationToken);

        var existing = await db.Skills.Include(s => s.Topics).ToDictionaryAsync(s => s.Slug, cancellationToken);
        foreach (var skill in InitialCurriculum.Create())
        {
            if (!existing.TryGetValue(skill.Slug, out var stored))
            {
                db.Skills.Add(skill);
                continue;
            }

            // Add only what is absent, so later edits to names or order are never overwritten.
            var slugs = stored.Topics.Select(t => t.Slug).ToHashSet();
            stored.Topics.AddRange(skill.Topics.Where(t => !slugs.Contains(t.Slug)));
        }

        await db.SaveChangesAsync(cancellationToken);
    }

    private static void EnsureSqliteDirectory(string connectionString)
    {
        var path = new SqliteConnectionStringBuilder(connectionString).DataSource;
        if (Path.GetDirectoryName(path) is { Length: > 0 } directory)
        {
            Directory.CreateDirectory(directory);
        }
    }
}
