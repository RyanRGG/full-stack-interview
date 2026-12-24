using System.Text;
using FullStackInterview.Infrastructure.Email;
using FullStackInterview.Infrastructure.Identity;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.Extensions.Options;

namespace FullStackInterview.Api.Features;

public sealed class AccountEmails(UserManager<AppUser> users, EmailQueue queue, IOptions<AppOptions> options)
{
    public async Task SendConfirmationAsync(AppUser user)
    {
        var link = Link("confirm-email", user, await users.GenerateEmailConfirmationTokenAsync(user));
        queue.Enqueue(new EmailMessage(user.Email!, "Confirm your FullStackInterview email",
            $"Confirm your email address to finish creating your account:\n\n{link}\n\n" +
            "The link works for 2 hours. If you didn't sign up, ignore this message."));
    }

    public async Task SendPasswordResetAsync(AppUser user)
    {
        var link = Link("reset-password", user, await users.GeneratePasswordResetTokenAsync(user));
        queue.Enqueue(new EmailMessage(user.Email!, "Reset your FullStackInterview password",
            $"Choose a new password:\n\n{link}\n\n" +
            "The link works for 2 hours. If you didn't ask for this, ignore this message."));
    }

    /// <summary>
    /// Sent when someone registers an address that is already registered. The reset link also covers an
    /// unconfirmed account whose password was chosen by somebody else.
    /// </summary>
    public async Task SendAlreadyRegisteredAsync(AppUser user)
    {
        var link = Link("reset-password", user, await users.GeneratePasswordResetTokenAsync(user));
        queue.Enqueue(new EmailMessage(user.Email!, "You already have a FullStackInterview account",
            "Someone tried to sign up with this email address, which already has an account. " +
            $"If that was you, sign in as usual, or choose a new password:\n\n{link}\n\n" +
            "The link works for 2 hours. If it wasn't you, ignore this message."));
    }

    public static string? DecodeToken(string? token)
    {
        try
        {
            return token is null ? null : Encoding.UTF8.GetString(WebEncoders.Base64UrlDecode(token));
        }
        catch (FormatException)
        {
            return null;
        }
    }

    // The token goes in the fragment, which browsers do not send to servers, so it stays out of access logs.
    private string Link(string page, AppUser user, string token) =>
        $"{options.Value.PublicUrl.TrimEnd('/')}/{page}" +
        $"#userId={user.Id}&token={WebEncoders.Base64UrlEncode(Encoding.UTF8.GetBytes(token))}";
}
