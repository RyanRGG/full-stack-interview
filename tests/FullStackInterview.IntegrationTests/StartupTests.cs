using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;

namespace FullStackInterview.IntegrationTests;

public class StartupTests
{
    [Theory]
    [InlineData("File")]
    [InlineData("")]
    [InlineData("Smtp")] // No host or sender.
    public void Production_refuses_to_start_without_real_email(string mode)
    {
        using var factory = new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
        {
            builder.UseEnvironment("Production");
            builder.UseSetting("Database:Provider", "Sqlite");
            builder.UseSetting("ConnectionStrings:Default", "Data Source=:memory:");
            builder.UseSetting("App:PublicUrl", "https://example.com");
            builder.UseSetting("Email:Mode", mode);
        });

        var error = Assert.ThrowsAny<Exception>(() => factory.Server);
        Assert.Contains("Email is not configured", error.ToString());
    }
}
