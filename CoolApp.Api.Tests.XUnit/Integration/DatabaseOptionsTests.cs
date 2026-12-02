using CoolApp.Configuration;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace CoolApp.Api.Tests.XUnit.Integration;

// Typed options that fail fast. Every test starts its own copy of the application in the
// Production environment, so nothing touches a database: in Production, MigrateOnStartup
// is off (only appsettings.Development.json turns it on).
public class DatabaseOptionsTests
{
    private static WebApplicationFactory<Program> App(string environment, params (string Key, string Value)[] settings) =>
        new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
        {
            builder.UseEnvironment(environment);
            foreach (var (key, value) in settings)
            {
                builder.UseSetting(key, value);
            }
        });

    private static DatabaseOptions Options(WebApplicationFactory<Program> app) =>
        app.Services.GetRequiredService<IOptions<DatabaseOptions>>().Value;

    [Fact]
    public void Start_InvalidCommandTimeout_FailsAtStartup()
    {
        using var app = App("Production", ("Database:CommandTimeoutSeconds", "0"));

        // The application does not start at all, and the message names the bad setting
        var error = Assert.Throws<OptionsValidationException>(() => app.CreateClient());

        Assert.Contains("CommandTimeoutSeconds", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void MigrateOnStartup_Production_IsOff()
    {
        using var app = App("Production");

        Assert.False(Options(app).MigrateOnStartup);
        Assert.Equal(30, Options(app).CommandTimeoutSeconds);
    }

    [Fact]
    public void MigrateOnStartup_Development_IsOnFromAppsettingsDevelopmentJson()
    {
        // Development migrates, so it gets its own database file, deleted afterwards
        var databasePath = Path.Combine(Path.GetTempPath(), $"studyspot-options-{Guid.NewGuid()}.db");
        try
        {
            using var app = App("Development", ("ConnectionStrings:StudySpot", $"Data Source={databasePath};Pooling=False"));

            Assert.True(Options(app).MigrateOnStartup);
        }
        finally
        {
            File.Delete(databasePath);
        }
    }
}
