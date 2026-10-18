<a id="readme-top"></a>

<!-- PROJECT LOGO -->
<br />
<div align="center">

<h3 align="center">Quizlas API</h3>

  <p align="center">
    The backend for Quizlas, a platform for AI-generated music quizzes built from Spotify playlists. Built with ASP.NET Core following Clean Architecture and CQRS patterns.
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
    <li><a href="#real-time-multiplayer-signalr">Real-time Multiplayer (SignalR)</a></li>
    <li><a href="#project-structure">Project Structure</a></li>
    <li><a href="#architecture">Architecture</a></li>
    <li><a href="#database">Database</a></li>
    <li><a href="#testing">Testing</a></li>
    <li><a href="#deployment">Deployment</a></li>
    <li><a href="#known-limitations">Known Limitations</a></li>
    <li><a href="#contributing">Contributing</a></li>
    <li><a href="#license">License</a></li>
    <li><a href="#acknowledgments">Acknowledgments</a></li>
  </ol>
</details>

<!-- ABOUT THE PROJECT -->
## About The Project

Quizlas API is the backend for a music trivia platform. Users paste a public Spotify playlist link and Google Gemini writes quiz questions about the songs. Quizzes can be played solo, hosted on a big screen, or played live with everyone answering on their phones.

Main features:

- **Quiz generation** from up to three public Spotify playlists (each becomes a round), in three styles (Festive, Classic, Nerdy). Songs with a 30-second preview are preferred.
- **Previews** from the iTunes Search API with Deezer as fallback (ISRC lookup first, then cleaned text search with a match guard).
- **Play modes**: solo with server-side scoring and leaderboards, a daily challenge, and live multiplayer over SignalR with teams and a phone remote control for the host.
- **Publishing**: quizzes start as private drafts; published quizzes go through automated moderation (word list plus Gemini review, shadow mode by default) and admin approval. Players can report errors.
- **Accounts**: email/password with verification, optional Google sign-in, JWT access tokens with rotating refresh tokens.
- **Credits and payments**: one credit per quiz, Stripe Checkout with an idempotent webhook, order confirmation emails and a recorded withdrawal waiver.
- **Operations**: email over SMTP (MailKit), data retention jobs, a re-engagement campaign for unverified users, and admin tools for moderation, banners and reports.

<p align="right">(<a href="#readme-top">back to top</a>)</p>

### Built With

