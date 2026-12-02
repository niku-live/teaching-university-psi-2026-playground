using System.ComponentModel.DataAnnotations;

namespace CoolApp.Configuration;

// Typed configuration: the "Database" section of the configuration (appsettings*.json,
// environment variables, command-line arguments...) is bound to this class, so the code
// reads options.MigrateOnStartup instead of configuration["Database:MigrateOnStartup"].
// The attributes are checked once, when the application starts (see Program.cs).
public class DatabaseOptions
{
    public const string Section = "Database";

    // Apply the migrations when the application starts. Convenient for one instance (your
    // own machine, one container); with several instances starting at once, a separate
    // migration step is safer. Off unless an environment turns it on.
    public bool MigrateOnStartup { get; set; }

    // How long one SQL command may run before EF Core gives up. A typo such as 0 or 3000
    // would only show up much later, as timeouts in production - so it is validated.
    [Range(1, 60)]
    public int CommandTimeoutSeconds { get; set; } = 30;
}
