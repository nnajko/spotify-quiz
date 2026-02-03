# Spotify Quiz API

A RESTful API for creating and managing music quizzes powered by Spotify and Google Gemini AI. Built with ASP.NET Core following Clean Architecture and CQRS patterns.

## Features

- **Spotify Integration** - Automatically fetch song metadata from Spotify's API
- **AI-Powered Quiz Generation** - Generate creative quiz questions using Google Gemini AI
- **User Authentication** - JWT-based authentication with refresh token support
- **Full CRUD Operations** - Complete REST API for all entities
- **Clean Architecture** - Maintainable, testable codebase with clear separation of concerns
- **CQRS Pattern** - Command Query Responsibility Segregation for scalable operations

## Tech Stack

- **.NET 10.0** - Latest .NET runtime
- **ASP.NET Core** - Web API framework
- **Entity Framework Core** - ORM with SQLite/PostgreSQL support
- **Carter** - Minimal API routing
- **FluentValidation** - Request validation
- **Serilog** - Structured logging
- **Quartz.NET** - Background job scheduling
- **Google Gemini AI** - Quiz generation
- **Spotify Web API** - Music data

## Getting Started

### Prerequisites

- [.NET 10 SDK](https://dotnet.microsoft.com/download)
- [Spotify Developer Account](https://developer.spotify.com/) (for Client ID/Secret)
- [Google AI Studio Account](https://aistudio.google.com/) (for Gemini API Key)

### Configuration

Create or update `appsettings.json` with your credentials:

```json
{
  "Db": {
    "ConnectionString": "Data Source=quiz.db"
  },
  "Jwt": {
    "Secret": "your-secret-key-at-least-32-characters-long",
    "Issuer": "Your App",
    "Audience": "Your Users",
    "ExpirationInMinutes": 60
  },
  "Spotify": {
    "ClientId": "your-spotify-client-id",
    "ClientSecret": "your-spotify-client-secret"
  },
  "Gemini": {
    "ApiKey": "your-gemini-api-key",
    "ModelName": "gemini-2.0-flash"
  }
}
```

### Running the Application

```bash
# Clone the repository
git clone https://github.com/yourusername/spotify-quiz.git
cd spotify-quiz

# Restore dependencies
dotnet restore

# Run the API
dotnet run --project src/Api/Api.csproj

# Or with hot reload
dotnet watch --project src/Api/Api.csproj
```

The API will be available at `https://localhost:5001` (or `http://localhost:5000`).

### Using Docker

```bash
# Build the container
dotnet publish src/Api/Api.csproj /t:PublishContainer

# Run with docker-compose
docker-compose up -d
```

## API Endpoints

### Authentication

| Method | Endpoint | Description |
|--------|----------|-------------|
| POST | `/api/users` | Register a new user |
| POST | `/api/users/login` | Login and get tokens |
| POST | `/api/users/refresh-token` | Refresh access token |
| POST | `/api/users/logout` | Revoke refresh token |

### Users

| Method | Endpoint | Description |
|--------|----------|-------------|
| GET | `/api/users` | Get all users |
| GET | `/api/users/{id}` | Get user by ID |
| PUT | `/api/users/{id}` | Update user |
| PUT | `/api/users/change-password` | Change current user's password |
| DELETE | `/api/users/{id}` | Delete user |

### Songs

| Method | Endpoint | Description |
|--------|----------|-------------|
| GET | `/api/songs` | Get all songs |
| GET | `/api/songs/{id}` | Get song by ID |
| POST | `/api/songs?identifier={spotifyId}` | Add song (fetches from Spotify) |
| PUT | `/api/songs/{id}` | Update song |
| DELETE | `/api/songs/{id}` | Delete song |

### Questions

| Method | Endpoint | Description |
|--------|----------|-------------|
| GET | `/api/questions` | Get all questions |
| GET | `/api/questions/{id}` | Get question by ID |
| POST | `/api/questions` | Create question |
| PUT | `/api/questions/{id}` | Update question |
| DELETE | `/api/questions/{id}` | Delete question |

### Sections

| Method | Endpoint | Description |
|--------|----------|-------------|
| GET | `/api/sections` | Get all sections |
| GET | `/api/sections/{id}` | Get section by ID |
| POST | `/api/sections` | Create section |
| PUT | `/api/sections/{id}` | Update section |
| DELETE | `/api/sections/{id}` | Delete section |
| POST | `/api/sections/add-question` | Add question to section |
| DELETE | `/api/sections/{sectionId}/questions/{questionId}` | Remove question from section |

### Quizzes

| Method | Endpoint | Description |
|--------|----------|-------------|
| GET | `/api/quizzes` | Get all quizzes |
| GET | `/api/quizzes/{id}` | Get quiz by ID |
| POST | `/api/quizzes/generate` | Generate quiz with AI (returns job ID) |
| PUT | `/api/quizzes/{id}` | Update quiz |
| DELETE | `/api/quizzes/{id}` | Delete quiz |

## Project Structure

```
src/
├── Api/                    # Web API Layer
│   ├── Features/           # Vertical slice endpoints (Carter modules + inline DTOs)
│   │   ├── Questions/      # Question endpoints
│   │   ├── Quizzes/        # Quiz endpoints
│   │   ├── Sections/       # Section endpoints
│   │   ├── Songs/          # Song endpoints
│   │   └── Users/          # User & auth endpoints
│   ├── Common/             # Shared constants (Tags, etc.)
│   ├── Services/           # API-level services (CurrentUser, etc.)
│   └── Program.cs          # Application entry point
│
├── Application/            # Application Layer
│   ├── Features/           # CQRS Commands & Queries
│   │   ├── Users/
│   │   ├── Songs/
│   │   ├── Questions/
│   │   ├── Sections/
│   │   └── Quizzes/
│   ├── Abstractions/       # Interfaces
│   ├── Behaviors/          # Validation, decorators
│   └── Common/             # DTOs, Models, Interfaces
│
├── Domain/                 # Domain Layer
│   ├── Entities/           # Domain entities
│   ├── Events/             # Domain events
│   ├── Common/             # Base classes
│   └── Enums/              # Enumerations
│
├── Infrastructure/         # Infrastructure Layer
│   ├── Data/               # EF Core DbContext, Migrations
│   ├── Services/           # External service implementations (Spotify, Gemini)
│   ├── Identity/           # Authentication services
│   ├── Jobs/               # Background jobs (Quartz)
│   └── Options/            # Configuration options
│
└── SharedKernel/           # Shared Components
    └── Errors/             # Domain error definitions
```

## Architecture

This project follows **Clean Architecture** principles:

- **Domain Layer** - Core business logic, entities, no dependencies
- **Application Layer** - Use cases, CQRS handlers, depends only on Domain
- **Infrastructure Layer** - External concerns (DB, APIs), implements Application interfaces
- **API Layer** - HTTP endpoints, depends on Application and Infrastructure

### Key Patterns

- **CQRS** - Commands for writes, Queries for reads
- **Result Pattern** - No exceptions for business logic failures
- **Decorator Pattern** - Cross-cutting concerns (logging, validation)
- **Repository Pattern** - Data access abstraction via `IApplicationDbContext`

## Database Migrations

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

## Development

### Code Style

This project uses `.editorconfig` for consistent code style:

- File-scoped namespaces
- Primary constructors for DI
- Explicit types (no `var`)
- Allman brace style
- 4-space indentation

### Formatting

```bash
# Format code
dotnet format

# Check formatting without changes
dotnet format --verify-no-changes
```

## Example Usage

### 1. Register a User

```bash
curl -X POST http://localhost:5000/api/users \
  -H "Content-Type: application/json" \
  -d '{
    "email": "user@example.com",
    "firstName": "John",
    "lastName": "Doe",
    "password": "SecurePassword123"
  }'
```

### 2. Login

```bash
curl -X POST http://localhost:5000/api/users/login \
  -H "Content-Type: application/json" \
  -d '{
    "email": "user@example.com",
    "password": "SecurePassword123"
  }'
```

### 3. Add a Song (from Spotify)

```bash
curl -X POST "http://localhost:5000/api/songs?identifier=4cOdK2wGLETKBW3PvgPWqT" \
  -H "Authorization: Bearer <your-token>"
```

### 4. Change Password

```bash
curl -X PUT http://localhost:5000/api/users/change-password \
  -H "Content-Type: application/json" \
  -H "Authorization: Bearer <your-token>" \
  -d '{
    "currentPassword": "SecurePassword123",
    "newPassword": "NewSecurePassword456"
  }'

# Response: 204 No Content (success)
```

### 5. Generate a Quiz

```bash
# Returns a job identifier for async quiz generation
curl -X POST http://localhost:5000/api/quizzes/generate \
  -H "Content-Type: application/json" \
  -H "Authorization: Bearer <your-token>" \
  -d '{
    "songIds": [
      "guid-of-song-1",
      "guid-of-song-2",
      "guid-of-song-3"
    ]
  }'

# Response: { "identifier": "job-guid" }
```

## License

This project is licensed under the MIT License - see the [LICENSE](LICENSE) file for details.

## Contributing

1. Fork the repository
2. Create a feature branch (`git checkout -b feature/amazing-feature`)
3. Commit your changes (`git commit -m 'Add amazing feature'`)
4. Push to the branch (`git push origin feature/amazing-feature`)
5. Open a Pull Request

## Acknowledgments

- [Spotify Web API](https://developer.spotify.com/documentation/web-api)
- [Google Gemini AI](https://ai.google.dev/)
- [Clean Architecture by Robert C. Martin](https://blog.cleancoder.com/uncle-bob/2012/08/13/the-clean-architecture.html)