* [.NET 10.0](https://dotnet.microsoft.com/) - Runtime
* [ASP.NET Core](https://learn.microsoft.com/en-us/aspnet/core/) - Web API framework, SignalR for live games
* [Entity Framework Core](https://learn.microsoft.com/en-us/ef/core/) - ORM
* [PostgreSQL](https://www.postgresql.org/) - Database
* [Carter](https://github.com/CarterCommunity/Carter) - Minimal API routing
* [FluentValidation](https://docs.fluentvalidation.net/) - Request and options validation
* [Serilog](https://serilog.net/) - Structured logging (with Seq sink)
* [Quartz.NET](https://www.quartz-scheduler.net/) - Background jobs
* [MailKit](https://github.com/jstedfast/MailKit) - SMTP email
* [Google Gemini](https://ai.google.dev/) - Quiz generation and moderation
* [Spotify Web API](https://developer.spotify.com/documentation/web-api) - Track and public-playlist metadata (server-side, Client Credentials only)
* [iTunes Search API](https://performance-partners.apple.com/search-api) and [Deezer API](https://developers.deezer.com/api) - 30-second previews
* [Unsplash](https://unsplash.com/developers) - Quiz cover images
* [Stripe](https://stripe.com/) - Payments
* [Scrutor](https://github.com/khellang/Scrutor) - Assembly scanning for DI

<p align="right">(<a href="#readme-top">back to top</a>)</p>

<!-- GETTING STARTED -->
## Getting Started

### Prerequisites

- [.NET 10 SDK](https://dotnet.microsoft.com/download) (`global.json` pins 10.0.201 with `rollForward: latestFeature`)
- [PostgreSQL 16+](https://www.postgresql.org/) (or the Docker Compose setup)
- [Spotify Developer app](https://developer.spotify.com/) (Client ID/Secret)
- [Google AI Studio](https://aistudio.google.com/) API key for Gemini (a paid key is recommended; free-tier data may be used by Google)
- An SMTP account for email (e.g. a transactional provider such as Brevo)
- Optional: [Stripe](https://stripe.com/) (payments), [Unsplash](https://unsplash.com/developers) (cover images), a Google OAuth client ID (Google sign-in)

### Configuration

Settings come from `appsettings.json`, `appsettings.Development.json` (not committed) and environment variables using the `Section__Key` convention. **`.env.example` lists every variable** with comments and is the reference for production.

| Section | Purpose |
|---------|---------|
| `Db` | PostgreSQL connection string |
| `Jwt` | Secret (≥30 chars), issuer, audience, access-token lifetime |
| `Cors` | Allowed frontend origins |
| `Spotify` | Client ID/Secret (Client Credentials flow) |
| `Gemini` | API key, model (e.g. `gemini-3.6-flash`), optional song-info model |
| `Quiz` | `RegenerationCap` – AI question rewrites per quiz (default 5) |
| `Moderation` | `Mode` (`Off`, `Shadow`, `Auto`; default `Shadow`), `AutoApproveMinConfidence`, optional `ModelName` |
| `Smtp` | Host, port (465 implicit TLS, 587/25 STARTTLS), credentials, from/to addresses, frontend base URL for email links |
| `Stripe` | Secret/publishable keys, webhook secret, frontend base URL |
| `Google` | Optional `ClientId`; empty disables Google sign-in |
| `Legal` | Seller name, email, address and organisation number shown in order confirmations |
| `Retention` | Days before unverified accounts, contact messages and feedback, IP addresses, tokens and handled reports are removed (clip playback failure counts are kept 90 days) |
| `Reengagement` | Optional batch size/interval for the re-engagement campaign (defaults: 50 per 60 min) |
| `DefaultUser` | Admin user seeded (and marked verified) on first start |
| `Unsplash` | Access key for cover images |
| `Mailings` | Admin mailings: `PerMinute` (default 30), `DailyLimit` per rolling 24 h (default 280, under Brevo's free 300/day so service emails still fit) and optional `ApiBaseUrl` (public API URL, enables the one-click `List-Unsubscribe` header) |
| `Cloudflare` | Optional `ZoneId`, `ApiToken` and `SiteUrl` (default `https://www.quizlas.se`) for automatic edge-cache purging; empty disables it |
| `Serilog`, `Seq` | Logging |

### Installation

1. Clone the repo
   ```sh
   git clone https://github.com/nnajko/spotify-quiz.git
   cd spotify-quiz
   ```
2. Start PostgreSQL
   ```sh
   docker-compose up -d postgres
   ```
3. Create `src/Api/appsettings.Development.json` with your keys (see the table above and `.env.example`)
4. Run the API
   ```sh
   dotnet run --project src/Api/Api.csproj
   # or with hot reload
   dotnet watch --project src/Api/Api.csproj
   ```

The API runs at `http://localhost:8080` and Swagger UI at `/swagger` (Development only). Migrations are applied and the default admin is seeded on startup.

<p align="right">(<a href="#readme-top">back to top</a>)</p>

<!-- API ENDPOINTS -->
## API Endpoints

Auth: **No** = anonymous, **Yes** = logged-in user, **Admin** = Admin role. ⏱ = rate limited.

### Users and authentication

| Method | Endpoint | Auth | Description |
|--------|----------|------|-------------|
| POST | `/api/users` | No | Register (verification email; welcome credit on verification) |
| POST | `/api/users/verify-email` | No ⏱ | Verify email with token |
| POST | `/api/users/resend-verification` | No | Resend verification email |
| POST | `/api/users/login` | No ⏱ | Login (per-email lockout after repeated failures) |
| POST | `/api/users/google-login` | No ⏱ | Sign in with a Google ID token |
| GET | `/api/users/google/config` | No ⏱ | Whether Google sign-in is enabled, and its client ID |
| POST | `/api/users/refresh-token` | No | Rotate refresh token (token in JSON body) |
| POST | `/api/users/logout` | No | Revoke refresh token |
| POST | `/api/users/forgot-password` | No | Send password reset email |
| POST | `/api/users/reset-password` | No ⏱ | Reset password with token |
| PUT | `/api/users/change-password` | Yes | Change password (revokes all sessions) |
| PATCH | `/api/users/me/language` | Yes | Set email language |
| GET / PUT | `/api/users/me/username` | Yes | Get or set public username |
| DELETE | `/api/users/me` | Yes | Delete own account |
| GET | `/api/users/{username}/profile` | No | Public profile with published quizzes |
| GET | `/api/users`, `/api/users/{id}` | Admin | List or get users (the admin panel uses the paged `/api/admin/users`) |
| PUT / DELETE | `/api/users/{id}` | Admin | Update or delete user |

### Quizzes

| Method | Endpoint | Auth | Description |
|--------|----------|------|-------------|
| POST | `/api/quizzes/generate` | Yes | Generate a quiz from playlist URL(s) or songs, with a style (Festive/Classic/Nerdy), length (Short 10/Medium 15/Long 25) and optional season `theme` (e.g. `julquiz`); costs 1 credit |
| POST | `/api/quizzes/generate-trivia` | Yes | Generate a trivia quiz (frågesport) from a `topic`, with style, length and optional `theme`; multiple choice, costs 1 credit |
| POST | `/api/party` | Yes | Start a party (no AI, free, 10 per hour): without `playlistUrl`, random songs with previews from the whole library, optionally one `decade` (e.g. 1980, reliable years only) and `length` (Short/Medium/Long); with `playlistUrl`, that playlist (≥ 8 songs with previews, reused within a day). Creates a private, party-only quiz |
| GET | `/api/party/decades` | No ⏱ | Library songs with previews (`allCount`) and the decades with at least 30 songs with a reliable year (cached 1 h) |
| GET | `/api/quizzes/{id}/party` | No ⏱ | A party as a solo round (four options per song, right index included); other quizzes return `Party.NotAParty` |
| GET | `/api/quizzes/pending` | Yes | Own quiz generations in progress |
| GET | `/api/quizzes` | Yes | Own quizzes |
| GET / PUT / DELETE | `/api/quizzes/{id}` | Yes | Get, update or delete own quiz |
| GET | `/api/quizzes/{id}/public` | No | Quiz for playing (approved, or own/admin when authenticated) |
| GET | `/api/quizzes/public` | No ⏱ | Paginated published quizzes with search and sort |
| GET | `/api/quizzes/public/random?kind=Music\|Trivia` | No ⏱ | One random published quiz (skips poorly rated ones; music prefers quizzes where most songs have previews) |
| GET | `/api/quizzes/{id}/next?kind=Music\|Trivia` | No ⏱ | "Nästa quiz": up to 3 similar published quizzes (shared artists/decades/style, trivia topic words, then popularity), skipping ones the signed-in caller has played; cached 10 min |
| POST | `/api/quizzes/{id}/submit` / `withdraw` | Yes | Submit for review or withdraw |
| POST | `/api/quizzes/{id}/remix` | Yes | Copy a published quiz as an own draft |
| POST | `/api/quizzes/{quizId}/sections` | Yes | Add a section |
| PUT | `/api/quizzes/{quizId}/sections/order` | Yes | Reorder sections |
| POST | `/api/quizzes/{id}/questions/{questionId}/replace-song` | Yes | Replace a question's song from the source playlists |
| GET | `/api/quizzes/{id}/analytics` | Yes | Play statistics for own quiz |
| GET / PUT / DELETE | `/api/quizzes/{id}/rating` | No / Yes | Get or set own rating |
| GET / PUT / DELETE | `/api/quizzes/{id}/favorite` | No / Yes | Get or set favourite |
| GET | `/api/users/me/favorites`, `/api/users/me/favorite-ids` | Yes | Own favourites |
| PUT | `/api/quizzes/{id}/visibility` | Admin | Change visibility |
| GET | `/api/playlists/preview?url=` | Yes | Preview a playlist before generating |

### Sections and questions

| Method | Endpoint | Auth | Description |
|--------|----------|------|-------------|
| PUT / DELETE | `/api/sections/{id}` | Yes | Update or delete own section |
| PUT | `/api/sections/{sectionId}/questions/order` | Yes | Reorder questions |
| POST | `/api/sections/{sectionId}/questions/spotify` | Yes | Add a question from a Spotify track |
| PUT / DELETE | `/api/questions/{id}` | Yes | Update or delete own question |
| POST | `/api/questions/{id}/regenerate` | Yes | Let the AI rewrite a question (limited per quiz) |
| PUT / DELETE | `/api/trivia-questions/{id}` | Yes | Edit (text, correct answer, three wrong answers) or delete a trivia question |
| POST | `/api/trivia-questions/{id}/regenerate` | Yes | AI rewrite of a trivia question (same per-quiz cap) |
| PUT | `/api/sections/{sectionId}/trivia-order` | Yes | Reorder a section's trivia questions |
| GET / POST | `/api/sections`, `/api/sections/{id}`, `/api/sections/add-question` | Admin | Section administration |
| DELETE | `/api/sections/{sectionId}/questions/{questionId}` | Admin | Remove question from section |
| GET / POST | `/api/questions`, `/api/questions/{id}` | Admin | Question administration |
| GET / POST / PUT / DELETE | `/api/songs`, `/api/songs/{id}` | Admin | Song administration |

### Playing

| Method | Endpoint | Auth | Description |
|--------|----------|------|-------------|
| POST | `/api/quizzes/{id}/plays/start`, `/api/quizzes/plays/{sessionId}/complete` | No ⏱ | Record a play for analytics |
| POST | `/api/quizzes/{id}/scores` | No ⏱ | Submit answers (with optional `year`); scored on the server (final round ×2), best score saved for logged-in users. Year points are returned separately and aren't on the leaderboard |
| GET | `/api/quizzes/{id}/leaderboard` | No ⏱ | Top 10 plus own rank |
| GET | `/api/daily/today` | No ⏱ | Today's daily challenge (Stockholm date) |
| POST | `/api/daily/today/guesses` | No ⏱ | Guess one song; first answer counts |
| GET | `/api/daily/stats` | Yes | Own daily stats and streak |
| GET | `/api/quick-song/random` | No ⏱ | Random song for quick play |
| POST | `/api/live-games` | Yes | Create a live game (returns join code and host key). The quiz decides the mode: trivia quizzes are `Trivia`, party-only quizzes `Party`, other music quizzes `Classic` (a `mode` in the request is ignored) |
| GET | `/api/live-games/{code}` | No ⏱ | Public info about a live game |
| POST | `/api/live-games/{code}/next-round` | Yes | "Kör igen": play another quiz (or the same one) on a finished game, keeping code, players, teams and a paired TV. Body `{ hostKey, quizId }`; only the host who created the game. Round scores reset, evening totals (`eveningScore`) add up |

### Reports, discovery and misc

| Method | Endpoint | Auth | Description |
|--------|----------|------|-------------|
| POST | `/api/quizzes/{id}/reports` | No ⏱ | Report a quiz or question |
| GET | `/api/quizzes/{id}/reports` | Yes | Open reports on own quiz |
| POST | `/api/quizzes/{id}/reports/resolve` | Yes | Mark reports on own quiz as handled |
| GET | `/api/seasons/{slug}/quizzes` | No | Published quizzes curated for a season page (`julquiz`, `nyarsquiz`, `melodifestivalen-quiz`, `midsommarquiz`, `studentquiz`), in order |
| GET | `/api/stats/public` | No | Landing-page totals `{ quizzesCreated, plays }`, cached for an hour |
| GET | `/api/banners/active` | No | Active site banner |
| POST | `/api/contact` | No | Contact form (3 per hour per IP) |
| POST | `/api/feedback` | No ⏱ | "Tyck till": message and/or rating 1–4, page path (query string dropped), device; signed-in users get their account email (5 per hour per IP, honeypot) |
| POST | `/api/songs/{id}/playback-failures`, `/api/songs/playback-failures` | No ⏱ | A preview clip failed to play (`errorType` network/decode/unsupported/stalled/unknown, `source` host/tv/solo/daily/quick/party/other, `previewUrl` without query). The second form finds the song by the clip address. Counted per song, day, type and source; at most once per song and hour per IP, 60 reports per hour per IP |
| GET | `/api/credits` | Yes | Own credits |
| GET | `/api/payments/packages` | No | Credit packages |
| POST | `/api/payments/checkout` | Yes | Stripe Checkout (requires `acceptedWithdrawalWaiver: true`) |
| POST | `/api/payments/webhook` | No* | Stripe webhook (signature verified, idempotent per session) |

### Admin

All under `/api/admin`, Admin role required.

Quizzes owned by an admin account are publicly credited to **Quizlas** (like ownerless quizzes): list cards and the quiz page show Quizlas, and the admin's public profile lists none of them. The admin still owns and edits them.

| Area | Endpoints |
|------|-----------|
| Overview | `stats?days=7\|30\|90` (totals, period vs. previous period, daily series in Swedish time, newest users and quizzes), `badges` (pending review, open reports, unread messages, AI-flagged quizzes, songs whose clip failed in the last 24 h) |
| Users and credits | `users` (paged; `search`, `role`, `verified`, `sort`, `dir`), `users/{id}` (detail with latest quizzes and credit history), `users/{id}/role`, `users/{userId}/credits`, `credits/grant`, `credits/adjust` |
| Quizzes | `quizzes` (paged; `search`, `status`, `sort` = createdOnUtc/title/plays/rating, `dir`), `quizzes/pending`, `quizzes/pending-approval`, `quizzes/{id}/approve`, `reject`, `unpublish`, `regenerate-cover-image`, `quizzes/generate` (no credits, Quizlas-owned; `promptGuidance` ≤ 1000 chars, `theme`, `addToSeason`, `publishImmediately`), `quizzes/generate/prompt-preview` (assembled prompt, no AI call) |
| Seasons | `seasons` (counts per season), `seasons/{slug}/quizzes` (GET list, PUT ordered `quizIds`; new entries must be published) |
| Moderation | `moderation/overview`, `moderation/reviews/latest`, `moderation/quizzes/{quizId}/review`, `moderation/check-text`, `moderation/terms` |
| Reports | `reports` (paged; `status`, `reason`, `search`), `reports/open-count`, `reports/{id}/resolve`, `reports/{id}/dismiss` |
| Content | `banners`, `daily`, `songs/backfill-previews`, `songs/recheck-years` (re-checks original years for "Gissa året") |
| Contact | `contact-messages` (paged; `status` = all/unread/read, `kind` = all/contact/feedback, `search`), `contact-messages/unread-count`, `contact-messages/{id}/read`, delete |
| Playback failures | `song-failures?days=7\|30` (songs with failing clips, most failures first, with error types, sources, hosts, current preview and quiz count), `song-failures/{songId}/quizzes`, `song-failures/{songId}/refresh-preview` (new lookup through the preview sources), `remove-preview`, `resolve` (clears the counts) |
| Re-engagement | `reengagement/preview`, `reengagement/queue`, `reengagement/status`, `reengagement/test-email` |
| Mailings | `mailings` (list, POST draft), `mailings/{id}` (GET detail with counts and failures, PUT draft, DELETE draft), `mailings/preview` (renders unsaved content for the admin), `mailings/audience-count?audience=AllVerified\|Paying\|TestOnly`, `mailings/{id}/test` (to the admin only), `mailings/{id}/start`, `pause`, `resume`, `cancel`, `retry-failed` |

<p align="right">(<a href="#readme-top">back to top</a>)</p>

<!-- SIGNALR -->
## Real-time Multiplayer (SignalR)

The hub at **`/hubs/game`** powers live games and the host's phone remote. Start shows a `Ready` screen; the host's next press starts a 3-2-1 countdown and the server opens the first question when it ends. Multiple-choice questions (Party, Trivia) have a server-side 20 s answer window (+500 ms grace): later answers are rejected and the question is revealed automatically (or 1 s after everyone connected has answered). `LiveGameTimerService` drives these timers and broadcasts the changes. Between questions the game shows a short leaderboard (`Standings` phase), and players' time away from the game page (hidden page or disconnected while a question is open) is reported to the host only. Game and remote state is kept in memory, so a restart ends running games (a Redis store and SignalR backplane would be needed for more than one API instance).

- **Host**: `HostConnect(code, hostKey)`, then `Start`, `Next`, `Previous`, `Reveal`, `ShowScoreboard`, `Finish`, `AdjustPlayerScore`, `AdjustTeamScore`, `Kick`. Receives `HostState`.
- **Players**: `Join(code, nickname, team)`, `Rejoin`, `SubmitAnswerWithYear(artist, answer, year)` (`SubmitAnswer(artist, answer)` is kept for older clients), `SubmitDecisiveAnswer`. Receive `PlayerState` and `Kicked`. Correct answers (and the song year) are never sent before the reveal; scoring happens on the server (up to 50 players, 2–8 teams).
- **Extras** (`POST /api/live-games` takes `guessYear`, `speedBonus`, `doubleFinal`, each default true): 10 points per correct artist/answer, year guesses 9/6/3 for exact/±2/±5 years (only songs whose year is reliable, `Song.IsYearReliable`: the AI was highly confident and its year isn't later than Spotify's; older songs get this via System → Verktyg → "Kontrollera låtår"), a speed bonus of +4/+2 for a correct part in the first/second third of 30 seconds, and everything ×2 in the last round when there are two or more. Views carry a per-part `breakdown`.
- **Phone remote**: the screen calls `ScreenOpenRemote()` to get a single-use, 5-minute pairing token; the phone calls `RemotePair(token)` and then `RemoteCommand(next|previous|reveal|togglePlay|scoreboard|start)`. The screen relays a `RemoteStatus` back.
- **Visa på TV**: a TV opens quizlas.se/tv without logging in and calls `TvOpen()` for a 6-character code (10 minutes, single use, same alphabet as join codes); `TvResume(screenId, screenKey)` reattaches it after the browser sleeps. The host calls `HostPairTv(code)` (rate limited) to bind the TV to their game – a game has one TV, and pairing another replaces it – plus `HostUnpairTv()` and `HostGetTvStatus()`; the host group gets `TvStatus` when the TV connects or drops. The TV connection gets the `tv` role, so every host and player method rejects it, and it only receives `TvState`/`TvPaired` with `LiveGameTvView`: the shared screen with the clip URL, no time away or keys, and no answers before the reveal. TV screens are in memory (`InMemoryTvScreenStore`, idle cleanup after 4 hours).

<p align="right">(<a href="#readme-top">back to top</a>)</p>

<!-- PROJECT STRUCTURE -->
## Project Structure

```
src/
├── Api/                      # HTTP layer: Carter endpoint modules per feature, SignalR hub,
│   ├── Features/             #   middleware, Program.cs (forwarded headers, rate limiters)
│   └── Common/Extensions/    # HttpContext.GetClientIp()
├── Application/              # CQRS commands/queries/events per feature, validators, DTOs,
│   ├── Features/             #   interfaces, prompt-independent logic (moderation word lists,
│   └── Common/               #   fuzzy answer matching, preview search text, round planning)
├── Domain/                   # Entities and enums (Quiz, Song, User, Credit, QuizReport,
│                             #   DailyChallenge, QuizModerationReview, …)
├── Infrastructure/           # EF Core (DbContext, configurations, migrations), external services
│   ├── Data/                 #   (Spotify, Gemini + QuizPrompts, iTunes/Deezer previews, Stripe,
│   ├── Services/             #   SMTP email, Unsplash, caching, rate limiting, live-game stores),
│   ├── Jobs/                 #   Quartz jobs and options classes
│   └── Options/
└── SharedKernel/             # Result type, ApplicationError and per-domain error definitions

tests/
├── Common/                   # MockDbContext and shared fixtures
└── Application.Tests/        # Unit tests per feature
```

<p align="right">(<a href="#readme-top">back to top</a>)</p>

<!-- ARCHITECTURE -->
## Architecture

This project follows **Clean Architecture**: Domain has no dependencies, Application depends only on Domain and SharedKernel, Infrastructure implements Application interfaces, and the API wires everything up.

### Key Patterns

- **CQRS** with handlers per command/query and validation/logging decorators
- **Result pattern** instead of exceptions for business failures
- **Domain events** dispatched on `SaveChanges` (e.g. welcome credit, moderation trigger)
- **Atomic updates** (`ExecuteUpdate`, advisory locks, unique indexes) for credits, single-use tokens, regeneration slots and webhook idempotency

### Quiz generation

1. `POST /api/quizzes/generate` validates the request, reserves a credit and picks songs (preferring songs with previews).
2. `UpdateSongsJob` enriches song metadata and `GenerateQuizJob` asks Gemini for the quiz using the prompts in `Infrastructure/Services/QuizPrompts.cs`. A season `theme` and admin `promptGuidance` are added as their own sections after the rules (guidance is fenced and ranked below the accuracy and content rules) and stored on the quiz (`Theme`, `GenerationGuidance`).
   Backoffice generations can publish immediately or, when meant for a season, go to review (the AI moderation runs as usual); either way they are appended to the season's list (`AdminGenerationOutcome`).
3. Failures refund the credit exactly once; `SweepStuckQuizGenerationsJob` handles generations that stall.
4. Trivia quizzes (`Quiz.Kind = Trivia`, `Topic`) run through the same job (`GenerateQuizJob` with a topic instead of songs). Questions are `TriviaQuestion` rows (one correct + three wrong answers) under the sections; `TriviaQuestionRules` drops any that don't have exactly three distinct wrong answers different from the correct one.

### Multiple choice (party and trivia)

- `MultipleChoiceRules.Arrange` shuffles the four options deterministically per question id, so the TV, every phone and solo play show the same A–D.
- Party questions are built without AI by `PartyQuestionBuilder`: wrong options are other songs (titles or primary artists) from the same party, same decade first, then within ten years (reliable years only), skipping near-duplicates; questions alternate "which song" / "which artist". Only songs with a preview become questions.
- Library parties (`CreateLibraryPartyCommand`) sample in SQL (`ORDER BY random()`, 4× the wanted count) and then spread artists in memory (`PickSpread`).
- Live scoring: a right option is 10 points plus a speed bonus from 10 (instant) to 0 at 20 s; the double-points final applies. The correct option and answer counts are only in views after the reveal.
- Solo trivia is scored on the server like other quizzes (1 point per right option, final ×2). Solo party (replaying a party) is scored in the browser and not on the leaderboard.

### Credits

- 1 welcome credit after email verification (or Google sign-in), credits valid for 2 years, FIFO use
- Sources: `registration_bonus`, `purchase`, `admin_grant`, `refund`, `reengagement_bonus`, `mailing_bonus` (one per user and mailing, external reference `mailing:{id}`; bonuses don't count towards the paid tier)
- One generation per 30 minutes; quiz length Short (10), Medium (15) or Long (25) songs, capped at 10 for users who have never bought credits
- Packages: 1 for 19 SEK, 5 for 59 SEK, 10 for 99 SEK

### Mailings ("Utskick")

Admins write news emails in a small markup (`# Rubrik`, `## Underrubrik`, `**fet**`, `[länk](url)`, `[[Knapp]](url)`, `- punkt`, `---`) with the variables `{förnamn}`, `{villkorsdatum}` (send date + 30 days), `{spelaUrl}` and `{skapaUrl}`. `MailingMarkup` escapes everything first, allows only http(s)/mailto/site links and escapes variable values, so neither the body nor a user's name can inject HTML.
- Audiences: `AllVerified` (verified, `NewsEmails` on), `Paying` (also a completed Stripe purchase) or `TestOnly` (the admin). Recipients are fixed when sending starts (`MailingRecipients`, unique per mailing and user).
- `SendMailingsJob` sends paced batches. A recipient is marked as in progress before the SMTP call; one left in progress after a crash is marked failed (it may have been delivered) instead of being resent. Failed recipients can be retried by an admin.
- Optional bonus credit: granted after a successful send, once per user and mailing (recipient flag, credit lookup and a filtered unique index). Not for `TestOnly`.
- Unsubscribe: every email has `/avregistrera?token=…` in the footer plus `List-Unsubscribe` (mailto, and with `Mailings:ApiBaseUrl` an https one-click target with `List-Unsubscribe-Post`). The token is the user id with an HMAC derived from the JWT secret (no expiry, no extra config). `GET /api/mailings/unsubscribe?token=` reads the state; `POST` unsubscribes (also the RFC 8058 one-click target); `POST /api/mailings/resubscribe?token=` undoes it. It only sets `User.NewsEmails = false`; service emails are unaffected. Users can also switch it under Inställningar (`/api/users/me/email-preferences`, `news`).
- Audit: the mailing records who created and started it, when, and the recipient count; start/pause/resume/cancel are logged.

### Publication and moderation

`Draft` → `PendingApproval` → `Approved` / `Rejected`. Submitting (or an owner editing an approved quiz) triggers `ModerateQuizJob`: structural checks, a normalized Swedish/English word list and a Gemini review. In `Shadow` mode reviews are only recorded; in `Auto` mode clear cases are approved or sent back to Draft with feedback, never finally rejected without a human.

### Background jobs (Quartz)

| Job | Schedule | Purpose |
|-----|----------|---------|
| `UpdateSongsJob` → `GenerateQuizJob` | On demand | Quiz generation pipeline |
| `SweepStuckQuizGenerationsJob` | Every 5 min | Fail and refund stalled generations |
| `ModerateQuizJob` / `SweepUnmoderatedQuizzesJob` | On submit / every 15 min | Automated review |
| `SendReengagementEmailsJob` | Every 5 min (sends in paced batches) | Re-engagement campaign |
| `SendMailingsJob` | Every minute (at most `Mailings:PerMinute`, within `DailyLimit`) | Admin mailings ("Utskick") |
| `DataRetentionJob` | Daily 01:30 UTC | Retention policy (see `Retention` options) |
| `CleanupExpiredRefreshTokensJob` | Hourly | Remove expired refresh tokens |
| `BackfillSongPreviewsJob` | On demand (admin) | Look up missing previews |

### Security

- Client IP via `UseForwardedHeaders`, trusting only loopback/private networks (nginx); never reads `X-Forwarded-For` directly
- Per-IP rate limiting (`anonymous-public`, `public-search`) plus per-key limits (login failures, contact, reports, remix)
- Refresh tokens rotate on use and are revoked on password and role changes
- Non-approved quizzes are only visible to their owner and admins

<p align="right">(<a href="#readme-top">back to top</a>)</p>

<!-- DATABASE -->
## Database

PostgreSQL via `Npgsql.EntityFrameworkCore.PostgreSQL`. **Migrations are tracked in git** under `src/Infrastructure/Migrations` and applied automatically on startup.

```bash
# Add a new migration
dotnet ef migrations add <MigrationName> --project src/Infrastructure --startup-project src/Api

# Apply migrations manually
dotnet ef database update --project src/Infrastructure --startup-project src/Api

# Remove last migration
dotnet ef migrations remove --project src/Infrastructure --startup-project src/Api
```

Back up the database (`pg_dump`) before deploying a release that contains new migrations.

<p align="right">(<a href="#readme-top">back to top</a>)</p>

<!-- TESTING -->
## Testing

The project uses **xunit**, **NSubstitute** and **FluentAssertions**, with an in-memory `MockDbContext`. Logic that relies on PostgreSQL features (`ExecuteUpdate`, advisory locks) is verified against a real database instead.

```bash
dotnet test                                                     # all tests
dotnet test --filter "FullyQualifiedName~GenerateQuiz"          # by name
dotnet test --collect:"XPlat Code Coverage"                     # with coverage
```

The build uses `AnalysisMode=All` and should produce **zero warnings**.

<p align="right">(<a href="#readme-top">back to top</a>)</p>

<!-- DEPLOYMENT -->
## Deployment

### Docker

```bash
make build            # docker build -t quiz.api:latest .
make push             # tag and push to ghcr.io
docker-compose up -d  # API + PostgreSQL for local use
```

Multi-stage build on `mcr.microsoft.com/dotnet/aspnet:10.0-alpine`; the container runs as the non-root `app` user and exposes port 8080.

### Reverse proxy (nginx)

- Forward `X-Forwarded-For` and `X-Forwarded-Proto` to the API
- Proxy **`/hubs/`** with WebSocket upgrade headers and a long `proxy_read_timeout`
- Use `127.0.0.1` rather than `localhost` in `proxy_pass`, and `proxy_buffer_size 16k` for the SvelteKit frontend
- Behind Cloudflare, restore the visitor IP with `real_ip_header CF-Connecting-IP` and Cloudflare's `set_real_ip_from` ranges

### External services

- **Stripe webhook** events: `checkout.session.completed` and `checkout.session.async_payment_succeeded`
- **Email**: publish SPF and DKIM for the sending domain (e.g. via your SMTP provider) or Gmail will reject or hide messages
- **Google sign-in**: authorised JavaScript origins for the frontend URLs (see the Google Cloud Console)
- **Logs**: set Seq retention to match the privacy policy (30 days)
- **Cloudflare cache purging** (optional): set `Cloudflare__ZoneId` and `Cloudflare__ApiToken` (a token with only *Zone → Cache Purge → Purge* for the site's zone). When public content changes (quiz approved/unpublished/edited/deleted, season list saved, username or name changed, banner changed), the API purges the affected pages – quiz page, landing, explore pages 1–5, sitemap, season pages, profiles – or the whole zone for banner changes. Purges are batched over 2 s and repeated after 70 s, because the SvelteKit server caches API responses for up to 60 s. Without the variables nothing is purged and pages expire on their own

### Code Style

`.editorconfig` defines the style (file-scoped namespaces, primary constructors, explicit types, Allman braces, 4-space indent).

```bash
dotnet format                       # format
dotnet format --verify-no-changes   # check
```

<p align="right">(<a href="#readme-top">back to top</a>)</p>

<!-- KNOWN LIMITATIONS -->
## Known Limitations

- **Spotify-owned playlists** (editorial lists, Discover Weekly, Daily Mix; ids starting with `37i9dQZF`) return 404 to newer apps since November 2024 and can't be used.
- **Spotify Developer Policy** restricts games/trivia and feeding Spotify content into AI models. Review it before relying on Spotify for growth.
- **Live games and remote sessions** live in memory on a single instance.
- **AI-generated facts** can be wrong; players can report errors and owners can regenerate questions.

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
* [Google Gemini](https://ai.google.dev/)
* [Stripe API](https://stripe.com/docs/api)
* [Clean Architecture by Robert C. Martin](https://blog.cleancoder.com/uncle-bob/2012/08/13/the-clean-architecture.html)

<p align="right">(<a href="#readme-top">back to top</a>)</p>
