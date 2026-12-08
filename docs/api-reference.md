# EventHorizon API Reference

All routes are served under `/api` by `EventHorizon.Api`.

## Security, Authentication & CSRF Rules

- **Session Cookie**: `EventHorizon.Session` (`HttpOnly = true`, `SameSite = Strict`, `SecurePolicy = SameAsRequest` in Development / `Always` outside Development, 8-hour sliding expiration). Every authenticated request also validates via `OnValidatePrincipal` that the user still exists, `IsActive == true`, and their stored role matches the session claim.
- **CSRF Protection**: Authenticated mutating requests (`POST`, `PUT`, `PATCH`, `DELETE`, excluding `POST /api/auth/login`) must include an `X-XSRF-TOKEN` header matching the anti-forgery token issued in the `XSRF-TOKEN` cookie. Missing or invalid tokens return `403 Forbidden`.
- **RBAC Policies**:
  - `RequireReadAccess`: `Admin`, `SecurityAnalyst`, `Viewer`
  - `RequireAnalystAccess`: `Admin`, `SecurityAnalyst`
  - `RequireAdminAccess`: `Admin`

---

## Authentication (`/api/auth`)

| Method | Route | Policy | Description | Responses |
| :--- | :--- | :--- | :--- | :--- |
| `GET` | `/api/auth/csrf` | `AllowAnonymous` | Issues/refreshes the `XSRF-TOKEN` cookie. | `204` |
| `POST` | `/api/auth/login` | `AllowAnonymous` | Authenticates username/password and sets session + CSRF cookies. | `200`, `401` |
| `POST` | `/api/auth/logout` | `AllowAnonymous` | Signs out cookie session and deletes `XSRF-TOKEN` cookie. (Requires `X-XSRF-TOKEN` if authenticated.) | `204`, `403` |
| `GET` | `/api/auth/me` | `Authorize` | Returns current authenticated user (`AuthUserDto`) and refreshes `XSRF-TOKEN`. | `200`, `401` |

---

## Dashboard (`/api/dashboard`)

| Method | Route | Policy | Description | Responses |
| :--- | :--- | :--- | :--- | :--- |
| `GET` | `/api/dashboard/status` | `AllowAnonymous` | Reports service status, database connectivity, and EF provider name. | `200` |
| `GET` | `/api/dashboard/overview` | `RequireReadAccess` | Aggregate counts for events (by status), open/critical alerts, and enabled rules. | `200`, `401` |
| `GET` | `/api/dashboard/processing-health` | `RequireReadAccess` | Queue distribution, total/failed attempts, average latency (`ms`), and last processed timestamp. | `200`, `401` |
| `GET` | `/api/dashboard/activity` | `RequireReadAccess` | Alert lifecycle breakdown, active alert severity counts, recent processing attempts, and recent investigation history. | `200`, `401` |

---

## Events (`/api/events`)

| Method | Route | Policy | Description | Responses |
| :--- | :--- | :--- | :--- | :--- |
| `POST` | `/api/events` | `RequireAnalystAccess` | Ingests an event (`EventType`, `Source`, `Severity`, optional `Actor`, `Target`, `IpAddress`, `CorrelationId`, `PayloadJson`, `OccurredAt`). Validates JSON payload. | `202`, `400`, `401`, `403` |
| `GET` | `/api/events` | `RequireReadAccess` | Paginated query (`status`, `severity`, `eventType`, `source`, `page`, `pageSize`). | `200`, `401` |
| `GET` | `/api/events/{id}` | `RequireReadAccess` | Full event detail including JSON payload and all `ProcessingAttempt` entries. | `200`, `401`, `404` |
| `POST` | `/api/events/{id}/retry` | `RequireAnalystAccess` | Requeues a `Failed` or `DeadLettered` event back to `Pending` and resets `RetryCount` to `0`. | `202`, `401`, `403`, `404`, `409` |

---

## Security Alerts & Investigation (`/api/alerts`)

