using System.Threading.Channels;
using MailKit.Net.Smtp;
using MailKit.Security;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using MimeKit;

namespace FullStackInterview.Infrastructure.Email;

public sealed record EmailMessage(string To, string Subject, string Body);

public sealed class EmailOptions
{
    /// <summary>"File" (development only) or "Smtp".</summary>
    public string Mode { get; set; } = "";
    public string FileDirectory { get; set; } = "App_Data/mail";
    public string From { get; set; } = "";
    public string Host { get; set; } = "";
    public int Port { get; set; } = 587;
    public string? Username { get; set; }
    public string? Password { get; set; }

    /// <summary>Allows plain-text SMTP, for a local catcher such as smtp4dev.</summary>
    public bool AllowInsecure { get; set; }
}

public interface IEmailSender
{
    Task SendAsync(EmailMessage message, CancellationToken cancellationToken);
}

/// <summary>
/// Hands messages to a background worker. Requests therefore take the same time whether or not an
/// account exists. The queue is in memory: a message pending at shutdown is lost and must be requested again.
/// </summary>
public sealed class EmailQueue
{
    private readonly Channel<EmailMessage> _channel =
        Channel.CreateBounded<EmailMessage>(new BoundedChannelOptions(1000) { FullMode = BoundedChannelFullMode.DropWrite });

    public void Enqueue(EmailMessage message) => _channel.Writer.TryWrite(message);

    public IAsyncEnumerable<EmailMessage> ReadAllAsync(CancellationToken cancellationToken) =>
        _channel.Reader.ReadAllAsync(cancellationToken);
}

public sealed class EmailWorker(EmailQueue queue, IEmailSender sender, ILogger<EmailWorker> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        await foreach (var message in queue.ReadAllAsync(stoppingToken))
        {
            for (var attempt = 1; attempt <= 3; attempt++)
            {
                try
                {
                    await sender.SendAsync(message, stoppingToken);
                    break;
                }
                catch (Exception ex) when (ex is not OperationCanceledException)
                {
                    // The recipient is left out of the log on purpose.
                    logger.LogError(ex, "Sending \"{Subject}\" failed on attempt {Attempt}", message.Subject, attempt);
                    await Task.Delay(TimeSpan.FromSeconds(attempt * 2), stoppingToken);
                }
            }
        }
    }
}

/// <summary>Writes each message to a text file instead of sending it.</summary>
public sealed class FileEmailSender(IOptions<EmailOptions> options, ILogger<FileEmailSender> logger) : IEmailSender
{
    public async Task SendAsync(EmailMessage message, CancellationToken cancellationToken)
    {
        var directory = Directory.CreateDirectory(options.Value.FileDirectory).FullName;
        var path = Path.Combine(directory, $"{DateTime.UtcNow:yyyyMMdd-HHmmss-fff}-{Guid.NewGuid():N}.txt");
        var text = $"To: {message.To}\nSubject: {message.Subject}\n\n{message.Body}\n";

        // Rename into place so that a reader never sees a partial file.
        await File.WriteAllTextAsync(path + ".tmp", text, cancellationToken);
        File.Move(path + ".tmp", path);
        logger.LogInformation("Development email written to {Path}", path);
    }
}

public sealed class SmtpEmailSender(IOptions<EmailOptions> options) : IEmailSender
{
    public async Task SendAsync(EmailMessage message, CancellationToken cancellationToken)
    {
        var settings = options.Value;
        var mime = new MimeMessage { Subject = message.Subject, Body = new TextPart("plain") { Text = message.Body } };
        mime.From.Add(MailboxAddress.Parse(settings.From));
        mime.To.Add(MailboxAddress.Parse(message.To));

        using var client = new SmtpClient();
        var security = settings switch
        {
            { AllowInsecure: true } => SecureSocketOptions.StartTlsWhenAvailable,
            { Port: 465 } => SecureSocketOptions.SslOnConnect,
            _ => SecureSocketOptions.StartTls,
        };
        await client.ConnectAsync(settings.Host, settings.Port, security, cancellationToken);
        if (!string.IsNullOrEmpty(settings.Username))
        {
            await client.AuthenticateAsync(settings.Username, settings.Password ?? "", cancellationToken);
        }

        await client.SendAsync(mime, cancellationToken);
        await client.DisconnectAsync(true, cancellationToken);
    }
}

public static class EmailSetup
{
    public static IServiceCollection AddAppEmail(
        this IServiceCollection services, IConfiguration configuration, IHostEnvironment environment)
    {
        var section = configuration.GetSection("Email");
        services.Configure<EmailOptions>(section);
        services.AddSingleton<EmailQueue>();
        services.AddHostedService<EmailWorker>();

        var settings = section.Get<EmailOptions>() ?? new EmailOptions();
        switch (settings.Mode.ToLowerInvariant())
        {
            case "file" when !environment.IsProduction():
                services.AddSingleton<IEmailSender, FileEmailSender>();
                break;
            case "smtp" when settings.Host.Length > 0 && settings.From.Length > 0:
                services.AddSingleton<IEmailSender, SmtpEmailSender>();
                break;
            default:
                throw new InvalidOperationException(
                    "Email is not configured. Set Email:Mode to 'Smtp' with Email:Host and Email:From. " +
                    "'File' mode writes sign-in links to disk and is refused in Production.");
        }

        return services;
    }
}
