<a id="readme-top"></a>

<!-- PROJECT LOGO -->
<br />
<div align="center">

<h3 align="center">Quizlas API</h3>

  <p align="center">
    A RESTful API for creating and managing music quizzes powered by Spotify and Google Gemini AI. Built with ASP.NET Core following Clean Architecture and CQRS patterns.
    <br />
    <a href="https://www.quizlas.se">View Live Site</a>
  </p>
</div>

<!-- TABLE OF CONTENTS -->
<details>
  <summary>Table of Contents</summary>
  <ol>
    <li>
      <a href="#about-the-project">About The Project</a>
      <ul>
        <li><a href="#built-with">Built With</a></li>
      </ul>
    </li>
    <li>
      <a href="#getting-started">Getting Started</a>
      <ul>
        <li><a href="#prerequisites">Prerequisites</a></li>
        <li><a href="#configuration">Configuration</a></li>
        <li><a href="#installation">Installation</a></li>
      </ul>
    </li>
    <li><a href="#api-endpoints">API Endpoints</a></li>
    <li><a href="#project-structure">Project Structure</a></li>
    <li><a href="#architecture">Architecture</a></li>
    <li><a href="#database">Database</a></li>
    <li><a href="#testing">Testing</a></li>
    <li><a href="#deployment">Deployment</a></li>
    <li><a href="#contributing">Contributing</a></li>
    <li><a href="#license">License</a></li>
    <li><a href="#acknowledgments">Acknowledgments</a></li>
  </ol>
</details>

<!-- ABOUT THE PROJECT -->
## About The Project

Quizlas API is the backend for a music trivia platform. It uses the Spotify Web API server-side (Client Credentials flow only — no user OAuth) to fetch song and public-playlist metadata, the iTunes Search API to fetch 30-second song previews, Google Gemini AI to generate creative quiz questions, Unsplash for cover images, and provides a credit-based system for quiz generation with Stripe payments. The API includes admin functionality for user management, quiz approval workflows, and contact message handling.

<p align="right">(<a href="#readme-top">back to top</a>)</p>

### Built With

