# AGENTS.md - Quizlas API

## Project Overview

Quizlas API (ASP.NET Core, .NET 10) following Clean Architecture and CQRS. Users paste public Spotify playlist links and Google Gemini generates music quizzes in three styles (Festive/Classic/Nerdy) and three lengths (10/15/25 songs). Previews come from iTunes with Deezer as fallback. Quizzes are played solo (server-side scoring, leaderboards), as a daily challenge, or live over SignalR with teams and a phone remote. Also: credits with Stripe (idempotent webhook, order emails), email over SMTP (MailKit), Google sign-in, automated moderation (word list + Gemini, Shadow mode by default), error reports, data retention and a re-engagement campaign. See README.md for the endpoint list and configuration.

**Live site**: https://www.quizlas.se
**Repository**: https://github.com/nnajko/spotify-quiz

## Build/Lint/Test Commands

```bash
# Build the entire solution
dotnet build

# Build specific project
dotnet build src/Api/Api.csproj

# Run the API (development)
dotnet run --project src/Api/Api.csproj

# Run with watch mode
dotnet watch --project src/Api/Api.csproj

# Restore packages
dotnet restore

# Clean build artifacts
dotnet clean

# Format code (applies .editorconfig rules)
dotnet format

# Run analyzers only (no fix)
dotnet format --verify-no-changes

# Publish for production
dotnet publish src/Api/Api.csproj -c Release
```

### Database Migrations

```bash
# Add a new migration
dotnet ef migrations add <MigrationName> --project src/Infrastructure --startup-project src/Api

# Apply migrations
dotnet ef database update --project src/Infrastructure --startup-project src/Api

# Remove last migration
dotnet ef migrations remove --project src/Infrastructure --startup-project src/Api
```

Note: Migrations are automatically applied on startup via `builder.ApplyMigrations()`.

### Testing

```bash
# Run all tests
dotnet test

# Run specific test project
dotnet test tests/Application.Tests

# Run tests with detailed output
dotnet test --logger "console;verbosity=detailed"

# Run tests with coverage (outputs to TestResults folder)
dotnet test --collect:"XPlat Code Coverage"

# Run specific test by name
dotnet test --filter "FullyQualifiedName~CreateSongCommandHandlerTests"
```

Test framework: **xunit** 2.9.3 + **NSubstitute** 5.3.0 + **FluentAssertions** 8.0.1

### Docker

```bash
# Build container image (multi-stage Dockerfile)
docker build -t quizlas-api .

# Or using .NET container publishing
dotnet publish src/Api/Api.csproj /t:PublishContainer

# Run with docker-compose (API + PostgreSQL)
docker-compose up -d
```

## Project Structure

```
src/
├── Api/
│   ├── Features/          # Carter modules per feature (inline request DTOs) + LiveGames/GameHub(.Remote/.Tv).cs (SignalR)
│   │                      # Admin, Contact, Credits, DailyChallenges, LiveGames, Payments, Playlists,
│   │                      # Questions, QuizPlays, QuizReports, QuizScores, Quizzes, Sections, Songs, Users, …
│   ├── Common/            # Tags constants, Extensions/HttpContextExtensions.GetClientIp()
│   ├── Infrastructure/    # Middleware (RequestLogContext, LastSeen), service registration
│   └── Program.cs         # Forwarded headers, rate limiters, SignalR, pipeline
├── Application/
│   ├── Features/          # Commands/queries/events per feature, incl. Moderation (word lists, decision policy),
│   │                      # LiveGames (LiveGame state machine), RemoteControl, DailyChallenges, Reengagement,
│   │                      # Retention, QuizReports, Quizzes (QuizModeration helper, PlaylistRoundPlanner,
│   │                      # PreviewAwareTrackPicker)
│   ├── Common/            # DTOs, interfaces, constants (CreditSources, LegalConstants), EmailNormalizer,
│   │                      # Scoring/FuzzyMatcher, Previews/PreviewSearchText
│   └── Abstractions/, Behaviors/
├── Domain/                # Entities (Quiz with Style/SourcePlaylistIds, Song, User, Credit, QuizReport,
│                          # QuizModerationReview, DailyChallenge*, QuizScore, ReengagementRecipient, …) and enums
├── Infrastructure/
│   ├── Data/              # DbContext, configurations, Migrations (tracked in git), DatabaseSeeder
│   ├── Services/          # Spotify, Gemini (+ QuizPrompts.cs), GeminiModerationService, iTunes/Deezer previews,
│   │                      # Stripe, CreditService, EmailService (MailKit), Unsplash, caching, RateLimitService,
│   │                      # LiveGames (in-memory stores + cleanup)
│   ├── Jobs/              # Quartz jobs (generation, moderation, retention, re-engagement, sweeps, backfill)
│   ├── Identity/          # TokenProvider, PasswordHasher, GoogleTokenValidator
│   └── Options/           # Options classes + QuartzConfiguration
└── SharedKernel/          # Result, ApplicationError, *Errors, QuizSongLimits

tests/
├── Common/                # MockDbContext (in-memory) – not a test project
└── Application.Tests/     # Unit tests per feature
```

