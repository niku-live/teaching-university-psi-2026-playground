# Walkthrough 13: Ready to Deploy - Configuration, Health Checks, CI and a Container

This is the step-by-step walkthrough behind [Lecture 13](https://github.com/niku-live/teaching-university-psi-2026/tree/main/Lecture13). It takes the [deployment theory lecture](https://github.com/smagurauskas/software-engineering/blob/main/12-deployment.qmd) (configuration, containers, CI/CD) and applies it to StudySpot. There was no live practice lecture this week, so **this walkthrough is written to be read on your own**: every part says why, shows the change, and ends with a "Try it" check you can run. Reading it takes about 30 minutes; doing it on your own project takes longer. See [WALKTHROUGHS.md](WALKTHROUGHS.md) for the full list of per-lecture walkthroughs.

This assumes you already have a working project at the state described in [WALKTHROUGH-10.md](WALKTHROUGH-10.md) or [WALKTHROUGH-09.md](WALKTHROUGH-09.md): an ASP.NET Core API with Entity Framework Core and SQLite, migrations, and xUnit v3 integration tests with `WebApplicationFactory` (from [WALKTHROUGH-08.md](WALKTHROUGH-08.md)). Apply the same ideas to **your own team's project**: Lab Assignment #3 asks for a CI pipeline that gates every pull request, and its bonus asks for a hosted application.

The parts come in **two stages**:

1. **Stage 1 - Know how it starts (parts 1-3):** the application reads its settings from configuration, refuses to start with bad ones, and tells the outside world whether it is ready. Nothing to install.
2. **Stage 2 - Ship it (parts 4-5):** every pull request is built and tested on GitHub, and the application runs in a container. Part 4 needs only a GitHub repository; part 5 needs Docker (or Podman).

| Part | What you add | Why (theory lecture section) | Test file / check | Required? |
|---|---|---|---|---|
| 1 | `DatabaseOptions` with validation, `ValidateOnStart` | Fail fast on invalid configuration | `Integration/DatabaseOptionsTests.cs` | yes |
| 2 | `/health/live` and `/health/ready` | Health checks: live and ready | `Integration/HealthCheckTests.cs` | yes |
| 3 | Tests for which configuration source wins, user secrets | Configuration in ASP.NET | `Integration/ConfigurationPrecedenceTests.cs` | optional |
| 4 | `.github/workflows/ci.yml` | Continuous integration, GitHub Actions | the PR's checks | yes |
| 5 | `Dockerfile`, `compose.yaml`, `smoke-test.sh` | Containers, smoke test | `bash smoke-test.sh` | optional |

**Parts 1, 2 and 3 are independent of each other.** Each starts from the Lecture 10 code, changes only its own lines and adds its own test file, so you can do any of them alone or in any order. Part 4 is a new file and depends on nothing. Part 5 uses parts 1 and 2 (the container turns on migrations with part 1's option, and the smoke test waits for part 2's ready check). In this repository each part is its own commit, so its diff can be read on its own.

Run the tests after each part:

```bash
dotnet test --solution CoolApp.sln
dotnet test --solution CoolApp.sln --filter-class "*DatabaseOptionsTests"   # one test class only
```

The test counts: 37 before, +3 for part 1, +4 for part 2, +3 for part 3, so 47 with all three.

# Stage 1 - Know How It Starts

## 1. Typed Options That Fail Fast

**Why.** Until now `Program.cs` decided whether to apply migrations by the environment's *name* (`if (app.Environment.IsDevelopment())`). That mixes two questions: "which environment is this?" and "should this instance migrate?". A container running in Production with one instance may want to migrate; a developer's machine may not. The theory lecture's advice is to make such decisions *configuration*, read into a typed class, and to check that class **when the application starts**. A setting with a typo (`"CommandTimeoutSeconds": 0`) should stop the application with a clear message at startup, not show up days later as strange timeouts on the first request that happens to read it.

**The change.** A new class, `CoolApp.Api/Configuration/DatabaseOptions.cs`:

```csharp
using System.ComponentModel.DataAnnotations;

namespace CoolApp.Configuration;

public class DatabaseOptions
{
    public const string Section = "Database";

    // Apply the migrations when the application starts. Convenient for one instance (your
    // own machine, one container); with several instances starting at once, a separate
    // migration step is safer. Off unless an environment turns it on.
    public bool MigrateOnStartup { get; set; }

    // How long one SQL command may run before EF Core gives up.
    [Range(1, 60)]
    public int CommandTimeoutSeconds { get; set; } = 30;
}
```

Bind it to the `"Database"` section in `Program.cs`, right after the repository registration, and validate it when the application starts:

```csharp
builder.Services.AddOptions<DatabaseOptions>()
    .Bind(builder.Configuration.GetSection(DatabaseOptions.Section))
    .ValidateDataAnnotations()   // checks [Range], [Required], ...
    .ValidateOnStart();          // ... when the app starts, not when the options are first read
```

Use the options in two places. The `DbContext` gets the command timeout (and `StudySpotDbContext.Configure` gets a new parameter for it, passed on as `UseSqlite(connectionString, sqlite => sqlite.CommandTimeout(commandTimeoutSeconds))`):

```diff
 builder.Services.AddDbContext<StudySpotDbContext>((services, options) =>
     StudySpotDbContext.Configure(options,
         services.GetRequiredService<IConfiguration>().GetConnectionString("StudySpot")
-            ?? throw new InvalidOperationException("Connection string 'StudySpot' is missing")));
+            ?? throw new InvalidOperationException("Connection string 'StudySpot' is missing"),
+        services.GetRequiredService<IOptions<DatabaseOptions>>().Value.CommandTimeoutSeconds));
```

And the startup migration asks the option instead of the environment name:

```diff
-if (app.Environment.IsDevelopment())
+if (app.Services.GetRequiredService<IOptions<DatabaseOptions>>().Value.MigrateOnStartup)
 {
     using var scope = app.Services.CreateScope();
     await scope.ServiceProvider.GetRequiredService<StudySpotDbContext>().Database.MigrateAsync();
 }
```

Development keeps migrating, because `appsettings.Development.json` now turns it on:

```json
  "Database": {
    "MigrateOnStartup": true
  }
```

**The test** (`CoolApp.Api.Tests.XUnit/Integration/DatabaseOptionsTests.cs`) starts its own copy of the application with a bad setting and expects it not to start at all:

```csharp
[Fact]
public void Start_InvalidCommandTimeout_FailsAtStartup()
{
    using var app = App("Production", ("Database:CommandTimeoutSeconds", "0"));

    var error = Assert.Throws<OptionsValidationException>(() => app.CreateClient());

    Assert.Contains("CommandTimeoutSeconds", error.Message, StringComparison.Ordinal);
}
```

Two more tests check that Production does not migrate and Development does (from `appsettings.Development.json`).

**Try it.**

```bash
dotnet run --project CoolApp.Api -- --Database:CommandTimeoutSeconds=0
```

The application stops right away with `DataAnnotation validation failed for 'DatabaseOptions' members: 'CommandTimeoutSeconds' with the error: 'The field CommandTimeoutSeconds must be between 1 and 60.'`. (Everything after `--` goes to the application, and a command-line argument is the configuration source that wins over all the others, see part 3.) Run it again without the argument and it starts as before.

> 💡 **On your project:** look for `configuration["..."]`, `GetValue<...>("...")` and magic numbers (timeouts, page sizes, limits, URLs of other services) spread across the code. Each group becomes one options class with validation attributes.

## 2. Live and Ready Health Checks

**Why.** Whoever runs the application (Docker, a hosting platform, a load balancer, a CI smoke test) needs to ask it two different questions. **Live:** is the process running and answering at all? If not, restart it. **Ready:** can it do its job right now, so it may be sent traffic? A database that is down makes the application *not ready*, but restarting the application won't fix the database. So the live check must not depend on the database, and the ready check must.

**The change.** One package, for the database check:

```bash
dotnet add CoolApp.Api package Microsoft.Extensions.Diagnostics.HealthChecks.EntityFrameworkCore --version 10.0.14
```

Register the checks in `Program.cs` (after `AddExceptionHandler`). The tag says which endpoint runs the check:

```csharp
builder.Services.AddHealthChecks()
    .AddDbContextCheck<StudySpotDbContext>(tags: ["ready"],
        customTestQuery: async (db, cancellationToken) =>
        {
            await db.StudySessions.AsNoTracking().FirstOrDefaultAsync(cancellationToken);
            return true;
        });
```

Why the `customTestQuery`? By default the check only asks whether the database can be *connected to*. An empty or outdated database file connects fine, and then every request fails with `no such table`. Reading one session, with every mapped column, proves the schema is there too: a missing table or column throws, and the check reports `Unhealthy`. "Ready" should mean "can do its job", not "can open a file".

Map the two endpoints (before `MapControllerRoute`):

```csharp
// Live: the process runs and answers. It runs no checks.
app.MapHealthChecks("/health/live", new() { Predicate = _ => false });
// Ready: the application can do its job, so it may be sent traffic.
app.MapHealthChecks("/health/ready", new() { Predicate = check => check.Tags.Contains("ready") });
```

**The test** (`CoolApp.Api.Tests.XUnit/Integration/HealthCheckTests.cs`): with the test database both answer `200 Healthy`. With a database file in a folder that doesn't exist, the application is live but not ready. An empty database file (no tables) is not ready either:

```csharp
var live = await client.GetAsync("/health/live", Cancellation);
var ready = await client.GetAsync("/health/ready", Cancellation);

Assert.Equal(HttpStatusCode.OK, live.StatusCode);
Assert.Equal(HttpStatusCode.ServiceUnavailable, ready.StatusCode);
```

**Try it.** Run the app (`dotnet run --project CoolApp.Api`) and open `https://localhost:7039/health/ready`: it says `Healthy`. Stop it and run it with a database it can't open:

```bash
dotnet run --project CoolApp.Api -- --ConnectionStrings:StudySpot="Data Source=/no/such/folder/x.db" --Database:MigrateOnStartup=false
```

Now `/health/live` still says `Healthy`, and `/health/ready` answers `503 Unhealthy`. (Without part 1, leave out the last argument and add `--environment Production` instead, so the app doesn't try to migrate.)

## 3. Which Configuration Source Wins (optional)

**Why.** The same key can be set in several places, and ASP.NET reads them all. The source added later wins:

`appsettings.json` < `appsettings.{Environment}.json` < user secrets (Development only) < environment variables < command-line arguments

That order is what makes one image work everywhere: the defaults are in the files, and each environment overrides only what differs, from outside, usually with environment variables (where `__` stands for `:`, because not every OS allows `:` in a variable name). Part 5 uses exactly this.

**The change.** No application code changes. A test class (`CoolApp.Api.Tests.XUnit/Integration/ConfigurationPrecedenceTests.cs`) starts the application and reads its real configuration:

```csharp
[Fact]
public void ConnectionString_EnvironmentVariable_OverridesFiles()
{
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
```

An environment variable is visible to the whole test process, so the class is in a collection with `DisableParallelization = true`: it runs alone, after the tests that run in parallel. Two more tests check that the connection string comes from `appsettings.json` and that a key only `appsettings.Development.json` has is there only in Development.

> 💡 The analyzers from [WALKTHROUGH-10.md](WALKTHROUGH-10.md) refused the first name of the collection class, `EnvironmentVariablesCollection` (CA1711: don't end a type name in `Collection` unless it is one). It is called `ChangesEnvironmentVariables` now.

**Secrets never go into `appsettings.json`.** For a password or an API key on your own machine, use user secrets. They are stored in your user profile, outside the repository, and only read in Development:

```bash
dotnet user-secrets init --project CoolApp.Api
dotnet user-secrets set "ExternalApi:Key" "my-local-key" --project CoolApp.Api
```

In a deployment, the same key comes from an environment variable (`ExternalApi__Key`) or the platform's secret store. In GitHub Actions, it comes from the repository's **Settings > Secrets and variables > Actions**.

**Try it.**

```bash
ConnectionStrings__StudySpot="Data Source=other.db" dotnet run --project CoolApp.Api   # bash
$env:ConnectionStrings__StudySpot="Data Source=other.db"; dotnet run --project CoolApp.Api   # PowerShell
```

A new `other.db` file appears in the folder you ran it from: the environment variable won over `appsettings.json`. Delete it afterwards.

# Stage 2 - Ship It

## 4. Continuous Integration with GitHub Actions

**Why.** Lab Assignment #3 asks for "a CI pipeline which gates each pull request; it must have an automated tests check + at least 1 extra gate apart from tests". Continuous integration means every change is built and tested on a clean machine, not only on the author's. The result shows up on the pull request next to the code review, so a reviewer doesn't have to pull the branch to know whether it builds.

**The change.** A new file, `.github/workflows/ci.yml`. GitHub runs every `.yml` file in that folder:

```yaml
name: CI

on:
  push:
    branches: [main]
  pull_request:

jobs:
  backend:
    runs-on: ubuntu-latest
    timeout-minutes: 10          # instead of the default 6 hours, if anything hangs
    steps:
      - uses: actions/checkout@v4
      - uses: actions/setup-dotnet@v4
        with:
          dotnet-version: "10.0.x"
      - uses: actions/setup-node@v4   # a Debug build runs `npm install` for the client
        with:
          node-version: "22"
      - name: Build
        run: dotnet build CoolApp.sln
      - name: Test
        run: dotnet test --solution CoolApp.sln --no-build

  frontend:
    runs-on: ubuntu-latest
    timeout-minutes: 10
    defaults:
      run:
        working-directory: CoolApp.Client
    steps:
      - uses: actions/checkout@v4
      - uses: actions/setup-node@v4
        with:
          node-version: "22"
          cache: npm
          cache-dependency-path: CoolApp.Client/package-lock.json
      - run: npm ci
      - run: npm test
      - run: npm run build
```

The gates in it:

- **Tests:** `dotnet test` and `npm test`.
- **Extra gate 1, the coding standard:** `dotnet build` fails on any analyzer warning, because [WALKTHROUGH-10.md](WALKTHROUGH-10.md) turned on `TreatWarningsAsErrors`.
- **Extra gate 2, the production build of the client:** on CI (`CI=true`, which GitHub sets), `npm run build` fails on ESLint warnings too.

Other common extra gates: a coverage threshold, `dotnet format --verify-no-changes`, `dotnet list package --vulnerable`, a container smoke test (part 5).

**Make it a gate, not just a report.** A failing check only blocks merging once the branch requires it. In the repository on GitHub: **Settings > Branches > Add branch ruleset** (or "branch protection rule") for `main`, turn on **Require status checks to pass**, and add `backend` and `frontend`. The checks appear in that list only after the workflow has run once.

**Try it.** Push a branch with the file and open a pull request: the **Checks** tab shows both jobs running. Then make it fail on purpose: add `var unused = 1;` to any method, push, and watch the `backend` job fail on the analyzer error. Remove it again.

## 5. A Container Image (optional)

**Why.** "Hosted in some environment" (the Lab #3 bonus) almost always means a container: an image with the runtime and the published application, which runs the same on your laptop, on CI and on a server. This part needs Docker Desktop, Podman Desktop or Rancher Desktop. It uses parts 1 and 2.

**The change.** A `Dockerfile` with three stages. Only the last one becomes the image, so the image has no SDK, no Node.js and no source code:

```dockerfile
# Stage 1: the React client, built by Node.js
FROM --platform=$BUILDPLATFORM node:22-alpine AS client
WORKDIR /src/CoolApp.Client
COPY CoolApp.Client/package.json CoolApp.Client/package-lock.json ./
RUN npm ci
COPY CoolApp.Client/ ./
RUN npm run build

# Stage 2: the API, built by the .NET SDK
FROM --platform=$BUILDPLATFORM mcr.microsoft.com/dotnet/sdk:10.0 AS build
ARG TARGETARCH
WORKDIR /src
COPY Directory.Build.props .editorconfig ./
COPY CoolApp.Api/CoolApp.Api.csproj CoolApp.Api/
RUN dotnet restore CoolApp.Api -a $TARGETARCH
COPY CoolApp.Api/ CoolApp.Api/
COPY --from=client /src/CoolApp.Client/build CoolApp.Client/build/
RUN dotnet publish CoolApp.Api -a $TARGETARCH --no-restore -o /app -p:SkipClientBuild=true

# Stage 3: the image - only the ASP.NET runtime and the published application
FROM mcr.microsoft.com/dotnet/aspnet:10.0
WORKDIR /app
COPY --from=build /app .
RUN mkdir /data && chown $APP_UID /data
USER $APP_UID
EXPOSE 8080
ENTRYPOINT ["dotnet", "CoolApp.Api.dll"]
```

Things worth noticing (the theory lecture's "layer cache" section measures them):

- **Order matters.** The package files are copied and restored *before* the code, so a code change reuses the slow `npm ci` and `dotnet restore` layers from the cache.
- **`SkipClientBuild=true`.** The template's publish step runs `npm install` and `npm run build` itself. The client is already built in stage 1, so two `Condition` attributes in `CoolApp.Api.csproj` skip those steps when the property is set. A normal `dotnet publish` still builds the client.
- **`/data`, owned by the application's user.** The image runs as a non-root user, which can't write to `/app`. The SQLite file goes to `/data`, where compose mounts a volume, so the data survives a new container.

A `.dockerignore` keeps `bin/`, `obj/`, `node_modules/`, local `*.db` files, `.git` and the test projects out of what is sent to the builder.

`compose.yaml` configures the container from outside, with environment variables (part 3), and turns on migrations for this one instance (part 1):

```yaml
services:
  api:
    build: .
    image: studyspot-api
    environment:
      ConnectionStrings__StudySpot: "Data Source=/data/studyspot.db"
      Database__MigrateOnStartup: "true"
    ports:
      - "${API_PORT:-8080}:8080"
    volumes:
      - db-data:/data

volumes:
  db-data:
```

`smoke-test.sh` builds and starts it, waits for `/health/ready` (part 2), sends one real request through the database, checks that the React page is served, and removes everything again. It runs as its own Compose project on port 8099, so its cleanup (`docker compose down -v`) never touches an app, or the data, you started yourself with `docker compose up`. `.github/workflows/container.yml` runs it on every pull request, which makes it one more gate for part 4.

**Try it.**

```bash
docker compose up --build --detach
curl http://localhost:8080/health/ready        # Healthy
curl http://localhost:8080/api/studysessions   # the two sample sessions
docker compose down -v                         # stop it and delete the data
```

Open `http://localhost:8080` in the browser for the whole application, served by the container. Or run the full check in one go: `bash smoke-test.sh` (Git Bash on Windows).

> 💡 **Hosting it.** Most platforms (Azure App Service or Container Apps, Render, Fly.io, Railway and similar) can build this `Dockerfile` from your repository or run the image from a registry. Point their health check at `/health/ready`, and set the configuration (connection string, secrets) as environment variables in their settings, never in the image. With SQLite, use one instance and a persistent volume; with several instances, use a database server and a separate migration step.

## For Your Project

Before Deadline 3:

1. Add `.github/workflows/ci.yml` with your tests and at least one extra gate, and make the checks **required** for `main` (part 4). Every member should be able to say what each gate checks.
2. Move scattered settings into options classes validated on start (part 1), and keep every secret out of the repository (part 3).
3. Add `/health/live` and `/health/ready` (part 2). They cost a few lines and every hosting platform asks for one.
4. If you go for the hosting bonus: containerize (part 5), and write down how the deployment works, because everyone in the team must be able to explain it.

## Next Steps

Update `ROADMAP.md` and `README.md`'s "Current Examples". Still open from the theory lecture: deploying the image to a real environment from the pipeline (continuous delivery), and a coverage report on every pull request.

See [WALKTHROUGHS.md](WALKTHROUGHS.md) for later lectures' walkthroughs as they're added.
