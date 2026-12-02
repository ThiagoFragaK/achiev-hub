# SECURITY_THREAT_MODEL — AchievHub + SteamSync

**Date:** 2026-11-28  
**Scope:** `achiev-hub` (ASP.NET Core API + Vue SPA) and companion worker `steam-sync` (shared Postgres + RabbitMQ).  
**Auth model (as-built):** Steam ID + password and Steam OpenID 2.0 → JWT in HttpOnly cookie; `TokenVersion` revocation with short-TTL memory cache.  
**Canonical document:** this file in `achiev-hub`. `steam-sync` is treated as a trust-boundary component of the same system.

---

## 1. Attack surface inventory

### 1.1 HTTP — achiev-hub.Server

| Method | Path | Auth | Notes |
|--------|------|------|-------|
| POST | `/api/login` | anon + rate limit `auth` | SteamId + password → HttpOnly cookie |
| POST | `/api/logout` | auth | Bumps `TokenVersion`, clears cookie |
| GET | `/api/me` | auth | Session hydrate for SPA |
| GET | `/api/auth/steam` | anon | Steam OpenID redirect |
| GET | `/api/auth/steam/callback` | anon | OpenID assertion; one-time exchange code |
| POST | `/api/auth/steam/exchange` | anon | Code → cookie |
| POST | `/api/register/validate-steam` | anon + rate limit | Steam `GetPlayerSummaries` |
| GET | `/api/register/status?steamId=` | anon | Sync/provisioning status |
| POST | `/api/register/send-verification` | anon + rate limit | ZeroBounce gate + Postmark email code |
| POST | `/api/register/confirm-code` | anon | |
| POST | `/api/register` | anon + rate limit | Creates user + enqueues FirstSync |
| POST | `/api/password-reset/send-code` | anon + rate limit | Steam+email match; ZeroBounce + Postmark OTP |
| POST | `/api/password-reset/confirm-code` | anon + rate limit | Issues single-use reset token |
| POST | `/api/password-reset/reset` | anon + rate limit | Sets new password; bumps `TokenVersion` |
| GET | `/api/steam/players/{steamId}` | auth | Steam ID bound to session |
| GET | `/api/steam/games…` | auth + rate limit `steam` | Library / recent / achievements; Steam ID bound |
| POST | `/api/steam/games/{appId}/sync-achievements` | auth | Manual sync + cooldown / daily limits |
| POST | `/api/steam/games/sync` | auth | Enqueues RabbitMQ job |
| GET | `/api/steam/sync/status` | auth | Own sync status |
| * | `/api/goals…` | auth | Owner-scoped |
| * | `/api/users/stats…` | auth | JWT user |
| GET/PUT/DELETE | `/api/users/{id}` | auth | Self or admin; no list-all |
| POST/DELETE | `/api/users` | admin | Create/delete admin-only |
| GET | `/api/users-games/{id}` | auth | Self or admin |
| POST/PUT | `/api/users-games` | admin | Inventable row writes admin-only |
| GET | `/api/users-achievements/{id}` | auth | Self or admin |
| POST/PUT | `/api/users-achievements` | admin | Inventable row writes admin-only |
| * | `/api/goal-achievements` | auth | Admin list; owner checks on mutate |
| * | `/api/games`, `/api/achievements` | auth | Catalog; mutate typically admin |
| GET | OpenAPI | Development only | `MapOpenApi()` |
| * | SPA static + fallback `/index.html` | public | Vue assets |

Domain exceptions map to ProblemDetails via `IExceptionHandler`. No guest JWT. No public webhooks / GraphQL / metrics endpoints.

### 1.2 Background / messaging — steam-sync

| Queue | Consumer | Trust model |
|-------|----------|-------------|
| `steam_sync_jobs` | `SteamSyncConsumer` | Broker trust; payload `UserId` + `SteamId` validated against DB |
| `first_sync` | `FirstSyncConsumer` | Same |
| `games_list_sync` | `GamesListSyncConsumer` | Same |
| `user_achievements_sync_high/low` | Achievement consumers | Same |
| `sync_library` | `SyncLibraryConsumer` | Same |
| `global_achievement_update` | Global % consumer | AppId only |