## Code Style Guidelines

### Naming Conventions

| Element                | Convention          | Example                    |
|------------------------|---------------------|----------------------------|
| Classes, Methods       | PascalCase          | `CreateUserCommand`        |
| Interfaces             | IPascalCase         | `ICommandHandler`          |
| Private fields         | _camelCase          | `_domainEvents`            |
| Private static fields  | s_camelCase         | `s_instance`               |
| Local variables        | camelCase           | `userId`                   |
| Constants              | PascalCase          | `DefaultTimeout`           |
| Type parameters        | TPascalCase         | `TResponse`                |

### C# Code Style

- **Namespaces**: File-scoped (`namespace Application.Features.Users;`)
- **Primary constructors**: Preferred for dependency injection
- **Explicit types**: Prefer explicit types over `var`
- **Braces**: Allman style (new line before opening brace)
- **Indentation**: 4 spaces for C#, 2 spaces for XML/JSON

### Imports

- Sort System directives first
- Separate import directive groups with blank line
- Place usings outside namespace

```csharp
using System.ComponentModel.DataAnnotations;

using Application.Abstractions.Messaging;
using Application.Common.Interfaces;

using Domain.Entities;

using Microsoft.EntityFrameworkCore;

using SharedKernel;
```

### CQRS Pattern

**Commands** (write operations - return DTOs, not domain entities):
```csharp
public sealed record CreateUserCommand : ICommand<UserDto>
{
    public required string Email { get; init; }
}

internal sealed class CreateUserCommandHandler(
    IApplicationDbContext context
) : ICommandHandler<CreateUserCommand, UserDto>
{
    public async Task<Result<UserDto>> Handle(CreateUserCommand command, CancellationToken cancellationToken = default)
    {
        // Implementation
    }
}
```

**Queries** (read operations - return DTOs):
```csharp
public sealed record GetUserQuery : IQuery<UserDto>
{
    public required Guid Id { get; init; }
}
```

### Error Handling

Use the Result pattern - never throw exceptions for business logic:

```csharp
// Return failures via Result
return Result.Failure<User>(new ApplicationError("User.NotFound", "User does not exist."));

// Check result in endpoints
return result.IsFailure
    ? Results.NotFound(result.ApplicationError)
    : Results.Ok(result.Value);
```

Error classes are organized by domain in `SharedKernel/Errors/`:
- `SongErrors`, `UserErrors`, `QuizErrors`, `QuestionErrors`, `SectionErrors`
- `CreditErrors`, `PaymentErrors`, `ContactErrors`
- `ValidationErrors`, `GeminiErrors`, `SpotifyErrors`

### Endpoints (Carter)

Endpoints follow a vertical slice pattern with inline Request DTOs:

