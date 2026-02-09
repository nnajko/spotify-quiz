# AGENTS.md - Quizlas API

## Project Overview

A Spotify Quiz API (Quizlas) built with ASP.NET Core (.NET 10.0) following Clean Architecture and CQRS patterns. The application integrates with Spotify API for music data, Google Gemini AI for quiz generation, Unsplash for quiz cover images, Stripe for payment processing, and SMTP for email notifications. It includes a credit-based quiz generation system, admin panel, quiz publication workflow, and contact form functionality.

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
├── Api/              # Web API layer (vertical slice endpoints)
│   ├── Features/     # Carter modules with inline Request DTOs
│   │   ├── Admin/        # Admin endpoints (14 files)
│   │   │   ├── Credits (Grant, Adjust, GetUserCredits)
│   │   │   ├── Users (ChangeRole)
│   │   │   ├── Quizzes (GetAllQuizzes, PendingApproval, Pending, Approve, Reject, Unpublish)
│   │   │   └── Contact (GetMessages, UnreadCount, MarkRead, Delete)
│   │   ├── Contact/      # SendContactMessageEndpoint
│   │   ├── Credits/      # GetCreditsEndpoint
│   │   ├── Payments/     # CheckoutEndpoint, PackagesEndpoint, WebhookEndpoint
│   │   ├── Questions/    # CRUD endpoints (Admin only)
│   │   ├── Quizzes/      # CRUD + Generate + Public + Submit/Withdraw + Visibility + Pending
│   │   ├── Sections/     # CRUD + AddQuestion/RemoveQuestion (Admin only)
│   │   ├── Songs/        # CRUD endpoints (Admin only)
│   │   └── Users/        # CRUD (Admin) + Login + Logout + RefreshToken + ChangePassword + DeleteMe
│   ├── Common/       # Shared constants (Tags: Songs, Users, Questions, Sections, Quizzes, Credits, Payments, Admin, Contact)
│   ├── Infrastructure/  # Middleware (RequestLogContextMiddleware), ServiceCollectionExtensions
│   └── Services/     # API-level services (CurrentUser)
├── Application/      # Application layer (CQRS handlers, services)
│   ├── Features/     # Commands, Queries, Events by domain
│   │   ├── Contact/      # SendContactMessage, MarkRead, Delete commands; GetMessages, GetUnreadCount queries
│   │   ├── Credits/      # AdminAdjustCredits, AdminGrantCredit commands; GetUserCredits, AdminGetUserCredits queries
│   │   ├── Quizzes/      # Generate, Update, Delete, UpdateVisibility, Submit, Withdraw, Approve, Reject, Unpublish commands
│   │   │                 # Queries: GetAllQuizzes (admin paginated with search + status filter)
│   │   │   └── Events/   # QuizGeneratedDomainEventHandler
│   │   ├── Questions/    # CRUD commands/queries
│   │   ├── Sections/     # CRUD + AddQuestion/RemoveQuestion commands/queries
│   │   ├── Songs/        # CRUD commands/queries
│   │   └── Users/        # CRUD + Login + Logout + RefreshToken + ChangePassword + AdminChangeUserRole commands/queries
│   │       └── Events/   # UserRegisteredDomainEventHandler (grants welcome credit)
│   ├── Abstractions/ # Messaging interfaces (ICommand, IQuery, ICommandHandler, IQueryHandler)
│   ├── Behaviors/    # Validation decorators
│   └── Common/       # DTOs, Models, Interfaces, Constants, Decorators
│       ├── Constants/    # CacheKeys
│       ├── Decorators/   # LoggingDecorator
│       ├── DTOs/         # All data transfer objects (including ContactMessageDto, ContactMessagesResponse)
│       └── Interfaces/   # IApplicationDbContext, IPaymentService, ICreditService, IEmailService,
│                         # ICacheService, ICacheInvalidationService, IRateLimitService, IContactEmailSettings,
│                         # ICurrentUser, ITokenProvider, IPasswordHasher, ISpotifyApiService, IAiService,
│                         # IJobTrigger, IJobStatusService, IImageSearchService
├── Domain/           # Domain entities, value objects, events
│   ├── Entities/
│   │   ├── Song, User, Question, Section, Quiz, RefreshToken
│   │   ├── Credit              # Credits with 2-year expiration, FIFO usage
│   │   ├── CreditTransaction   # Transaction log (Grant/Use/Refund/Expire/Revoke)
│   │   ├── ContactMessage      # Contact form submissions with read tracking
│   │   └── QuizGenerationStatus # Async generation phase tracking
│   ├── Events/       # UserRegisteredDomainEvent, QuizGeneratedDomainEvent
│   ├── Common/       # Base entity classes (BaseEntity, BaseAuditableEntity)
│   └── Enums/        # GenerationPhase, JobStatus, PublicationStatus, UserRole
├── Infrastructure/   # EF Core, external services
│   ├── Data/
│   │   ├── ApplicationDbContext
│   │   ├── Configuration/    # Entity type configurations (all entities)
│   │   ├── Interceptors/     # AuditableEntityInterceptor, DispatchDomainEventsInterceptor
│   │   ├── DatabaseSeeder.cs # Seeds default admin user on startup
│   │   └── DesignTimeDbContextFactory.cs
│   ├── Services/
│   │   ├── SpotifyApiService       # Spotify Web API (with Polly resilience)
│   │   ├── GeminiService           # Google Gemini AI (Google.GenAI SDK)
│   │   ├── StripePaymentService    # Stripe checkout + webhooks
│   │   ├── CreditService           # Credit management (balance, consume, grant)
│   │   ├── EmailService            # SMTP email (HTML formatted with branding)
│   │   ├── MemoryCacheService      # In-memory caching
│   │   ├── CacheInvalidationService # Cache key invalidation
│   │   ├── RateLimitService        # IP/user-based rate limiting
│   │   ├── ContactEmailSettings    # Contact email configuration
│   │   ├── TokenProvider           # JWT token generation
│   │   ├── PasswordHasher          # Bcrypt password hashing
│   │   ├── JobTrigger              # Quartz job triggering
│   │   ├── JobStatusService        # Quiz generation job status tracking
│   │   └── UnsplashImageService    # Unsplash cover image search
│   ├── Identity/     # Authentication services
│   ├── Jobs/
│   │   ├── GenerateQuizJob              # On-demand quiz generation
│   │   ├── UpdateSongsJob               # Chained song metadata update
│   │   └── CleanupExpiredRefreshTokensJob # Hourly token cleanup (cron: 0 0 * * * ?)
│   ├── Options/
│   │   ├── DbOptions, JwtOptions, SpotifyOptions, GeminiOptions
│   │   ├── StripeOptions, SmtpOptions, CorsOptions, DefaultUserOptions, UnsplashOptions
│   │   └── QuartzConfiguration, ConfigureJwtBearerOptions, ConfigureCorsOptions
│   └── DomainEvents/ # DomainEventsDispatcher
└── SharedKernel/     # Cross-cutting concerns (Result, errors)
    └── Errors/
        ├── ApplicationError, Result<T>
        ├── SongErrors, UserErrors, QuizErrors, QuestionErrors, SectionErrors
        ├── CreditErrors, PaymentErrors, ContactErrors
        ├── ValidationErrors, GeminiErrors, SpotifyErrors