**Cron / timers:** `DailyUpdateWorker` (NightlyCron), optional `GlobalPercentBackfillWorker` on startup.

**Publisher:** achiev-hub `SteamSyncClient` / topology initializer declares queues at API startup.

### 1.3 External integrations

| System | Direction | Credentials |
|--------|-----------|-------------|
| Steam OpenID (`steamcommunity.com/openid/login`) | inbound redirect | Realm / return URL from `PublicOrigin` |
| Steam Web API (`api.steampowered.com`) | outbound | Publisher Web API key |
| Steam Store (`store.steampowered.com/api`) | outbound | none |
| Steam CDNs (client images) | browser | none |
| Postmark | outbound | Server token |
| ZeroBounce | outbound | API key |
| PostgreSQL | bi-dir | connection string |
| RabbitMQ | bi-dir | username/password |

---

## 2. Data-flow diagram (trust boundaries)

```mermaid
flowchart TB
  subgraph untrusted [Untrusted]
    Browser["Browser / Vue SPA"]
    Attacker["Attacker on Internet"]
  end

  subgraph dmz [App trust boundary]
    Api["achiev-hub.Server"]
    Worker["steam-sync Worker"]
  end

  subgraph data [Data plane]
    Pg[(PostgreSQL)]
    Mq[RabbitMQ]
  end

  subgraph external [Third parties]
    SteamApi["Steam Web API"]
    SteamOid["Steam OpenID"]
    Postmark["Postmark"]
    ZeroBounce["ZeroBounce"]
  end

  Attacker --> Browser
  Attacker -->|"HTTP/HTTPS"| Api
  Browser -->|"HttpOnly cookie + same-origin fetch"| Api
  Api --> Pg
  Api -->|"sync jobs"| Mq
  Mq --> Worker
  Worker --> Pg
  Api -->|"HTTPS + API key"| SteamApi
  Worker -->|"HTTPS + API key"| SteamApi
  Browser -->|"OpenID redirect"| SteamOid
  SteamOid -->|"callback"| Api
  Api -->|"email validate"| ZeroBounce
  Api -->|"email codes"| Postmark
```

**Trust notes**

- Browser is untrusted; auth token is HttpOnly (not readable by JS). XSS can still drive same-origin requests while the cookie is valid (CSRF mitigated by SameSite=Lax + cookie not set cross-site for typical APIs).
- RabbitMQ remains a high-privilege channel; workers bind `UserId`↔`SteamId` before writing libraries.
- Steam Web API key is equivalent to quota + access to public-profile endpoints for any SteamID64.
- Postgres holds password hashes and emails; worker has full schema access.

---

## 3. Asset inventory (personal / sensitive data)

| Asset | Stored where | Retention (as-built) | Who accesses |
|-------|--------------|----------------------|--------------|
| Email | `users.Email`, `email_verifications`, `password_resets` | Indefinite until account delete / purge | API, DB admins, Postmark / ZeroBounce (transient) |
| Password hash (BCrypt) | `users.Password` | Same | API only |
| SteamID64 | `users.SteamId`, JWT claim, jobs | Same | API, worker, Steam API calls |
| Role / Status / TokenVersion | DB + JWT | Same | API (`TokenVersion` cached ~45s in memory) |
| Library / playtime / achievements | `users_games`, `users_achievements` | Same | API (owner/admin), worker |
| Goals | `goals`, `goal_achievements` | Same | API (owner-scoped), worker refresh |
| Sync progress / LastError | `user_sync_status` | Same | API, worker |
| Avatar / personaName | Client cache / live Steam | Ephemeral | Authenticated callers |
| JWT access token | HttpOnly cookie | Until expiry or logout | Browser cookie jar (not JS) |
| User profile JSON | `localStorage` (`achiev-hub-user`) | Until logout | Browser JS (non-secret) |
| Steam Web API key | User secrets / env | Until rotated | API + worker |
| JWT signing key | User secrets / env | Until rotated | API |
| Postmark server token | Config / env | Until rotated | API |
| ZeroBounce API key | Config / env | Until rotated | API |
| DB / RabbitMQ credentials | Config / compose | Until rotated | Hosts |

