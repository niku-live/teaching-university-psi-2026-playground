# StudySpot

StudySpot is a small app for finding and hosting study sessions for your courses: see what's on this week, or add your own session for others to join.

## Team

**Product:** StudySpot
**Team:** Team StudySpot
**Team leader:** Ieva Petraitytė

### Team Members

- Ieva Petraitytė (Team Leader, Backend) - _ieva-petraityte_
- Tomas Jonaitis (Backend) - _tjonaitis_
- Marta Rimkutė (Frontend) - _mrimkute_
- Dovydas Kazlauskas (Frontend, QA) - _dovydask_

_These team members are made up for this demo project - they are not real people._

> [!WARNING]
> This is the **live demonstration project** for the **Software Development I (PSI) 2026 Fall** course, not a production app. Some commits deliberately show incomplete solutions, trade-offs, or bad practices for teaching purposes. Course notes and lecture materials are maintained in the [PSI 2026 course repository](https://github.com/niku-live/teaching-university-psi-2026); student teams should follow the assignment requirements there rather than copy this repository as their submission.

## From Template to Product

New to the template? [WALKTHROUGH-01.md](WALKTHROUGH-01.md) covers preparing your computer (SDKs, Git, an IDE) and creating a new project from the ASP.NET Core + React template from scratch, across the command line, Visual Studio, VS Code, and Rider. See [WALKTHROUGHS.md](WALKTHROUGHS.md) for the full list of per-lecture walkthroughs, including later lectures' changes.

This repository started from that plain template (see the [`lectures/00`](https://github.com/niku-live/teaching-university-psi-2026-playground/tree/lectures/00) branch for that starting point). During [Lecture 01](https://github.com/niku-live/teaching-university-psi-2026/tree/main/Lecture01) we turned it into the beginning of StudySpot by:

1. Writing this README to describe the actual product, instead of the template's generic scaffolding text.
2. Writing a [ROADMAP.md](ROADMAP.md) with Alpha/Beta/Final scope.
3. Replacing the placeholder landing page with real copy about StudySpot.
4. Replacing the sample `WeatherForecast` model + endpoint with a real `StudySession` model and API (`Models/StudySession.cs`, `Controllers/StudySessionsController.cs`).
5. Deleting template boilerplate we no longer need (the `Counter` demo page and the old `FetchData` page).

Your own team repository should go through the same steps this week &mdash; see the [Lecture 01 homework](https://github.com/niku-live/teaching-university-psi-2026/blob/main/Lecture01/TODO-LIST.md).

## End-to-End Scenario

Ieva is studying for the Software Development I exam and wants company. She opens StudySpot, browses the sessions listed for her course, and finds one hosted by Tomas at the library at 6pm. She shows up, and they study together. If nothing on the list fits her schedule, she posts her own session instead, and other students can find and join it the same way.

## Roadmap

See [ROADMAP.md](ROADMAP.md).

## Technology Baseline

- .NET 10 LTS and ASP.NET Core
- C# with nullable reference types enabled
- React 18 and JavaScript
- Bootstrap 5

The frontend was inherited from the older ASP.NET Core React template and still uses Create React App. Keeping that implementation visible gives us a realistic codebase to inspect and improve during the course.

## Contributing

Branch naming, code formatting, pull request process, and who owns what: see [CONTRIBUTING.md](CONTRIBUTING.md). Every new pull request also gets [`.github/pull_request_template.md`](.github/pull_request_template.md) pre-filled, and [`.github/CODEOWNERS`](.github/CODEOWNERS) auto-requests the right reviewer.

## Prerequisites

See [WALKTHROUGH-01.md](WALKTHROUGH-01.md) for a guided setup. In short, you'll need:

- [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0)
- A current [Node.js LTS](https://nodejs.org/) release with npm
- [Visual Studio 2022](https://visualstudio.microsoft.com/vs/) with the ASP.NET and web development workload, [Visual Studio Code](https://code.visualstudio.com/) with C# Dev Kit, or JetBrains Rider
- A trusted ASP.NET Core development certificate: `dotnet dev-certs https --trust`

## Build and Run

From the repository root (the solution, `CoolApp.sln`, is here; the API is in `CoolApp.Api/` and the React app in `CoolApp.Client/`):

```pwsh
dotnet restore
dotnet build
dotnet run --project CoolApp.Api
```

On the first Debug build, MSBuild installs the frontend dependencies. Running the backend starts the React development server through the ASP.NET Core SPA proxy. Open the HTTPS address printed by `dotnet run` (the default project profile uses `https://localhost:7039`).

Useful frontend commands can also be run directly:

```pwsh
cd CoolApp.Client
npm ci
npm test
npm run test:coverage
npm run build
```

Or run the whole application in a container (needs Docker; see WALKTHROUGH-13):

```pwsh
docker compose up --build --detach   # then open http://localhost:8080
docker compose down -v
```

## Project Map

| Path | Purpose |
| --- | --- |
| `CoolApp.sln` | The solution: every project in the repository |
| `CoolApp.Api/` | The ASP.NET Core project (`CoolApp.Api.csproj`): the API, plus the SPA proxy that starts the React app in development and bundles it on publish |
| `CoolApp.Api/Program.cs` | Configures the ASP.NET Core application and HTTP pipeline |
| `CoolApp.Api/Models/` | Backend domain models |
| `CoolApp.Api/Controllers/` | Backend API controllers - HTTP in, HTTP out, no business rules |
| `CoolApp.Api/Dtos/` | The API contract (Lecture 10): `StudySessionDto` (responses), `CreateStudySessionDto`/`UpdateStudySessionDto` (requests) and the mappings to and from the entity |
| `CoolApp.Api/Services/` | `IStudySessionService` and `StudySessionService`: the app's rules (filtering, ordering, ratings); `CachedStudySessionService` caches sessions by id around it |
| `CoolApp.Api/Caching/` | The generic `ICache<TKey, TValue>` and its thread-safe `InMemoryCache<TKey, TValue>` on a `ConcurrentDictionary` (Lecture 10) |
| `CoolApp.Api/Repositories/` | `IStudySessionRepository` and its two implementations: `EfStudySessionRepository` (the app, SQLite via Entity Framework Core) and `InMemoryStudySessionRepository` (the unit tests) |
| `CoolApp.Api/Data/` | `StudySpotDbContext`: the Entity Framework model, its configuration and the sample data |
| `CoolApp.Api/Migrations/` | Entity Framework migrations, generated with `dotnet ef migrations add` and applied on startup when `Database:MigrateOnStartup` is on (Development, the container) |
| `CoolApp.Api/Configuration/` | `DatabaseOptions`: typed configuration, validated when the app starts (Lecture 13) |
| `CoolApp.Api/Exceptions/`, `CoolApp.Api/ExceptionHandling/` | `StudySessionConflictException` and the `IExceptionHandler` that turns it into a `409 Conflict` for every endpoint |
| `CoolApp.Api.Tests.XUnit/` | xUnit v3 tests for the API: `Unit/` (service, `Rating`, a copying fake repository, the controller with an NSubstitute service) and `Integration/` (the real API via `WebApplicationFactory`, with its own SQLite database file) - run with `dotnet test` from the root |
| `CoolApp.Api.Tests.NUnit/`, `CoolApp.Api.Tests.MSTest/` | The same tests written with NUnit and with MSTest, to compare the three frameworks side by side. They are not in `CoolApp.sln`, so run them by name: `dotnet test --project CoolApp.Api.Tests.NUnit` |
| `CoolApp.Client/tests/` | Jest + React Testing Library tests for the React app, kept out of `src/` - run with `npm test` (or `npm run test:coverage`) in `CoolApp.Client/` |
| `global.json` | Selects Microsoft.Testing.Platform as the `dotnet test` runner |
| `Directory.Build.props`, `.editorconfig` | The coding standard every .NET project gets, checked by the build: analyzers, style rules, and the exceptions with their reasons (Lecture 10) |
| `dotnet-tools.json` | Local .NET tools (ReportGenerator for coverage reports, `dotnet ef` for migrations) - run `dotnet tool restore` once after cloning |
| `CoolApp.Api/Pages/` | Server-rendered error page support |
| `CoolApp.Client/` | The React app (its own `package.json`), next to the API rather than inside it |
| `CoolApp.Client/src/` | React application source |
| `CoolApp.Client/src/components/` | Example UI components |
| `CoolApp.Api/appsettings*.json` | Backend configuration |
| `CoolApp.Api/Properties/launchSettings.json` | Local development profiles and URLs |
| `CoolApp.Api/CoolApp.http` | REST Client requests for testing the API (see [File Formats & Tools](https://github.com/niku-live/teaching-university-psi-2026#http-request-files-http) in the course repo) |
| `.github/workflows/` | GitHub Actions: `ci.yml` (build and tests on every pull request) and `container.yml` (the image smoke test) - Lecture 13 |
| `Dockerfile`, `.dockerignore`, `compose.yaml`, `smoke-test.sh` | The container image, how to run it with its configuration and a volume, and a script that checks it really starts (Lecture 13) |
| `docs/definition-of-done.md` | Shared checklist for when a change counts as finished |
| `.github/pull_request_template.md` | Checklist every pull request starts from |
| `CONTRIBUTING.md` | Branch naming, formatting, and the pull request process |
| `.github/CODEOWNERS` | Who gets auto-requested for review, by path |

## Current Examples

- A full CRUD ASP.NET Core API for study sessions (`GET`/`POST`/`PUT`/`DELETE /api/studysessions`)
- Server-side validation on the `StudySession` model (`DataAnnotations` + a custom `IValidatableObject` check), enforced automatically by `[ApiController]` model binding - invalid data gets a `400 Bad Request` with details, without any manual checks in the controller
- Client-side validation on the "Host a new study session" form, with the same errors shown whether they come from the browser or the API
- A sessions page designed for the moments things go wrong (Lecture 11, UI/UX): "Still loading..." after 1 s, a failed load with "Try again", no silent failures when offline or when a rating fails, one error message per cause, focus on the first field to fix, a confirmed and highlighted new session, and an empty list that offers the next step - each with its own test in `CoolApp.Client/tests/ux/`
- Interactive API documentation via Swagger UI (`/swagger`, Development environment only)
- A React form for creating a study session from the UI, not just the API
- `CoolApp.http` - ready-made REST Client requests exercising the full CRUD API (`GET`/`POST`/`PUT`/`DELETE`), including an invalid request to see the validation error shape
- React routing and reusable components
- Client-to-server API calls through the development proxy
- Development and production SPA build integration
- A pull request template and definition of done, so "done" means the same thing for everyone on the team
- `CONTRIBUTING.md` and `.github/CODEOWNERS`, so the process (branching, formatting, review routing) is written down once instead of tribal knowledge
- A `SessionStatus` enum (`Scheduled`/`Full`), computed from `SeatsAvailable` instead of scattering `if` checks on a raw number
- `StudySessionSummary`, an immutable `record` returned by `GET /api/studysessions/summary` alongside the full `StudySession` `class`
- `StudySessionExtensions.UpcomingOnly()`, an extension method using LINQ to filter out past sessions, with an optional `asOf` parameter for testability
- `StudySession` implements `IComparable<StudySession>`, so `List<StudySession>.Sort()` orders sessions by start time with no comparer needed
- `StartsAt` is a `DateTimeOffset`, not a bare `DateTime` - the API and the browser form both deal in explicit, unambiguous instants instead of a timestamp whose timezone has to be guessed
- A `/session-summaries` page rendering `GET /api/studysessions/summary`'s results, so the endpoint has a real consumer beyond `CoolApp.http`
- A `Rating` value type (a plain `struct`, not a `record struct` - no built-in `==`) enforcing 1-5 at construction, plus a per-session `HostRating` set via `PUT /api/studysessions/{id}/rating` and shown read-only on `/session-summaries` - an early building block for Final's ratings feature
- Giving a rating from the UI: a "Rate..." dropdown on `/study-sessions`, next to each session's current rating (or "Not rated")
- `GET /api/studysessions` filters by course and minimum seats available (Beta's "Filter sessions by course" feature), and can preview a future moment via `?asOf=...` - a real, non-default use of `UpcomingOnly`'s optional argument
- `StudySessionExtensions.Filter()`, where `GET /api/studysessions/summary` calling `Filter(minSeatsAvailable: ...)` shows named arguments being *necessary*, not just readable: skipping `course` (Filter's first parameter) to reach the second has no positional syntax at all
- Controller / service / repository split: `StudySessionsController` only translates HTTP (depending on `IStudySessionService`), `StudySessionService` holds the rules, and `IStudySessionRepository` hides where sessions are stored - all wired together with Dependency Injection in `Program.cs` (SOLID: single responsibility, dependency inversion)
- Automated tests: xUnit v3 unit, controller and integration tests (`dotnet test`), the same tests in NUnit and MSTest for comparison, Jest + React Testing Library frontend tests (`npm test` in `CoolApp.Client/`), and one coverage report for both via `--coverage`, `npm run test:coverage` and ReportGenerator (see WALKTHROUGH-08)
- Async all the way down: controller actions, the service and the repository are `async`, and each request's `CancellationToken` is passed to the repository, which stops work for a cancelled request
- Sessions are stored in SQLite with Entity Framework Core (`StudySpotDbContext`, `EfStudySessionRepository`), with migrations applied and sample data seeded on startup in Development - swapped in behind `IStudySessionRepository` with one line in `Program.cs` (see WALKTHROUGH-09)
- Optimistic concurrency: every session has a `Version`; a `PUT` with an outdated version throws our own `StudySessionConflictException`, which `StudySessionConflictExceptionHandler` (an `IExceptionHandler`) turns into a `409 Conflict` problem details response instead of silently overwriting someone else's change
- The coding standard is checked by the build: `Directory.Build.props` (recommended analyzers, style rules enforced in the build, warnings as errors) and `.editorconfig` (style rules, complexity rules, and every exception with its reason) - see WALKTHROUGH-10
- Request and response DTOs (`CoolApp.Api/Dtos/`): the controller takes `CreateStudySessionDto`/`UpdateStudySessionDto` and returns `StudySessionDto`, so the EF entity is no longer the API contract and a client can't over-post fields like `version`
- A generic `ICache<TKey, TValue>` with a thread-safe `InMemoryCache<TKey, TValue>` on a `ConcurrentDictionary`, registered once as an open generic singleton and shared by every request through `CachedStudySessionService`, a decorator around the service whose generic `ChangeThenForgetAsync<TResult>` method invalidates the cache after every change
- Optional mutation testing with Stryker.NET (`dotnet stryker`, a local tool)
- Typed configuration that fails fast (Lecture 13): `DatabaseOptions` (`Database:MigrateOnStartup`, `Database:CommandTimeoutSeconds`) bound from configuration and validated with `ValidateOnStart`, so a bad setting stops the app at startup - see WALKTHROUGH-13
- Health checks: `/health/live` (the process answers) and `/health/ready` (the database can be reached), for Docker, hosting platforms and smoke tests
- Continuous integration: `.github/workflows/ci.yml` builds and tests the API and the client on every pull request, and `container.yml` builds the image and runs `smoke-test.sh`
- A container image: a three-stage `Dockerfile` (Node.js for the client, the .NET SDK for the API, the ASP.NET runtime for the image) and `compose.yaml`, configured by environment variables, with SQLite in a volume (`docker compose up --build`)

The repository will change throughout the semester. Use Git history to compare lecture stages and understand why each change was introduced.
