# AchievHub

Track Steam games and achievements, store a personal library, and set completion goals.

The backend talks to the Steam Web API and persists users, games, achievements, and goals in PostgreSQL. Library and achievement sync run asynchronously via RabbitMQ and the companion `steam-sync` worker. The Vue 3 SPA is served through the ASP.NET Core host.

## Stack

| Layer | Tech |
| --- | --- |
| API | ASP.NET Core 10 |
| UI | Vue 3 + Vite (library, goals, stats, auth flows) |
| Database | PostgreSQL + EF Core |
| Messaging | RabbitMQ → `steam-sync` worker |
| Steam | Web API + OpenID 2.0 + Store app details |

## Prerequisites

- [.NET 10 SDK](https://dotnet.microsoft.com/download)
- [Node.js](https://nodejs.org/) 20.19+ or 22.12+
- PostgreSQL (default local database name: `achievhub`)
- RabbitMQ (required for sync enqueue)
- A [Steam Web API key](https://steamcommunity.com/dev/apikey)

## Setup

1. Clone the repo and restore the frontend:

   ```bash
   cd achiev-hub.client
   npm install
   ```

2. Ensure PostgreSQL and RabbitMQ are running (or `docker compose up postgres rabbitmq`). Migrations and Development seed users apply automatically when the API starts. To apply migrations manually from `achiev-hub.Server`:

   ```bash
   cd achiev-hub.Server
   dotnet ef database update
   ```

   Optional local overrides: copy `appsettings.Development.local.json.example` to `appsettings.Development.local.json` (gitignored).

3. Put secrets in [user secrets](https://learn.microsoft.com/en-us/aspnet/core/security/app-secrets) (do not commit them). Tracked `appsettings*.json` files must not contain live API keys:

   ```bash
   cd achiev-hub.Server
   dotnet user-secrets set "SteamApi:ApiKey" "YOUR_KEY"
   # Optional override if you do not use appsettings.Development.json Jwt:Key:
   # dotnet user-secrets set "Jwt:Key" "a-long-random-secret-at-least-32-bytes"
   ```

   Docker Compose reads `STEAM_API_KEY` / `Jwt__Key` from the environment (see `.env.example`). After rotating keys, regenerate the Steam Web API key and replace `Jwt__Key` with a new 32+ byte secret, then redeploy API (and worker) so all instances share the new values.

## Auth

Login supports Steam OpenID and Steam ID + password. Successful auth sets an **HttpOnly** session cookie (`__Host-achiev_hub_at` on HTTPS, or `achiev_hub_at` on HTTP). The SPA keeps a non-secret user profile in `localStorage` and hydrates it from `GET /api/me`; JWTs are not stored in JavaScript.

OpenID callback URLs are derived from `SteamOpenId:PublicOrigin` when set, otherwise from the incoming request host (with forwarded headers enabled for proxies). In Development, `PublicOrigin` defaults to `https://localhost:7254`. In production, set `SteamOpenId__PublicOrigin` to your public HTTPS origin if the request host is unreliable.

Development seed users (empty password hash placeholder in `DbSeeder` — prefer OpenID or register for local use):

| Steam ID | Email | Role |
| --- | --- | --- |
| `76561198000000001` | `user@example.com` | user |
| `76561198000000002` | `admin@example.com` | admin |

| Method | Path | Description |
| --- | --- | --- |
| `POST` | `/api/login` | `{ steamId, password }` → sets auth cookie |
| `GET` | `/api/auth/steam` | Begin Steam OpenID |
| `POST` | `/api/auth/steam/exchange` | Exchange one-time code → sets auth cookie |
| `GET` | `/api/me` | Current user (cookie session) |
| `POST` | `/api/logout` | Clear cookie + bump `TokenVersion` |

Protected APIs require a valid cookie (or `Authorization: Bearer` when present). Steam proxy endpoints bind `steamId` to the authenticated account.

## Run

From Visual Studio, start the **achiev-hub.Server** project (HTTPS profile). The SPA proxy starts Vite automatically.

From the CLI:

```bash
cd achiev-hub.Server
dotnet run
```

- API: `https://localhost:7254` (or `http://localhost:5067`)
- Vue dev server (via SPA proxy): `https://localhost:9100`
- OpenAPI document in Development: `/openapi/v1.json`

## Client features

The Vue app includes:

- Steam OpenID + password login and email registration
- Home / recent games, library (`My games`), game detail + achievements
- Goals (create, track, abandon/reopen)
- Stats and calculator
- Cookie-backed session bootstrap (`session.js` + `http.js`)

## API (high level)

Steam (authenticated; Steam ID bound to the session):

| Method | Path | Description |
| --- | --- | --- |
| `GET` | `/api/steam/players/{steamId}` | Player profile |
| `GET` | `/api/steam/games` | Owned library (paged) |
| `GET` | `/api/steam/games/recent` | Recently played (paged) |
| `GET` | `/api/steam/games/{appId}` | Store / game details |
| `GET` | `/api/steam/games/{appId}/achievements` | Schema + player unlocks |
| `POST` | `/api/steam/games/sync` | Enqueue library sync (RabbitMQ) |
| `POST` | `/api/steam/games/{appId}/sync-achievements` | Manual achievement sync |

Persisted resources (owner-scoped or admin where noted): `/api/users`, `/api/games`, `/api/achievements`, `/api/goals`, `/api/users-games`, `/api/users-achievements`, `/api/goal-achievements`.

## Project layout

```
achiev-hub.Server/     ASP.NET Core API
  Api/                 Controllers, exception handling
  Application/         Services, DTOs, interfaces, domain exceptions
  Domain/              Entities, enums
  Infrastructure/      EF Core, auth, Steam HTTP, RabbitMQ, security
achiev-hub.client/     Vue 3 + Vite SPA
achiev-hub.slnx        Solution
```

Companion worker: [`steam-sync`](../steam-sync) consumes RabbitMQ jobs and writes library / achievement data into the shared database.

## Docker

Production-oriented Compose (`docker-compose.yml`) builds the API image and runs Postgres + RabbitMQ + API. Dev overlay (`docker-compose.dev.yml`) sets `ASPNETCORE_ENVIRONMENT=Development` and local OpenID origin. The API image build context is the **parent folder** (`MyApps`) so the sibling `steam-sync` `SteamSync.Shared` project is available (shared RabbitMQ contracts).

1. Copy the env template and set secrets:

   ```bash
   cp .env.example .env
   ```

2. Start the stack:

   ```bash
   # Production-like
   docker compose up --build

   # Local Development overlay
   docker compose -f docker-compose.yml -f docker-compose.dev.yml up --build
   ```

- App: `http://localhost:8080`
- Postgres: `localhost:6110`
- RabbitMQ management: `localhost:15672`

EF Core migrations run on API startup. For local development without the API container:

```bash
docker compose up postgres rabbitmq
```

Run `steam-sync` separately against the same Postgres and RabbitMQ (see that repo’s README).
