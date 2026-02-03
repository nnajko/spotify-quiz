# AGENTS.md - Spotify Quiz API

## Project Overview

A Spotify Quiz API built with ASP.NET Core (.NET 10.0) following Clean Architecture and CQRS patterns. The application integrates with Spotify API for music data and Google Gemini AI for quiz generation.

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

### Docker

```bash
# Build container image
dotnet publish src/Api/Api.csproj /t:PublishContainer

# Run with docker-compose
docker-compose up -d
```

## Project Structure

```
src/
├── Api/              # Web API layer (vertical slice endpoints)
│   ├── Features/     # Carter modules with inline Request DTOs
│   │   ├── Questions/    # CreateQuestionEndpoint, GetQuestionEndpoint, etc.
│   │   ├── Quizzes/      # GenerateQuizEndpoint, GetQuizEndpoint, etc.
│   │   ├── Sections/     # CreateSectionEndpoint, AddQuestionToSectionEndpoint, etc.
│   │   ├── Songs/        # CreateSongEndpoint, GetSongEndpoint, etc.
│   │   └── Users/        # CreateUserEndpoint, LoginEndpoint, ChangePasswordEndpoint, etc.
│   ├── Common/       # Shared constants (Tags)
│   └── Services/     # API-level services (CurrentUser, etc.)
├── Application/      # Application layer (CQRS handlers, services)
│   ├── Features/     # Commands, Queries, Events by domain
│   ├── Abstractions/ # Messaging interfaces
│   ├── Behaviors/    # Validation, decorators
│   └── Common/       # DTOs, Models, Interfaces
├── Domain/           # Domain entities, value objects, events
│   ├── Entities/
│   ├── Events/       # Domain events
│   ├── Common/       # Base entity classes
│   └── Enums/
├── Infrastructure/   # EF Core, external services
│   ├── Data/         # DbContext, configurations, migrations
│   ├── Services/     # External service implementations (Spotify, Gemini)
│   ├── Identity/     # Authentication services
│   ├── Jobs/         # Background jobs (Quartz)
│   └── Options/      # Configuration options
└── SharedKernel/     # Cross-cutting concerns (Result, errors)
    └── Errors/       # Domain error definitions

tests/
├── Common.Tests/     # Shared test utilities and fixtures
│   └── Fixtures/     # Reusable test helpers (MockDbContext, etc.)
└── Application.Tests/# Unit tests for Application layer
    └── Features/     # Tests organized by feature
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

### Async/Await

- Always use `ConfigureAwait(false)` in library code
- Use `CancellationToken` in all async handlers
- Prefer `async Task` over `async void`

### Access Modifiers

- Classes: `public` for APIs, `internal` for handlers
- Use `sealed` for classes not designed for inheritance
- Use `required` for mandatory init-only properties

## Key Dependencies

- **Carter**: Minimal API routing
- **FluentValidation**: Options and request validation
- **Entity Framework Core**: ORM (SQLite/PostgreSQL)
- **Serilog**: Structured logging
- **Scrutor**: Assembly scanning for DI

## Architecture Rules

1. **Domain** has no dependencies on other projects
2. **Application** depends only on Domain and SharedKernel
3. **Infrastructure** implements Application abstractions
4. **Api** references Application and Infrastructure
5. All handlers are `internal sealed` classes
6. Commands/Queries are `public sealed record` types
