using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace CoolApp.Api.Tests.XUnit.Integration;

// One test sets an environment variable, which every application started at the same time
// would see too - so this collection runs on its own, after the tests that run in parallel.
[CollectionDefinition(DisableParallelization = true)]
public class ChangesEnvironmentVariables;

// The same key can be set in several configuration sources, and the source added later wins:
//   appsettings.json < appsettings.{Environment}.json < user secrets (Development only)
//   < environment variables < command-line arguments
// The tests read the real files of CoolApp.Api. Production, so nothing touches a database.
[Collection(typeof(ChangesEnvironmentVariables))]
public class ConfigurationPrecedenceTests
{
    private const string ConnectionStringKey = "ConnectionStrings:StudySpot";

    // A key only appsettings.Development.json sets
    private const string SpaProxyLogLevelKey = "Logging:LogLevel:Microsoft.AspNetCore.SpaProxy";

    // Starts the application in the given environment and reads one key of its configuration
    private static string? Read(string environment, string key)
    {
        using var app = new WebApplicationFactory<Program>().WithWebHostBuilder(builder => builder.UseEnvironment(environment));
        return app.Services.GetRequiredService<IConfiguration>()[key];
    }

    [Fact]
    public void ConnectionString_OnlyInBaseFile_ComesFromAppsettingsJson() =>
        Assert.Equal("Data Source=studyspot.db", Read("Production", ConnectionStringKey));

    [Fact]
    public void SpaProxyLogLevel_Development_ComesFromAppsettingsDevelopmentJson()
    {
        // Development migrates the database when it starts: give it a throwaway file
        var databasePath = Path.Combine(Path.GetTempPath(), $"studyspot-config-{Guid.NewGuid()}.db");
        Environment.SetEnvironmentVariable("ConnectionStrings__StudySpot", $"Data Source={databasePath};Pooling=False");
        try
        {
            Assert.Equal("Information", Read("Development", SpaProxyLogLevelKey));
        }
        finally
        {
            Environment.SetEnvironmentVariable("ConnectionStrings__StudySpot", null);
            File.Delete(databasePath);
        }

        Assert.Null(Read("Production", SpaProxyLogLevelKey));
    }

    [Fact]
    public void ConnectionString_EnvironmentVariable_OverridesFiles()
    {
        // `__` stands for the `:` section separator, which not every OS allows in variable names
        Environment.SetEnvironmentVariable("ConnectionStrings__StudySpot", "Data Source=/data/studyspot.db");
        try
        {
            Assert.Equal("Data Source=/data/studyspot.db", Read("Production", ConnectionStringKey));
        }
        finally
        {
            Environment.SetEnvironmentVariable("ConnectionStrings__StudySpot", null);
        }
    }
}
