using System.Collections.Concurrent;
using FullStackInterview.Infrastructure.Email;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;

namespace FullStackInterview.IntegrationTests;

/// <summary>Runs the real application against a throwaway database that belongs to one test class.</summary>
public abstract class AppFixture : IAsyncLifetime
{
    private readonly List<TestApp> _apps = [];
    public TestApp App { get; private set; } = null!;

    protected abstract string Provider { get; }
    protected abstract Task<string> CreateDatabaseAsync();
    protected abstract Task DropDatabaseAsync();
    private string ConnectionString { get; set; } = "";

    public virtual async ValueTask InitializeAsync()
    {
        ConnectionString = await CreateDatabaseAsync();
        App = StartApp();
    }

    /// <summary>Starts another instance on the same database, as after a restart.</summary>
    public TestApp StartApp(int authRequestsPerMinute = 100_000)
    {
        var app = new TestApp(Provider, ConnectionString, authRequestsPerMinute);
        _ = app.Server;
        _apps.Add(app);
        return app;
    }

    public async ValueTask DisposeAsync()
    {
        foreach (var app in _apps)
        {
            await app.DisposeAsync();
        }

        if (ConnectionString.Length > 0)
        {
            await DropDatabaseAsync();
        }

        GC.SuppressFinalize(this);
    }
}

public sealed class SqliteFixture : AppFixture
{
    private readonly string _path = Path.Combine(Path.GetTempPath(), $"fsi-test-{Guid.NewGuid():N}.db");
    protected override string Provider => "Sqlite";
    protected override Task<string> CreateDatabaseAsync() => Task.FromResult($"Data Source={_path}");

    protected override Task DropDatabaseAsync()
    {
        SqliteConnection.ClearAllPools();
        File.Delete(_path);
        return Task.CompletedTask;
    }
}

/// <summary>Needs FSI_TEST_POSTGRES: a connection string whose user may create databases.</summary>
public sealed class PostgresFixture : AppFixture
{
    private static readonly string? Server = Environment.GetEnvironmentVariable("FSI_TEST_POSTGRES");
    private readonly string _name = $"fsi_test_{Guid.NewGuid():N}";
    protected override string Provider => "Postgres";

    /// <summary>Call from the test class constructor. xUnit reports a skip inside a fixture as a failure.</summary>
    public static void SkipWithoutServer() =>
        Assert.SkipWhen(string.IsNullOrEmpty(Server), "FSI_TEST_POSTGRES is not set, so PostgreSQL was not tested.");

    public override ValueTask InitializeAsync() =>
        string.IsNullOrEmpty(Server) ? ValueTask.CompletedTask : base.InitializeAsync();

    protected override async Task<string> CreateDatabaseAsync()
    {
        await ExecuteAsync($"CREATE DATABASE {_name}");
        return new NpgsqlConnectionStringBuilder(Server) { Database = _name }.ConnectionString;
    }

    protected override Task DropDatabaseAsync() => ExecuteAsync($"DROP DATABASE {_name} WITH (FORCE)");

    private static async Task ExecuteAsync(string sql)
    {
        await using var source = NpgsqlDataSource.Create(Server!);
        await using var command = source.CreateCommand(sql);
        await command.ExecuteNonQueryAsync();
    }
}

public sealed class TestApp(string provider, string connectionString, int authRequestsPerMinute)
    : WebApplicationFactory<Program>
{
    public CapturedEmail Email { get; } = new();

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Development");
        builder.UseSetting("Database:Provider", provider);
        builder.UseSetting("Database:MigrateOnStartup", "true");
        builder.UseSetting("ConnectionStrings:Default", connectionString);
        builder.UseSetting("RateLimiting:AuthRequestsPerMinute", authRequestsPerMinute.ToString());
        builder.UseSetting("Logging:LogLevel:Default", "Error");
        builder.UseSetting("Logging:LogLevel:Microsoft.AspNetCore", "Error");
        builder.UseSetting("Logging:LogLevel:Microsoft.EntityFrameworkCore", "Error");
        builder.ConfigureTestServices(services =>
        {
            services.AddSingleton<IEmailSender>(Email);

            // Check on every request, so that ended sessions are visible at once.
            services.Configure<SecurityStampValidatorOptions>(o => o.ValidationInterval = TimeSpan.Zero);
        });
    }
}

public sealed class CapturedEmail : IEmailSender
{
    private readonly ConcurrentQueue<EmailMessage> _messages = new();

    public Task SendAsync(EmailMessage message, CancellationToken cancellationToken)
    {
        _messages.Enqueue(message);
        return Task.CompletedTask;
    }

    public int CountFor(string to) => _messages.Count(m => m.To == to);

    /// <summary>Waits for the nth message to an address; delivery happens in the background.</summary>
    public async Task<EmailMessage> WaitAsync(string to, int number = 1)
    {
        var deadline = DateTime.UtcNow.AddSeconds(10);
        while (DateTime.UtcNow < deadline)
        {
            if (_messages.Where(m => m.To == to).ElementAtOrDefault(number - 1) is { } message)
            {
                return message;
            }

            await Task.Delay(10);
        }

        throw new TimeoutException($"Message {number} never arrived.");
    }
}