```csharp
using Api.Common.Constants;
using Application.Abstractions.Messaging;
using Application.Common.DTOs;
using Application.Features.Users.Commands;
using Carter;
using SharedKernel;

namespace Api.Features.Users;

// Inline Request DTO (no separate Contracts folder)
public sealed class CreateUserRequest
{
    public required string Email { get; init; }
    public required string FirstName { get; init; }
    public required string LastName { get; init; }
    public required string Password { get; init; }
}

public sealed class CreateUserEndpoint : ICarterModule
{
    public const string ModuleName = "CreateUser";

    public void AddRoutes(IEndpointRouteBuilder app)
    {
        app.MapPost("api/users",
                async (
                    CreateUserRequest request,
                    ICommandHandler<CreateUserCommand, UserDto> commandHandler
                ) =>
                {
                    var command = new CreateUserCommand
                    {
                        Email = request.Email,
                        FirstName = request.FirstName,
                        LastName = request.LastName,
                        Password = request.Password
                    };

                    var result = await commandHandler.Handle(command).ConfigureAwait(false);

                    return result.IsFailure
                        ? Results.BadRequest(result.ApplicationError)
                        : Results.Ok(result.Value);
                })
            .WithTags(Tags.Users)
            .Produces<UserDto>()
            .Produces<ApplicationError>(StatusCodes.Status400BadRequest)
            .WithName(ModuleName);
    }
}
```

Admin endpoints use the `"Admin"` authorization policy:

```csharp
app.MapPost("api/admin/credits/grant", async (...) => { ... })
    .WithTags(Tags.Admin)
    .RequireAuthorization("Admin")
    .WithName(ModuleName);
```

Simple GET endpoint (no inline Request needed):

```csharp
public sealed class GetUserEndpoint : ICarterModule
{
    public const string ModuleName = "GetUser";

    public void AddRoutes(IEndpointRouteBuilder app)
    {
        app.MapGet("api/users/{id}", async (Guid id, IQueryHandler<GetUserQuery, UserDto> handler) =>
            {
                var result = await handler.Handle(new GetUserQuery { Id = id }).ConfigureAwait(false);
                return result.IsFailure
                    ? Results.NotFound(result.ApplicationError)
                    : Results.Ok(result.Value);
            })
            .WithTags(Tags.Users)
            .WithName(ModuleName);
    }
}
```

### Entity Configuration (EF Core)

```csharp
internal sealed class UserConfiguration : IEntityTypeConfiguration<User>
{
    public void Configure(EntityTypeBuilder<User> builder)
    {
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Email).HasMaxLength(75);
        builder.HasIndex(x => x.Email).IsUnique();
    }
}
```

### Domain Events

Domain events are dispatched via the `DispatchDomainEventsInterceptor` during `SaveChangesAsync`:

```csharp
// Raising a domain event in an entity
public static User Create(string email, string firstName, string lastName, string passwordHash)
{
    User user = new() { ... };
    user.RaiseDomainEvent(new UserRegisteredDomainEvent(user.Id));
    return user;
}

// Handling a domain event
internal sealed class UserRegisteredDomainEventHandler(
    ICreditService creditService
) : IDomainEventHandler<UserRegisteredDomainEvent>
{
    public async Task Handle(UserRegisteredDomainEvent domainEvent, CancellationToken cancellationToken)
    {
        await creditService.GrantWelcomeCredit(domainEvent.UserId, cancellationToken);
    }
}
```

### Async/Await

- Always use `ConfigureAwait(false)` in library code
- Use `CancellationToken` in all async handlers
- Prefer `async Task` over `async void`

### Access Modifiers

- Classes: `public` for APIs, `internal` for handlers
- Use `sealed` for classes not designed for inheritance
- Use `required` for mandatory init-only properties

## Key Dependencies