No CPF/government IDs. No payment data.

---

## 4. STRIDE (prioritized) — current controls

### Browser / SPA

| Threat | Priority | Control |
|--------|----------|---------|
| XSS → token theft (I) | Medium | JWT in HttpOnly cookie; SPA stores profile only |
| CSRF | Low–Med | SameSite=Lax cookie; prefer same-origin SPA |
| Open redirect post-OpenID | Low | Fixed return URL / exchange code flow |

### API (achiev-hub.Server)

| Threat | Priority | Control |
|--------|----------|---------|
| Spoofed Steam identity (S) | Mitigated | Steam ID bound to JWT; OpenID-validated steam_id |
| IDOR on inventable rows (E) | Mitigated | GET self/admin; Create/Update admin-only for users-games/achievements |
| Missing admin enforcement (E) | Mitigated | `[Authorize(Roles = "admin")]` / `ForbidUnless*` |
| Credential stuffing (S) | Mitigated | Rate limit policy `auth` |
| Steam API key abuse (D) | Reduced | Bound steamId + rate limit `steam` + sync cooldowns |
| Information disclosure (I) | Reduced | ProblemDetails / generic 503; no list-all users; anti-enumeration on register |
| Tampering sync jobs if MQ exposed (T) | High if exposed | Keep broker private; worker validates UserId↔SteamId |

### PostgreSQL / RabbitMQ / worker

| Threat | Priority | Control |
|--------|----------|---------|
| Weak local defaults | Medium (dev) | Compose requires env; production secrets via env / user-secrets |
| Spoofed jobs | Reduced | DB bind check in worker |
| Rate-limit storms | Medium | Worker concurrency throttle + hub cooldowns |
| Secrets in repo | Mitigated | Keys via user-secrets / `.env` (gitignored); rotate Steam + JWT after exposure |

### Steam / Postmark / ZeroBounce

| Threat | Priority | Notes |
|--------|----------|-------|
| Phishing for Steam password | N/A | OpenID or local password only |
| Email enumeration | Low | Generic success paths on verification / password-reset send; ZeroBounce rejects junk before send |
| Password-reset abuse | Reduced | Rate limit `auth`; Steam+email must match; OTP lockout; TokenVersion bump on success |

---

## 5. Secrets map

| Secret | Intended location | Notes |
|--------|-------------------|-------|
| Steam Web API key | User secrets / env `STEAM_API_KEY` / `SteamApi__ApiKey` | Never commit live keys; rotate if leaked |
| JWT signing key | User secrets / env `Jwt__Key` | 32+ random bytes; rotate invalidates sessions |
| Postgres password | Env / compose | No production defaults in tracked config |
| RabbitMQ | Env / compose | Keep management UI off public internet |
| Postmark | Env | Optional when email verification disabled |
| ZeroBounce | Env | Required when sending registration OTP |
| Seed passwords | Dev only | `DbSeeder` Development-only |

**Frontend env:** no `VITE_*` secrets.  
**`.gitignore`:** ignores `.env`, `appsettings.*.local.json`, secrets.  
**Docker:** `docker-compose.yml` injects secrets from env; `docker-compose.dev.yml` overlays Development settings.

---

## 6. Assumptions and out-of-scope

- Production deployment topology (TLS termination, private RabbitMQ/Postgres networks) is assumed correct; internet-exposed MQ/DB remains catastrophic.
- Legal retention periods (LGPD) require product owner input.
- Short-TTL `TokenVersion` cache (~45s) can delay revocation slightly after logout; acceptable tradeoff vs per-request DB hit.
