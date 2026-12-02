using System.Net;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;

namespace CoolApp.Api.Tests.XUnit.Integration;

// Live and ready are different questions: "is the process running?" and "can it do its job?".
public class HealthCheckTests(StudySpotApiFactory factory)
{
    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    [Theory]
    [InlineData("/health/live")]
    [InlineData("/health/ready")]
    public async Task Health_DatabaseReachable_Healthy(string url)
    {
        var response = await factory.CreateClient().GetAsync(url, Cancellation);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("Healthy", await response.Content.ReadAsStringAsync(Cancellation));
    }

    [Fact]
    public async Task Health_DatabaseUnreachable_LiveButNotReady()
    {
        // A database file in a folder that doesn't exist: SQLite can't open it. Production,
        // so the application doesn't try to migrate it when it starts.
        var missing = Path.Combine(Path.GetTempPath(), $"no-such-folder-{Guid.NewGuid()}", "studyspot.db");
        using var app = new WebApplicationFactory<Program>().WithWebHostBuilder(builder => builder
            .UseEnvironment("Production")
            .UseSetting("ConnectionStrings:StudySpot", $"Data Source={missing}"));
        var client = app.CreateClient();

        var live = await client.GetAsync("/health/live", Cancellation);
        var ready = await client.GetAsync("/health/ready", Cancellation);

        Assert.Equal(HttpStatusCode.OK, live.StatusCode);
        Assert.Equal(HttpStatusCode.ServiceUnavailable, ready.StatusCode);
    }
}
