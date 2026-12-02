using CoolApp.Caching;
using CoolApp.Configuration;
using CoolApp.Data;
using CoolApp.ExceptionHandling;
using CoolApp.Repositories;
using CoolApp.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

var builder = WebApplication.CreateBuilder(args);

// Add services to the container.

builder.Services.AddControllersWithViews()
    // Serialize enums (e.g. StudySession.Status) as their names ("Scheduled") instead
    // of the underlying number - readable in Swagger, the .http responses, and the UI.
    .AddJsonOptions(options => options.JsonSerializerOptions.Converters.Add(new System.Text.Json.Serialization.JsonStringEnumConverter()));
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();

// Dependency Injection: tell the container which concrete type to hand out whenever a
// constructor asks for an abstraction. The controller asks for IStudySessionService, the
// service asks for IStudySessionRepository - neither one creates what it depends on.
//
// The connection string comes from configuration (appsettings.json locally), never from
// the code. It's read inside the lambda, when the first DbContext is created, so the
// integration tests can point the app at their own database.
//
// AddDbContext registers the DbContext as scoped (one per request), so the repository
// that depends on it is scoped too - a singleton repository would hold on to one
// DbContext forever (a "captive dependency"). Swapping InMemoryStudySessionRepository
// for EfStudySessionRepository is the only change the rest of the app needs.
builder.Services.AddDbContext<StudySpotDbContext>((services, options) =>
    StudySpotDbContext.Configure(options,
        services.GetRequiredService<IConfiguration>().GetConnectionString("StudySpot")
            ?? throw new InvalidOperationException("Connection string 'StudySpot' is missing"),
        services.GetRequiredService<IOptions<DatabaseOptions>>().Value.CommandTimeoutSeconds));
builder.Services.AddScoped<IStudySessionRepository, EfStudySessionRepository>();

// Typed options. ValidateOnStart: invalid configuration stops the application when it
// starts, with every problem listed, instead of failing the first request that reads it.
builder.Services.AddOptions<DatabaseOptions>()
    .Bind(builder.Configuration.GetSection(DatabaseOptions.Section))
    .ValidateDataAnnotations()
    .ValidateOnStart();

// The generic cache, registered once for every type argument (an "open generic"): whoever
// asks for ICache<int, StudySession?> - or any other ICache<TKey, TValue> - gets an
// InMemoryCache<int, StudySession?>. A singleton, so every request shares the same one.
builder.Services.AddSingleton(typeof(ICache<,>), typeof(InMemoryCache<,>));

// The controller asks for IStudySessionService and gets the caching decorator, which wraps
// the real StudySessionService (registered as itself, so the decorator can ask for it).
builder.Services.AddScoped<StudySessionService>();
builder.Services.AddScoped<IStudySessionService, CachedStudySessionService>();

// Errors as RFC 9457 "problem details" JSON. Exceptions that reach UseExceptionHandler
// (below) go through the registered IExceptionHandlers in order; one that no handler
// takes becomes a plain 500 problem.
builder.Services.AddProblemDetails();
builder.Services.AddExceptionHandler<StudySessionConflictExceptionHandler>();

// Health checks: "ready" lists what the application needs to serve requests - here, the
// database. Being able to connect is not enough: an empty or outdated database file connects
// fine and then fails every request. So the check reads one session, with every mapped
// column - a missing table or column throws, and the check reports Unhealthy.
builder.Services.AddHealthChecks()
    .AddDbContextCheck<StudySpotDbContext>(tags: ["ready"],
        customTestQuery: async (db, cancellationToken) =>
        {
            await db.StudySessions.AsNoTracking().FirstOrDefaultAsync(cancellationToken);
            return true;
        });

var app = builder.Build();

// Create or upgrade the database to the latest migration (UseSeeding then adds the sample
// sessions). Turned on by configuration (Database:MigrateOnStartup), not by the environment
// name: appsettings.Development.json turns it on for your machine, and a container can
// turn it on with an environment variable. A DbContext is scoped, so it has to come
// from a scope - there is no request (and so no request scope) while the app starts.
if (app.Services.GetRequiredService<IOptions<DatabaseOptions>>().Value.MigrateOnStartup)
{
    using var scope = app.Services.CreateScope();
    await scope.ServiceProvider.GetRequiredService<StudySpotDbContext>().Database.MigrateAsync();
}

// Configure the HTTP request pipeline.
app.UseExceptionHandler();

if (!app.Environment.IsDevelopment())
{
    // The default HSTS value is 30 days. You may want to change this for production scenarios, see https://aka.ms/aspnetcore-hsts.
    app.UseHsts();
}

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

app.UseHttpsRedirection();
app.UseStaticFiles();
app.UseRouting();


// Live: the process runs and answers. It runs no checks, so a slow database can't make it
// fail (a platform restarts a container whose live check fails - restarting won't fix the database).
app.MapHealthChecks("/health/live", new() { Predicate = _ => false });
// Ready: the application can do its job, so it may be sent traffic.
app.MapHealthChecks("/health/ready", new() { Predicate = check => check.Tags.Contains("ready") });

app.MapControllerRoute(
    name: "default",
    pattern: "{controller}/{action=Index}/{id?}");

app.MapFallbackToFile("index.html");

app.Run();