tests/
├── Common.Tests/     # Shared test utilities (NOT a test project)
│   └── Fixtures/     # MockDbContext, reusable test helpers
└── Application.Tests/# Unit tests for Application layer
    └── Features/     # Tests organized by feature
        ├── Songs/Commands/       # CreateSong, UpdateSong, DeleteSong (handlers + validators)
        ├── Questions/Commands/   # CreateQuestion (handler + validator)
        ├── Sections/Commands/    # CreateSection (handler + validator)
        ├── Users/Commands/       # CreateUser, LoginUser (handlers + validators)
        └── Quizzes/Commands/     # GenerateQuiz (handler + validator)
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
| Serilog.AspNetCore | 10.0.0 | Structured logging |
| Serilog.Sinks.Seq | 9.0.0 | Seq log sink |
| Quartz.Extensions.Hosting | 3.15.1 | Background job scheduling |
| Google.GenAI | 0.12.0 | Google Gemini AI SDK |
| Stripe.net | 50.3.0 | Stripe payment processing |
| Scrutor | 7.0.0 | Assembly scanning for DI |
| Microsoft.Extensions.Http.Resilience | 10.2.0 | HTTP resilience (Polly) |
| Swashbuckle.AspNetCore | 10.1.0 | Swagger/OpenAPI |
| xunit | 2.9.3 | Testing framework |
| NSubstitute | 5.3.0 | Mocking framework |
| FluentAssertions | 8.0.1 | Test assertions |

## Configuration Sections

| Section | Options Class | Purpose |
|---------|--------------|---------|
| `Db` | `DbOptions` | PostgreSQL connection string |
| `Jwt` | `JwtOptions` | JWT secret, issuer, audience, expiration |
| `Spotify` | `SpotifyOptions` | Spotify Client ID/Secret |
| `Gemini` | `GeminiOptions` | Gemini API key, model name |
| `Stripe` | `StripeOptions` | Stripe keys, webhook secret, frontend URL |
| `Smtp` | `SmtpOptions` | SMTP host, port, credentials, email settings |
| `DefaultUser` | `DefaultUserOptions` | Seeded admin user credentials |
| `Cors` | `CorsOptions` | Allowed origins |
| `Unsplash` | `UnsplashOptions` | Unsplash API access key |
| `Seq` | (inline) | Seq server URL, API key |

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

Endpoints use three authorization levels:

| Level | Usage | Method |
|-------|-------|--------|
| **Anonymous** | Login, register, refresh token, public quizzes, credit packages, Stripe webhook, contact form | `.AllowAnonymous()` |
| **Authenticated** | User self-service (logout, change password, delete own account), quiz CRUD, quiz generation, credits, Stripe checkout, quiz submit/withdraw | `.RequireAuthorization()` |
| **Admin** | Users CRUD (by ID), Songs CRUD, Questions CRUD, Sections CRUD, all `/api/admin/*` endpoints, quiz visibility | `.RequireAuthorization("Admin")` |

Key principle: Regular users interact with their own data via scoped endpoints (e.g., `DELETE /api/users/me`). Direct entity CRUD by ID (e.g., `DELETE /api/users/{id}`) requires Admin.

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

### Adding a Background Job

1. Create job class in `Infrastructure/Jobs/`
2. Register in `QuartzConfiguration` (cron or on-demand)
3. Trigger via `IJobTrigger` from a command handler if on-demand

### Adding a Domain Event

1. Create event record in `Domain/Events/`
2. Create handler in `Application/Features/{Feature}/Events/`
3. Raise event in entity via `RaiseDomainEvent()`
4. The `DispatchDomainEventsInterceptor` handles dispatch automatically