* [.NET 10.0](https://dotnet.microsoft.com/) - Runtime
* [ASP.NET Core](https://learn.microsoft.com/en-us/aspnet/core/) - Web API framework
* [Entity Framework Core](https://learn.microsoft.com/en-us/ef/core/) - ORM
* [PostgreSQL](https://www.postgresql.org/) - Database
* [Carter](https://github.com/CarterCommunity/Carter) - Minimal API routing
* [FluentValidation](https://docs.fluentvalidation.net/) - Request validation
* [Serilog](https://serilog.net/) - Structured logging (with Seq sink)
* [Quartz.NET](https://www.quartz-scheduler.net/) - Background job scheduling
* [Google Gemini AI](https://ai.google.dev/) - Quiz generation
* [Spotify Web API](https://developer.spotify.com/documentation/web-api) - Track + public-playlist metadata (server-side, Client Credentials only)
* [iTunes Search API](https://developer.apple.com/library/archive/documentation/AudioVideo/Conceptual/iTuneSearchAPI/) - 30-second track previews
* [Stripe](https://stripe.com/) - Payment processing
* [Scrutor](https://github.com/khellang/Scrutor) - Assembly scanning for DI

<p align="right">(<a href="#readme-top">back to top</a>)</p>

<!-- GETTING STARTED -->
## Getting Started

To get a local copy up and running follow these steps.

### Prerequisites

- [.NET 10 SDK](https://dotnet.microsoft.com/download)
- [PostgreSQL 16+](https://www.postgresql.org/) (or use the Docker Compose setup)
- [Spotify Developer Account](https://developer.spotify.com/) (for Client ID/Secret)
- [Google AI Studio Account](https://aistudio.google.com/) (for Gemini API Key)
- [Stripe Account](https://stripe.com/) (for payment processing, optional for dev)

### Configuration

Create or update `appsettings.json` with your credentials:

```json
{
  "Cors": {
    "AllowedOrigins": ["http://localhost:5173"]
  },
  "Db": {
    "ConnectionString": "Host=localhost;Port=5432;Database=spotify_quiz;Username=spotify_quiz;Password=your_password"
  },
  "Jwt": {
    "Secret": "your-secret-key-at-least-32-characters-long",
    "Issuer": "Quizlas",
    "Audience": "Quizlas Users",
    "ExpirationInMinutes": 60
  },
  "Spotify": {
    "ClientId": "your-spotify-client-id",
    "ClientSecret": "your-spotify-client-secret"
  },
  "Gemini": {
    "ApiKey": "your-gemini-api-key",
    "ModelName": "gemini-2.0-flash"
  },
  "DefaultUser": {
    "Email": "admin@example.com",
    "Password": "AdminPassword123",
    "FirstName": "Admin",
    "LastName": "User"
  },
  "Stripe": {
    "SecretKey": "sk_test_...",
    "PublishableKey": "pk_test_...",
    "WebhookSecret": "whsec_...",
    "FrontendBaseUrl": "http://localhost:5173"
  },
  "Smtp": {
    "Host": "smtp.example.com",
    "Port": 587,
    "Username": "your-email",
    "Password": "your-password",
    "FromEmail": "noreply@example.com",
    "FromName": "Quizlas",
    "ToEmail": "admin@example.com",
    "UseSsl": true,
    "SendEmailNotifications": false
  },
  "Unsplash": {
    "AccessKey": "your-unsplash-access-key"
  },
  "Seq": {
    "ServerUrl": "http://localhost:5341",
    "ApiKey": ""
  }
}
```

### Installation

1. Clone the repo
   ```sh
   git clone https://github.com/nnajko/spotify-quiz.git
   cd spotify-quiz
   ```
2. Restore dependencies
   ```sh
   dotnet restore
   ```
3. Start PostgreSQL (via Docker Compose or local installation)
   ```sh
   docker-compose up -d postgres
   ```
4. Run the API
   ```sh
   dotnet run --project src/Api/Api.csproj
   ```
   Or with hot reload:
   ```sh
   dotnet watch --project src/Api/Api.csproj
   ```

The API will be available at `http://localhost:8080`. Swagger UI is available at `/swagger`.

A default admin user is seeded on startup using the `DefaultUser` configuration.

<p align="right">(<a href="#readme-top">back to top</a>)</p>

<!-- API ENDPOINTS -->
## API Endpoints

### Authentication

| Method | Endpoint | Auth | Description |
|--------|----------|------|-------------|
| POST | `/api/users` | No | Register a new user (receives 1 free credit) |
| POST | `/api/users/login` | No | Login and get JWT + refresh tokens |
| POST | `/api/users/refresh-token` | No | Refresh access token |
| POST | `/api/users/logout` | Yes | Revoke refresh token |

### Users

| Method | Endpoint | Auth | Description |
|--------|----------|------|-------------|
| GET | `/api/users` | Admin | Get all users |
| GET | `/api/users/{id}` | Admin | Get user by ID |
| PUT | `/api/users/{id}` | Admin | Update user |
| PUT | `/api/users/change-password` | Yes | Change current user's password |
| DELETE | `/api/users/{id}` | Admin | Delete user |
| DELETE | `/api/users/me` | Yes | Delete current user's account |

### Songs

| Method | Endpoint | Auth | Description |
|--------|----------|------|-------------|
| GET | `/api/songs` | Admin | Get all songs |
| GET | `/api/songs/{id}` | Admin | Get song by ID |
| POST | `/api/songs?identifier={spotifyId}` | Admin | Add song (fetches from Spotify) |
| PUT | `/api/songs/{id}` | Admin | Update song |
| DELETE | `/api/songs/{id}` | Admin | Delete song |

### Questions

| Method | Endpoint | Auth | Description |
|--------|----------|------|-------------|
| GET | `/api/questions` | Admin | Get all questions |
| GET | `/api/questions/{id}` | Admin | Get question by ID |
| POST | `/api/questions` | Admin | Create question |
| PUT | `/api/questions/{id}` | Admin | Update question |
| DELETE | `/api/questions/{id}` | Admin | Delete question |

### Sections

| Method | Endpoint | Auth | Description |
|--------|----------|------|-------------|
| GET | `/api/sections` | Admin | Get all sections |
| GET | `/api/sections/{id}` | Admin | Get section by ID |
| POST | `/api/sections` | Admin | Create section |
| PUT | `/api/sections/{id}` | Admin | Update section |
| DELETE | `/api/sections/{id}` | Admin | Delete section |
| POST | `/api/sections/add-question` | Admin | Add question to section |
| DELETE | `/api/sections/{sectionId}/questions/{questionId}` | Admin | Remove question from section |

### Quizzes

| Method | Endpoint | Auth | Description |
|--------|----------|------|-------------|
| GET | `/api/quizzes` | Yes | Get all user's quizzes |
| GET | `/api/quizzes/{id}` | Yes | Get quiz by ID |
| POST | `/api/quizzes/generate` | Yes | Generate quiz with AI (costs 1 credit) |
| PUT | `/api/quizzes/{id}` | Yes | Update quiz |
| DELETE | `/api/quizzes/{id}` | Yes | Delete quiz |
| GET | `/api/quizzes/public` | No | Paginated public quizzes with search |
| GET | `/api/quizzes/{id}/public` | No | Get single public quiz for playing |
| GET | `/api/quizzes/pending` | Yes | User's pending quiz generation jobs |
| PUT | `/api/quizzes/{id}/visibility` | Admin | Update quiz visibility |
| POST | `/api/quizzes/{id}/submit` | Yes | Submit quiz for approval |
| POST | `/api/quizzes/{id}/withdraw` | Yes | Withdraw quiz submission |

### Credits

| Method | Endpoint | Auth | Description |
|--------|----------|------|-------------|
| GET | `/api/credits` | Yes | Get current user's credit balance |

### Payments (Stripe)

| Method | Endpoint | Auth | Description |
|--------|----------|------|-------------|
| GET | `/api/payments/packages` | No | List available credit packages |
| POST | `/api/payments/checkout` | Yes | Create Stripe checkout session |
| POST | `/api/payments/webhook` | No* | Stripe webhook (signature verified) |

### Contact

| Method | Endpoint | Auth | Description |
|--------|----------|------|-------------|
| POST | `/api/contact` | No | Submit contact message (rate limited: 3/hour/IP) |

### Admin (requires Admin role)

| Method | Endpoint | Description |
|--------|----------|-------------|
| POST | `/api/admin/users/{id}/role` | Change user role |
| POST | `/api/admin/credits/grant` | Grant credit to user |
| POST | `/api/admin/credits/adjust` | Adjust user credits (set/delta) |
| GET | `/api/admin/users/{userId}/credits` | Get user's credit balance |
| GET | `/api/admin/quizzes` | All quizzes (paginated, search, status filter) |
| GET | `/api/admin/quizzes/pending-approval` | Paginated quizzes awaiting approval |
| GET | `/api/admin/quizzes/pending` | All pending quiz generation jobs |
| POST | `/api/admin/quizzes/{id}/approve` | Approve quiz for public listing |
| POST | `/api/admin/quizzes/{id}/reject` | Reject quiz (with reason) |
| POST | `/api/admin/quizzes/{id}/unpublish` | Unpublish a quiz |
| GET | `/api/admin/contact-messages` | Paginated contact messages |
| GET | `/api/admin/contact-messages/unread-count` | Unread message count |
| POST | `/api/admin/contact-messages/{id}/read` | Mark message as read |
| DELETE | `/api/admin/contact-messages/{id}` | Delete contact message |

<p align="right">(<a href="#readme-top">back to top</a>)</p>

<!-- PROJECT STRUCTURE -->
## Project Structure

```
src/
├── Api/                        # Web API Layer
│   ├── Features/               # Vertical slice endpoints (Carter modules + inline DTOs)
│   │   ├── Admin/              # Admin endpoints (credits, users, quizzes, messages)
│   │   ├── Contact/            # Contact form endpoint
│   │   ├── Credits/            # Credit balance endpoint
│   │   ├── Payments/           # Stripe checkout + webhook endpoints
│   │   ├── Questions/          # Question CRUD endpoints
│   │   ├── Quizzes/            # Quiz CRUD + generation + publication endpoints
│   │   ├── Sections/           # Section CRUD endpoints
│   │   ├── Songs/              # Song CRUD endpoints
│   │   └── Users/              # User & auth endpoints
│   ├── Common/                 # Shared constants (Tags)
│   ├── Infrastructure/         # Middleware (RequestLogContext), extension methods
│   ├── Services/               # API-level services (CurrentUser)
│   └── Program.cs              # Application entry point
│
├── Application/                # Application Layer
│   ├── Features/               # CQRS Commands, Queries & Events
│   │   ├── Contact/            # Contact message commands/queries
│   │   ├── Credits/            # Credit commands/queries
│   │   ├── Quizzes/            # Quiz commands/queries + domain events
│   │   ├── Questions/          # Question commands/queries
│   │   ├── Sections/           # Section commands/queries
│   │   ├── Songs/              # Song commands/queries
│   │   └── Users/              # User commands/queries
│   ├── Abstractions/           # Messaging interfaces (ICommand, IQuery, handlers)
│   ├── Behaviors/              # Validation decorators
│   ├── Common/                 # DTOs, Models, Interfaces, Constants, Decorators
│   │   ├── Constants/          # CacheKeys
│   │   ├── Decorators/         # LoggingDecorator
│   │   ├── DTOs/               # Data transfer objects
│   │   └── Interfaces/         # Service interfaces
│   └── DependencyInjection.cs
│
├── Domain/                     # Domain Layer
│   ├── Entities/               # Domain entities
│   │   ├── Song
│   │   ├── User                # Includes UserRole (User/Admin)
│   │   ├── Question
│   │   ├── Section
│   │   ├── Quiz                # Includes PublicationStatus workflow
│   │   ├── RefreshToken
│   │   ├── Credit              # Credits with expiration (2 years)
│   │   ├── CreditTransaction   # Credit transaction log
│   │   ├── ContactMessage      # Contact form submissions
│   │   └── QuizGenerationStatus # Async generation tracking
│   ├── Events/                 # Domain events
│   │   ├── UserRegisteredDomainEvent
│   │   └── QuizGeneratedDomainEvent
│   ├── Common/                 # Base entity classes
│   └── Enums/                  # GenerationPhase, JobStatus, PublicationStatus, UserRole
│
├── Infrastructure/             # Infrastructure Layer
│   ├── Data/                   # EF Core DbContext, configurations, migrations, seeder
│   │   ├── Configuration/      # Entity type configurations
│   │   ├── Interceptors/       # AuditableEntity, DispatchDomainEvents interceptors
│   │   └── DatabaseSeeder.cs   # Seeds default admin user
│   ├── Services/               # External service implementations
│   │   ├── SpotifyApiService   # Spotify Web API integration
│   │   ├── GeminiService       # Google Gemini AI integration
│   │   ├── StripePaymentService # Stripe payment processing
│   │   ├── CreditService       # Credit management (FIFO usage)
│   │   ├── EmailService        # SMTP email sending
│   │   ├── MemoryCacheService  # In-memory caching
│   │   ├── CacheInvalidationService # Cache invalidation
│   │   └── RateLimitService    # Rate limiting
│   ├── Identity/               # JWT token provider, password hasher
│   ├── Jobs/                   # Quartz background jobs
│   │   ├── GenerateQuizJob     # On-demand quiz generation
│   │   ├── UpdateSongsJob      # Chained song metadata update
│   │   └── CleanupExpiredRefreshTokensJob # Hourly cleanup
│   ├── Options/                # Configuration options classes
│   │   ├── DbOptions, JwtOptions, SpotifyOptions, GeminiOptions
│   │   ├── StripeOptions, SmtpOptions, CorsOptions, DefaultUserOptions
│   │   └── QuartzConfiguration, ConfigureJwtBearerOptions, ConfigureCorsOptions
│   └── DomainEvents/           # Domain event dispatcher
│
└── SharedKernel/               # Shared Components
    └── Errors/                 # Domain error definitions
        ├── SongErrors, UserErrors, QuizErrors, QuestionErrors, SectionErrors
        ├── CreditErrors, PaymentErrors, ContactErrors
        ├── ValidationErrors, GeminiErrors, SpotifyErrors
        └── ApplicationError, Result<T>

tests/
├── Common.Tests/               # Shared test utilities
│   └── Fixtures/               # MockDbContext, reusable helpers
└── Application.Tests/          # Unit tests for Application layer
    └── Features/               # Tests organized by feature (Songs, Questions, Sections, Users, Quizzes)
```

<p align="right">(<a href="#readme-top">back to top</a>)</p>

<!-- ARCHITECTURE -->
## Architecture

This project follows **Clean Architecture** principles:

- **Domain Layer** - Core business logic, entities, no dependencies
- **Application Layer** - Use cases, CQRS handlers, depends only on Domain and SharedKernel
- **Infrastructure Layer** - External concerns (DB, APIs, payments, email), implements Application interfaces
- **API Layer** - HTTP endpoints, depends on Application and Infrastructure

### Key Patterns

- **CQRS** - Commands for writes, Queries for reads
- **Result Pattern** - No exceptions for business logic failures
- **Decorator Pattern** - Cross-cutting concerns (logging, validation)
- **Domain Events** - `UserRegisteredDomainEvent` (grants welcome credit), `QuizGeneratedDomainEvent`
- **Repository Pattern** - Data access abstraction via `IApplicationDbContext`
- **Response Compression** - Brotli and Gzip compression

### Credit System

- New users receive 1 free credit via `UserRegisteredDomainEvent`
- Credits expire after 2 years
- FIFO usage (oldest credits consumed first)
- Sources: `registration_bonus`, `purchase`, `admin_grant`, `refund`
- Quiz generation costs 1 credit with 30-minute rate limit

### Quiz Publication Workflow

Quizzes follow a publication status: `Draft` -> `PendingApproval` -> `Approved` / `Rejected`

<p align="right">(<a href="#readme-top">back to top</a>)</p>

<!-- DATABASE -->
## Database

The project uses **PostgreSQL** (via `Npgsql.EntityFrameworkCore.PostgreSQL`).

### Migrations

```bash
# Add a new migration
dotnet ef migrations add <MigrationName> \
  --project src/Infrastructure \
  --startup-project src/Api

# Apply migrations
dotnet ef database update \
  --project src/Infrastructure \
  --startup-project src/Api

# Remove last migration
dotnet ef migrations remove \
  --project src/Infrastructure \
  --startup-project src/Api
```

Migrations are automatically applied on startup via `builder.ApplyMigrations()`.

<p align="right">(<a href="#readme-top">back to top</a>)</p>

<!-- TESTING -->
## Testing

The project uses **xunit** with **NSubstitute** for mocking and **FluentAssertions** for assertions.

```bash
# Run all tests
dotnet test

# Run specific test project
dotnet test tests/Application.Tests

# Run tests with detailed output
dotnet test --logger "console;verbosity=detailed"

# Run tests with coverage
dotnet test --collect:"XPlat Code Coverage"

# Run specific test by name
dotnet test --filter "FullyQualifiedName~CreateSongCommandHandlerTests"
```

Test coverage includes command handlers and validators for Songs, Questions, Sections, Users, and Quizzes.

<p align="right">(<a href="#readme-top">back to top</a>)</p>

<!-- DEPLOYMENT -->
## Deployment

### Docker

```bash
# Build the container image
docker build -t quizlas-api .

# Or using .NET container publishing
dotnet publish src/Api/Api.csproj /t:PublishContainer

# Run with docker-compose (API + PostgreSQL)
docker-compose up -d
```

The Dockerfile uses a multi-stage build with `mcr.microsoft.com/dotnet/aspnet:10.0-alpine` as the runtime image. The API exposes port 8080.

### Docker Compose Services

| Service | Image | Port |
|---------|-------|------|
| `postgres` | `postgres:16-alpine` | 5432 |
| `quiz.api` | Built from Dockerfile | 8080 |

### Code Style

This project uses `.editorconfig` for consistent code style:

- File-scoped namespaces
- Primary constructors for DI
- Explicit types (no `var`)
- Allman brace style
- 4-space indentation

```bash
# Format code
dotnet format

# Check formatting without changes
dotnet format --verify-no-changes
```

<p align="right">(<a href="#readme-top">back to top</a>)</p>

<!-- CONTRIBUTING -->
## Contributing

1. Fork the Project
2. Create your Feature Branch (`git checkout -b feature/AmazingFeature`)
3. Commit your Changes (`git commit -m 'Add some AmazingFeature'`)
4. Push to the Branch (`git push origin feature/AmazingFeature`)
5. Open a Pull Request

<p align="right">(<a href="#readme-top">back to top</a>)</p>

<!-- LICENSE -->
## License

Distributed under the MIT License. See `LICENSE` for more information.

<p align="right">(<a href="#readme-top">back to top</a>)</p>

<!-- ACKNOWLEDGMENTS -->
## Acknowledgments

* [Spotify Web API](https://developer.spotify.com/documentation/web-api)
* [Google Gemini AI](https://ai.google.dev/)
* [Stripe API](https://stripe.com/docs/api)
* [Clean Architecture by Robert C. Martin](https://blog.cleancoder.com/uncle-bob/2012/08/13/the-clean-architecture.html)

<p align="right">(<a href="#readme-top">back to top</a>)</p>