| Package | Version | Purpose |
|---------|---------|---------|
| Carter | 10.0.0 | Minimal API routing |
| FluentValidation | 12.1.1 | Request/options validation |
| Npgsql.EntityFrameworkCore.PostgreSQL | 10.0.0 | PostgreSQL EF Core provider |
| Quartz.Extensions.Hosting | 3.15.1 | Background jobs |
| Google.GenAI | 0.12.0 | Gemini (generation, moderation) |
| MailKit | 4.16.0 | SMTP email |
| Stripe.net | 50.3.0 | Payments |
| Serilog.AspNetCore / Sinks.Seq | 10.0.0 / 9.0.0 | Logging |
| Microsoft.Extensions.Http.Resilience | 10.2.0 | HTTP resilience (Polly) |
| Scrutor | 7.0.0 | Assembly scanning for DI |
| Swashbuckle.AspNetCore | 10.3.0 | Swagger (Development only) |
| xunit / NSubstitute / FluentAssertions | 2.9.3 / 5.3.0 / 8.0.1 | Tests |

SignalR is part of ASP.NET Core (no extra package).

## Configuration Sections

See `.env.example` for every variable. Sections: `Db`, `Jwt`, `Cors`, `Spotify`, `Gemini`, `Quiz` (RegenerationCap), `Moderation` (Mode Off/Shadow/Auto), `Smtp`, `Stripe`, `Google` (optional ClientId), `Legal` (seller details for order emails), `Retention` (days), `Reengagement` (optional pacing), `Mailings` (admin mailing pacing and optional `ApiBaseUrl` for one-click unsubscribe), `DefaultUser`, `Unsplash`, `Cloudflare` (optional cache purging), `Serilog`, `Seq`. Options are validated with FluentValidation at startup (`AddOptionsWithFluentValidation`).

## Architecture Rules

1. **Domain** has no dependencies on other projects (only SharedKernel)
2. **Application** depends only on Domain and SharedKernel
3. **Infrastructure** implements Application abstractions
4. **Api** references Application and Infrastructure
5. All handlers are `internal sealed` classes
6. Commands/Queries are `public sealed record` types
7. Domain events are dispatched via interceptor during `SaveChangesAsync`
8. All external HTTP calls use resilience/Polly policies
9. Response compression (Brotli + Gzip) is enabled globally

## Authorization Levels

| Level | Usage | Method |
|-------|-------|--------|
| **Anonymous** | Login/register/verify/reset, refresh token, logout, public quizzes, daily challenge, leaderboards, scores, plays, reports, contact, feedback, clip playback failures, Stripe webhook | `.AllowAnonymous()` + a rate limiter (`anonymous-public` or `public-search`) |
| **Authenticated** | Own quizzes/sections/questions, generation, remix, replace song, credits, checkout, favourites, ratings, live games | `.RequireAuthorization()` + ownership check in the handler |
| **Admin** | `/api/admin/*`, users by id, songs, questions/sections CRUD, visibility | `.RequireAuthorization("Admin")` |

Non-approved quizzes are only visible to their owner and admins (`GetQuizQuery`).

## Common Tasks

### Adding a New Feature (Vertical Slice)

1. **Domain**: Add entity to `Domain/Entities/`, enum to `Domain/Enums/` if needed
2. **Application**: Add command/query records and handlers in `Application/Features/{Feature}/`
3. **Infrastructure**: Add EF Core configuration in `Infrastructure/Data/Configuration/`
4. **Infrastructure**: Add service implementation if external integration needed
5. **API**: Add Carter endpoint module in `Api/Features/{Feature}/`
6. **SharedKernel**: Add error class in `SharedKernel/Errors/` if needed
7. **Tags**: Add tag constant to `Api/Common/Constants/Tags.cs`

### Adding an Admin Endpoint

1. Create endpoint in `Api/Features/Admin/`
2. Use `.RequireAuthorization("Admin")` on the route
3. Use `.WithTags(Tags.Admin)` for Swagger grouping
4. Lists the admin panel shows as tables are paged on the server and take `page`, `pageSize`, `search`, filters, `sort` (a whitelist of keys; unknown keys return an error) and `dir` (`asc`/`desc`, parsed with `Api.Common.SortDirection`)

### Adding a Background Job

1. Create job class in `Infrastructure/Jobs/`
2. Register in `QuartzConfiguration` (cron or on-demand)
3. Trigger via `IJobTrigger` from a command handler if on-demand