| Method | Route | Policy | Description | Responses |
| :--- | :--- | :--- | :--- | :--- |
| `GET` | `/api/alerts` | `RequireReadAccess` | Paginated alert list (`status`, `severity`, `page`, `pageSize`). | `200`, `401` |
| `GET` | `/api/alerts/{id}` | `RequireReadAccess` | Alert details and correlated event IDs. | `200`, `401`, `404` |
| `GET` | `/api/alerts/{id}/investigation` | `RequireReadAccess` | Complete investigation dossier: alert metadata, triggering `DetectionRule`, correlated `EventDetailDto` timeline, analyst notes, lifecycle history, and recommended action. | `200`, `401`, `404` |
| `PATCH` | `/api/alerts/{id}/status` | `RequireAnalystAccess` | Enforces allowed status transitions, updates `AcknowledgedAt`/`ResolvedAt`/`ResolutionNotes`, and records `StatusChanged` history entry. | `200`, `400`, `401`, `403`, `404`, `409` |
| `POST` | `/api/alerts/{id}/notes` | `RequireAnalystAccess` | Appends a persisted `AlertInvestigationNote` and records a `NoteAdded` history entry. | `201`, `400`, `401`, `403`, `404` |

### Allowed Alert Status Transitions

- `Open` → `Acknowledged`, `Investigating`, `Resolved`, `Dismissed`
- `Acknowledged` → `Investigating`, `Resolved`, `Dismissed`
- `Investigating` → `Acknowledged`, `Resolved`, `Dismissed`
- `Resolved` → `Open`, `Investigating` *(clears `ResolvedAt` upon reopen)*
- `Dismissed` → `Open`

---

## Detection Rules (`/api/rules`)

| Method | Route | Policy | Description | Responses |
| :--- | :--- | :--- | :--- | :--- |
| `GET` | `/api/rules` | `RequireReadAccess` | Lists all detection rules. | `200`, `401` |
| `GET` | `/api/rules/{id}` | `RequireReadAccess` | Gets a single detection rule by ID. | `200`, `401`, `404` |
| `POST` | `/api/rules` | `RequireAdminAccess` | Creates a new rule (`Threshold`, `SeverityMatch`, or `FieldPattern`). Returns `409` on duplicate rule name. | `201`, `400`, `401`, `403`, `409` |
| `PATCH` | `/api/rules/{id}` | `RequireAdminAccess` | Updates rule fields or toggles `IsEnabled`. | `200`, `400`, `401`, `403`, `404`, `409` |

---

## Security Scenarios (`/api/scenarios`)

| Method | Route | Policy | Description | Responses |
| :--- | :--- | :--- | :--- | :--- |
| `GET` | `/api/scenarios` | `RequireReadAccess` | Lists the 4 built-in scenario definitions (`brute-force-login`, `privilege-escalation`, `account-lockout`, `windows-service-stopped`). | `200`, `401` |
| `POST` | `/api/scenarios/{key}/run` | `RequireAnalystAccess` | Dispatches realistic scenario telemetry through `IEventService` with a shared `CorrelationId` (optional `Actor`, `Target`, `IpAddress` overrides). | `202`, `401`, `403`, `404` |
| `GET` | `/api/scenarios/runs/{correlationId}` | `RequireReadAccess` | Returns live processing counts, generated events, and correlated alerts for a scenario run. | `200`, `401`, `404` |

---

## Administration (`/api/users`, `/api/system`)

| Method | Route | Policy | Description | Responses |
| :--- | :--- | :--- | :--- | :--- |
| `GET` | `/api/users` | `RequireAdminAccess` | Lists all user accounts and roles. | `200`, `401`, `403` |
| `POST` | `/api/users` | `RequireAdminAccess` | Provisions a new user with `PasswordHasher<AppUser>` password hashing. | `201`, `400`, `401`, `403`, `409` |
| `PATCH` | `/api/users/{id}` | `RequireAdminAccess` | Updates `DisplayName`, `Role`, or `IsActive` (admins cannot deactivate or demote their own active account). | `200`, `400`, `401`, `403`, `404`, `409` |
| `GET` | `/api/system/config` | `RequireAdminAccess` | Reads persisted `SystemConfig` parameters (`PollIntervalSeconds`, `BatchSize`, `DefaultMaxRetries`, `RetryBackoffBaseSeconds`, `LeaseDurationSeconds`). | `200`, `401`, `403` |
| `PUT` | `/api/system/config` | `RequireAdminAccess` | Validates and updates live worker/ingestion parameters immediately applied on subsequent batches. | `200`, `400`, `401`, `403` |
