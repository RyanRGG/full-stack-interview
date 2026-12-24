using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Mvc.Testing.Handlers;

namespace FullStackInterview.IntegrationTests;

/// <summary>Behaves like the browser client: keeps cookies and sends the CSRF token of the current session.</summary>
public sealed partial class ApiClient(TestApp app, CookieContainer? cookies = null)
{
    public const string Password = "correct horse battery";
    public CookieContainer Cookies { get; } = cookies ?? new CookieContainer();
    private HttpClient? _http;
    public HttpClient Http => _http ??= app.CreateDefaultClient(new CookieContainerHandler(Cookies));

    public async Task<JsonElement> SessionAsync() => await Http.GetFromJsonAsync<JsonElement>("/api/auth/session");

    public async Task<HttpResponseMessage> SendAsync(HttpMethod method, string path, object? body = null)
    {
        var token = (await SessionAsync()).GetProperty("csrfToken").GetString();
        using var request = new HttpRequestMessage(method, path) { Content = JsonContent.Create(body ?? new { }) };
        request.Headers.Add("X-CSRF-Token", token);
        return await Http.SendAsync(request);
    }

    public Task<HttpResponseMessage> PostAsync(string path, object? body = null) => SendAsync(HttpMethod.Post, path, body);
    public Task<HttpResponseMessage> PutAsync(string path, object body) => SendAsync(HttpMethod.Put, path, body);

    public Task<HttpResponseMessage> LoginAsync(string email, string password = Password) =>
        PostAsync("/api/auth/login", new { email, password });

    /// <summary>Registers, confirms through the emailed link, and signs in.</summary>
    public async Task<string> SignUpAsync()
    {
        var email = NewEmail();
        await Expect(HttpStatusCode.Accepted, PostAsync("/api/auth/register", new { email, password = Password }));
        await Expect(HttpStatusCode.NoContent,
            PostAsync("/api/auth/confirm-email", Link((await app.Email.WaitAsync(email)).Body)));
        await Expect(HttpStatusCode.NoContent, LoginAsync(email));
        return email;
    }

    public static string NewEmail() => $"dev-{Guid.NewGuid():N}@example.com";

    public static EmailLink Link(string body)
    {
        var match = LinkPattern().Match(body);
        Assert.True(match.Success, "The message has no account link.");
        return new EmailLink(match.Groups[1].Value, match.Groups[2].Value);
    }

    public static async Task<HttpResponseMessage> Expect(HttpStatusCode status, Task<HttpResponseMessage> pending)
    {
        var response = await pending;
        Assert.True(status == response.StatusCode,
            $"Expected {status}, got {response.StatusCode}: {await response.Content.ReadAsStringAsync()}");
        return response;
    }

    [GeneratedRegex(@"^http://localhost:5173/[a-z-]+#userId=([0-9a-f-]+)&token=(\S+)$", RegexOptions.Multiline)]
    private static partial Regex LinkPattern();
}

public sealed record EmailLink(string UserId, string Token);