### Adding a Domain Event

1. Create event record in `Domain/Events/`
2. Create handler in `Application/Features/{Feature}/Events/`
3. Raise event in entity via `RaiseDomainEvent()`
4. The `DispatchDomainEventsInterceptor` handles dispatch automatically

## Project Conventions and Pitfalls

- **Zero warnings**: `AnalysisMode=All`; the build must stay at 0 warnings. Use `#pragma warning disable CA1304, CA1311, CA1862` only around EF `ToLower()` that is translated to SQL.
- **Client IP**: use `httpContext.GetClientIp()`. Never read `X-Forwarded-For` yourself; `UseForwardedHeaders` trusts only loopback/private proxies.
- **Atomic updates for anything counted or single-use**: credits, verification/reset tokens, regeneration slots, webhook processing. Use `ExecuteUpdateAsync` with a condition and check the affected row count, unique indexes, or the advisory lock in `CreditService`. Note: `ExecuteUpdate` is not supported by the in-memory test provider, so verify those paths against Postgres.
- **Content edits** to a quiz must call `QuizModeration` (owner edits of approved quizzes go back to PendingApproval and trigger review) and invalidate the quiz cache via `ICacheInvalidationService`.
- **Caching**: `ICacheService` is a bounded in-process cache (20 000 entries, LRU). Cached: published quizzes, public list pages 1–5 in the sizes the site uses, season lists (10 min), public profiles (5 min, found ones only), the active banner (10 min), admin stats (60 s). `InvalidateQuiz` also drops season lists and profiles; ratings/favorites call `InvalidateQuizEngagement` (quiz + top-rated lists only); banner, user and season commands invalidate their own entries. Never cache free-form input (search text) or user-specific data.
- **CDN purging**: `ICacheInvalidationService` also queues Cloudflare purges through `ICdnCacheInvalidator` (no-op without `Cloudflare:ZoneId`/`ApiToken`). Call `InvalidateQuiz(quiz, wasPublic)` with the saved entity – it purges only quizzes that are (or were) public; pass `wasPublic: true` when a change takes a quiz off the site. `InvalidateBanner` purges the whole zone, `InvalidateSeason(slug)` the season page, `InvalidateUserPublicContent` a user's quizzes and profile URLs. Call these after `SaveChanges`; they never block or throw.
- **Public attribution**: quizzes without an owner and quizzes owned by an admin account are publicly credited to Quizlas (`PublicQuizSummaryProjection.ShowsOwnerPublicly`; EF queries inline `Owner.Role != UserRole.Admin`). Apply it wherever a creator is shown to others: list cards, the quiz page (`QuizDto.IsByQuizlas`), public search by creator name and public profiles (an admin's profile lists no quizzes). Ownership, "Mina quiz" and admin views are unaffected; a role change calls `InvalidateUserPublicContent`.
- **Emails**: compare with `EmailNormalizer` (trim + lowercase) and `Email.ToLower()` in queries.
- **AI prompts** live in `Infrastructure/Services/QuizPrompts.cs` (Swedish). Keep the accuracy rules; compare old vs new output on a fixed song list before changing them.
- **Seasons** are a fixed list in `Domain/Common/SeasonCatalog.cs` (slug, name, prompt theme), mirrored by the frontend's `src/lib/seasons.ts`. Curated lists live in `SeasonQuizzes`; only approved quizzes are shown publicly.
- **Migrations are tracked in git**; add exactly one migration per schema change and check it only contains the intended changes. Data backfills go in the migration (`migrationBuilder.Sql`).
- **Rate limits**: anonymous endpoints need a limiter; per-key limits use `IRateLimitService.TryAcquire`.
- **Spotify**: playlists owned by Spotify (ids starting with `37i9dQZF`) return 404 to this app; map errors through `SpotifyErrors`, which log Spotify's status.
- **Admin statistics** (`GetAdminStatsQuery`) bucket days in Swedish time with `DailyChallengeCalendar.StockholmDate`: fetch only the timestamps inside the window and group in memory (date truncation in a non-UTC zone doesn't translate the same way on every provider). Revenue comes from `ProcessedStripeEvents.AmountTotal` (öre, SEK only).
- **Live games and remote sessions** are in-memory (single instance); never send answers (or the song year) to players before the reveal.
- **TV screens** (`Features/TvDisplay`, `GameHub.Tv.cs`): a paired TV is a display-only client with the `tv` role and only ever gets `LiveGameTvView` (built by `LiveGame.BuildTvView`). Keep host-only data (time away, keys, score controls) and pre-reveal answers out of it – `LiveGameTvViewTests` guards the type, `GameHubTvRoleTests` that a TV can't call host or player methods.
- **Quiz kinds**: a quiz is `Music` or `Trivia`, never mixed. Trivia questions are `TriviaQuestion` rows (`Section.TriviaQuestions`), mapped into the shared `QuestionDto` (`SongId` empty, `WrongAnswers`, `Options`); reports point at them through `QuizReport.TriviaQuestionId`. Anything that reads or copies questions (moderation, remix, delete, scoring) must handle both.
- **Party-only quizzes** (`IsPartyOnly`) are private song lists created by `POST /api/party` (library or playlist, built with `PartyQuiz`): no written questions, never submittable or publishable (`PartyErrors.CannotPublish`). They are the only quizzes played as party: `LiveGameQuestionFactory.ResolveMode(quiz)` decides the mode from the quiz, never from the request.
- **Live game timers** are server-authoritative: `LiveGame.AdvanceTimers(now)` opens question 1 after the Ready countdown and auto-reveals multiple-choice questions when `ChoiceAnswerWindow` + `AnswerGrace` ends. `LiveGameTimerService` (Api) calls it every 250 ms and broadcasts via `GameHub.BroadcastAsync`. Deadlines only apply while the game is in that exact phase and question, so manual reveal, Previous, Finish and skips cancel them. Keep the frontend's `MC_ANSWER_SECONDS`/`START_COUNTDOWN_SECONDS` in sync.
- **Multiple choice** goes through `LiveGameQuestionFactory` (classic / party / trivia) for live games and solo party alike; keep option order deterministic (`MultipleChoiceRules.Arrange`) and the correct index out of player views until the reveal.
- **Live game views**: after a revealed question (not the last) `Next` goes to `Standings` before the next question opens, so speed-bonus timing starts only then. Views carry `Rank`/`PreviousRank`/`LastQuestionPoints`; a player view only adds the closest player `Ahead`. Time away (`ReportPageHidden`/`ReportPageVisible`, disconnects) is counted only inside open-question windows and exposed only in the host view (`LiveGamePlayerSummary`) and the host's remote status – never in `LiveGamePlayerView`.
- **Scoring extras**: `YearGuessScoring` (3/2/1, eligibility needs `Song.IsYearReliable`, set by `SongYearVerification`: AI confidence "high" and a year not later than Spotify's; `IsOriginalReleaseVerified` only means "looked up") is shared by solo (`SubmitQuizScoreCommand`, year points separate from the leaderboard) and live (`LiveGame.CalculatePoints`, year ×3, speed tiers, final ×2). The frontend mirrors solo scoring in `solo-scoring.ts` – change both together.
- **Feedback ("Tyck till")** is stored as a `ContactMessage` with `Kind = Feedback` (rating 1–4, page path, device; email empty when anonymous) so it shows up in the admin inbox and follows the contact-message retention. Never store query strings from the page path – `SendFeedbackCommandHandler.CleanPagePath` drops them.
- **Clip playback failures** (`SongPlaybackFailures`) are anonymous counters per song, UTC day, error type and source, reported by browsers (`$lib/utils/clip-report.ts`, never for autoplay-blocked `NotAllowedError`). Kept 90 days by the retention job. Fixes (`SongPlaybackActionCommand`) invalidate all quiz caches because cached quizzes carry the old preview link.
- **Commits**: no `Co-Authored-By` lines.
