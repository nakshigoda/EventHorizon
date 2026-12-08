# EventHorizon — Security Event Monitoring & Processing Platform

**EventHorizon** is a full-stack security operations (SecOps) event monitoring, background processing, rule-based threat detection, and incident investigation application built with **ASP.NET Core (.NET 10)**, a **.NET Worker Service**, **Entity Framework Core + SQLite**, and a **React / TypeScript** console.

It models a complete local security telemetry pipeline from ingestion to closure:

`Event Ingestion → Background Processing → Rule Evaluation → Threat Detection → Alert Generation → Investigation → Incident Resolution`

---

## Problem Statement

Security telemetry systems must ingest bursts of heterogeneous events quickly without blocking callers, evaluate sliding-window and single-event detection rules asynchronously, survive worker interruptions without losing or double-processing events, prevent alert flooding during active attacks, and give analysts a structured workspace to investigate evidence, record notes, and audit incident resolution.

EventHorizon implements these primitives cleanly on top of a layered .NET architecture and SQLite WAL persistence for local execution and engineering demonstration.

---

## Key Features & Capabilities

- **Asynchronous Event Ingestion & Telemetry Stream**: Validates JSON payloads, records event metadata (`EventType`, `Source`, `Severity`, `Actor`, `Target`, `IpAddress`, `CorrelationId`), and queues events in `Pending` state for background processing.
- **Lease-Based Worker Processing**: A dedicated `.NET` `BackgroundService` sweeps expired worker leases, claims pending or due-retry events atomically with optimistic concurrency tokens, and logs every execution attempt (`ProcessingAttempt`) with latency and outcome.
- **Rule-Based Threat Detection Engine**: Evaluates enabled rules across three condition types (`Threshold`, `SeverityMatch`, `FieldPattern`), links correlated events via `AlertEvent`, and suppresses duplicate alerts within configurable cooldown windows.
- **Alert Investigation Workspace**: Dedicated investigation view combining alert summary, triggering rule criteria, actor/target/IP/source attribution, correlated event evidence with inline JSON payloads and attempt logs, persisted analyst notes (`AlertInvestigationNote`), status transitions with resolution notes, and chronological audit history (`AlertHistoryEntry`).
- **Security Scenario Simulator**: Dispatches four realistic attack telemetry scenarios through the real ingestion API so the background worker and detection engine process them end-to-end with live run status tracking.
- **Cookie Authentication, CSRF Protection & RBAC**: `PasswordHasher<AppUser>` password hashing, `HttpOnly` + `SameSite=Strict` session cookies with live principal validation, anti-forgery `X-XSRF-TOKEN` enforcement on authenticated mutations, and role-based access control (`Admin`, `SecurityAnalyst`, `Viewer`).
- **Live Admin & Worker Configuration**: Admin console for managing user accounts/roles and tuning `PollIntervalSeconds`, `BatchSize`, `DefaultMaxRetries`, `RetryBackoffBaseSeconds`, and `LeaseDurationSeconds` without restarting services.

---

## Technology Stack

| Layer | Technologies |
| :--- | :--- |
| **Backend API** | C#, .NET 10 (`net10.0`), ASP.NET Core Web API, Cookie Authentication, Anti-Forgery (`IAntiforgery`), Policy-Based Authorization, `ProblemDetails` |
| **Background Worker** | .NET Generic Host (`Microsoft.NET.Sdk.Worker`), `BackgroundService` polling & lease recovery |
| **Data Access** | Entity Framework Core 10.0.1, SQLite (`WAL` journal mode via connection interceptor), SQL Server configuration support |
| **Frontend** | React 19, TypeScript 5.7, Vite 6, Tailwind CSS v4, Radix UI primitives, Lucide icons |
| **Testing** | xUnit, `Microsoft.AspNetCore.Mvc.Testing` (`WebApplicationFactory<Program>`), isolated SQLite concurrency & integration tests |

---

## System Architecture

```mermaid
flowchart LR
    UI["React / TypeScript SPA\n(Vite Dev :5173 -> /api proxy)"]
    API["ASP.NET Core Web API\n(:5285 · Cookie Auth + CSRF + RBAC)"]
    INF["EventHorizon.Infrastructure\n(Services & EF Core DbContext)"]
    DB[("SQLite Database\n(WAL Mode · data/eventhorizon.db)")]
    WRK["EventHorizon.Worker\n(BackgroundService Polling Loop)"]
    ENG["DetectionEngine\n(Threshold / SeverityMatch / FieldPattern)"]

    UI -->|"Session Cookie + X-XSRF-TOKEN"| API
    API --> INF
    INF -->|"Persist Events, Rules, Users, Config"| DB

    WRK -->|"1. Sweep Expired Leases & Claim Batch"| DB
    WRK -->|"2. Evaluate Event Against Enabled Rules"| ENG
    ENG -->|"3. Query Sliding Time Window"| DB
    ENG -->|"4. Return RuleMatchResult(s)"| WRK
    WRK -->|"5. Persist SecurityAlert, AlertEvent,\nProcessingAttempt & AlertHistoryEntry"| DB

    API -->|"6. Query Alerts, Correlated Events,\nNotes & Lifecycle History"| DB
    API -->|"7. Investigation Dossier & Triage Updates"| UI
```

See [docs/architecture.md](docs/architecture.md) for detailed component responsibilities and an end-to-end sequence diagram, and [docs/api-reference.md](docs/api-reference.md) for full endpoint documentation.

---

## Event Ingestion & Background Processing Workflow

1. An authenticated `Admin` or `SecurityAnalyst` submits an event via `POST /api/events` (or triggers a scenario via `POST /api/scenarios/{key}/run`).
2. `EventService` validates `Severity`, normalizes/validates `PayloadJson`, reads `DefaultMaxRetries` from `SystemConfig` (falling back to `EventProcessingOptions`), and persists the `EventRecord` as `Pending`.
3. `EventProcessingWorker` polls on the configured `PollIntervalSeconds` interval, reads dynamic runtime settings from `ISystemConfigService`, and invokes `IEventProcessingService.ProcessPendingBatchAsync`.
4. Within each batch:
   - `RecoverExpiredLeasesAsync` sweeps stale `Processing` rows whose `LockedUntil < now`.
   - `ClaimBatchAsync` claims up to `BatchSize` eligible `Pending` or due `Failed` events, setting `ClaimedBy` and `LockedUntil` while relying on rotated `ConcurrencyToken` (`Guid`) checks to resolve competing worker claims safely.
   - Inside a database transaction per event, `DetectionEngine.EvaluateAsync` matches the event against enabled `DetectionRule` policies, updates/creates `SecurityAlert` rows, links `AlertEvent` evidence, writes `AlertHistoryEntry` audit records, logs a `ProcessingAttempt`, and marks the event `Processed`.

---

## Rule-Based Threat Detection & Alert Investigation

### Built-in Seeded Rules (`DefaultDetectionRules`)

On startup, `DetectionRuleSeeder` ensures four baseline rules exist (additional custom rules can be created by `Admin` users):

| Rule Name | Condition Type | Pattern / Threshold | Alert Severity | Cooldown |
| :--- | :--- | :--- | :--- | :--- |
| **Repeated Failed Login Attempts** | `Threshold` | `*login*fail*` grouped by `Actor`: `5` events within `300s` | `High` | `300s` |
| **Account Lockout Detected** | `SeverityMatch` | `*account*lock*` (min severity `Info`) | `High` | `300s` |
| **Privileged Access Change** | `SeverityMatch` | `*privileg*\|*privilege*\|*admin*change*\|*role*elevat*` | `High` | `300s` |
| **Windows Service Stopped** | `SeverityMatch` | `*service*stop*` (min severity `Info`) | `Medium` | `300s` |

### Alert Investigation & Lifecycle

- **Duplicate Suppression**: Open/Acknowledged/Investigating alerts matching the same rule fingerprint (or active within the rule's `CooldownSeconds` window) correlate new triggering events onto the existing alert (`AlertEvent`) and record an `EventsCorrelated` history entry instead of creating duplicate alerts.
- **Investigation Dossier (`GET /api/alerts/{id}/investigation`)**: Aggregates the alert, triggering rule configuration, correlated events (with full JSON payloads and processing attempt traces), actor/target/IP/source attribution, persisted analyst notes, lifecycle history, and recommended next actions.
- **Enforced Status Transitions**: `AlertService` validates transitions across `Open`, `Acknowledged`, `Investigating`, `Resolved`, and `Dismissed` (reopening from `Resolved` clears `ResolvedAt`).

---

## Authentication, Password Hashing & RBAC

- **Password Storage**: Uses ASP.NET Core `PasswordHasher<AppUser>` (`PBKDF2` with salted per-user hashes); plaintext passwords are never stored or returned.
- **Session & Cookie Hardening**:
  - Cookie `EventHorizon.Session` is configured with `HttpOnly = true`, `SameSite = SameSiteMode.Strict`, `ExpireTimeSpan = 8h` sliding expiration, and `CookieSecurePolicy.Always` outside Development (`SameAsRequest` in local HTTP Development).
  - `OnValidatePrincipal` checks the user record on authenticated requests and immediately rejects stale cookies if an account was deactivated or its role changed.
- **CSRF Protection**: Authenticated `POST`, `PUT`, `PATCH`, and `DELETE` requests (except `/api/auth/login`) validate `X-XSRF-TOKEN` against the anti-forgery token via `IAntiforgery`, returning `403 Forbidden` if missing or invalid.
- **Development-Only Account Seeding**: `DevelopmentUserSeeder` only runs when `ASPNETCORE_ENVIRONMENT=Development` and `DemoAuth:Enabled == true`. Outside Development, it logs a warning if enabled in config and refuses to seed demo accounts.

### Role Permissions Matrix

| Capability | `Viewer` | `SecurityAnalyst` | `Admin` |
| :--- | :---: | :---: | :---: |
| View dashboard, events, alerts, investigation dossiers, rules, scenarios | Yes | Yes | Yes |
| Ingest events & retry `Failed` / `DeadLettered` events | No (`403`) | Yes | Yes |
| Execute security scenarios | No (`403`) | Yes | Yes |
| Transition alert statuses & add investigation notes | No (`403`) | Yes | Yes |
| Create, edit, or toggle detection rules | No (`403`) | No (`403`) | Yes |
| Manage users, roles & worker `SystemConfig` | No (`403`) | No (`403`) | Yes |

---

## Reliability Mechanisms

- **Lease Locking & Optimistic Concurrency**: `EventHorizonDbContext` rotates `EventRecord.ConcurrencyToken` (`Guid`) on every save so concurrent workers claiming the same candidate row hit `DbUpdateConcurrencyException` cleanly without double-processing.
- **Retries & Exponential Backoff**: Failures increment `RetryCount` and schedule `NextRetryAt` via `RetryBackoffCalculator`:
  $$\text{delay} = \min\left(3600,\ \text{baseSeconds} \times 2^{\text{clamp}(\text{retryCount} - 1,\ 0,\ 12)}\right)$$
- **Expired Lease Sweep**: Interrupted `Processing` leases (`LockedUntil < now`) are automatically returned to `Pending` if retries remain, or moved to `DeadLettered` if `RetryCount >= MaxRetries`.
- **Dead-Letter Queue & Manual Requeue**: Exhausted events transition to `DeadLettered` and can be requeued from the UI or `POST /api/events/{id}/retry`, resetting `RetryCount` to `0`.

---

## Security Scenario Simulator

| Scenario Key | Category | Events Generated | Target Rule Triggered | Expected Severity |
| :--- | :--- | :---: | :--- | :---: |
| `brute-force-login` | Credential Access | 6 failed logins over 90s | Repeated Failed Login Attempts | `High` |
| `privilege-escalation` | Privilege Escalation | 1 role elevation event | Privileged Access Change | `High` |
| `account-lockout` | Credential Access | 3 failed logins + 1 lockout | Account Lockout Detected | `High` |
| `windows-service-stopped` | Impact / Availability | 1 service stop event | Windows Service Stopped | `Medium` |

Scenarios support optional `Actor`, `Target`, and `IpAddress` overrides and share a generated `CorrelationId` so the UI polls real worker progress (`Pending` → `Processed`) until correlated alerts appear.

---

## Project Structure

```text
EventHorizon/
├── .env.example
├── .gitignore
├── dotnet-tools.json
├── EventHorizon.slnx
├── README.md
├── docs/
│   ├── api-reference.md
│   ├── architecture.md
│   └── screenshots/
├── frontend/
│   ├── index.html
│   ├── package.json
│   ├── vite.config.ts
│   └── src/
│       ├── App.tsx
│       ├── lib/                  # API client (CSRF + 401 handling) & formatters
│       ├── types/                # TypeScript API DTO contracts
│       └── components/
│           ├── drawers/          # Event submit/detail & Rule editor drawers
│           ├── layout/           # AppShell navigation, role status & session bar
│           ├── telemetry/        # EventTimeline component
│           ├── ui/               # Styled UI primitives
│           └── views/            # Login, Overview, Events, Alerts, Investigation, Rules, Processing, Scenarios, Admin
├── src/
│   ├── EventHorizon.Domain/      # Entities & Enums
│   ├── EventHorizon.Application/ # Contracts, Interfaces, Options, DetectionEngine
│   ├── EventHorizon.Infrastructure/
│   │   ├── Persistence/          # DbContext, Configurations, Migrations, Seeders, SQLite WAL interceptor
│   │   └── Services/             # Auth, User, Event, EventProcessing, Alert, Rule, Scenario, SystemConfig, Dashboard
│   ├── EventHorizon.Api/         # Controllers, Cookie/CSRF/RBAC setup, ProblemDetails handler
│   └── EventHorizon.Worker/      # BackgroundService polling host
└── tests/
    └── EventHorizon.UnitTests/   # xUnit unit + WebApplicationFactory SQLite integration tests
```

---

## Prerequisites & Local Setup

### Prerequisites

- [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0)
- [Node.js 20+](https://nodejs.org/) and `npm`

### 1. Restore Dependencies & Local Tools

```bash
dotnet restore EventHorizon.slnx
dotnet tool restore
cd frontend && npm install && cd ..
```

### 2. Configure Local Development Accounts (Optional Demo Seeding)

`src/EventHorizon.Api/appsettings.Development.json` is excluded from Git so local credentials are never committed. Copy the template to create your local development config:

```bash
cp src/EventHorizon.Api/appsettings.Development.example.json src/EventHorizon.Api/appsettings.Development.json
```

Edit `src/EventHorizon.Api/appsettings.Development.json` and replace the `<set-local-dev-...-password>` placeholders with your chosen local passwords (minimum 8 characters if creating users via the API).

> **Note:** `DemoAuth` seeding only runs when `ASPNETCORE_ENVIRONMENT=Development` and `DemoAuth:Enabled` is `true`. Review `.env.example` for optional environment variable overrides (`EVENTHORIZON_DB_PROVIDER`, `EVENTHORIZON_CONNECTION_STRING`, `VITE_API_BASE_URL`).

---

## Database Configuration & Initialization

By default, both `EventHorizon.Api` and `EventHorizon.Worker` use SQLite at `data/eventhorizon.db` (`Database:Provider = "Sqlite"`, `ConnectionStrings:DefaultConnection = "Data Source=data/eventhorizon.db"`), resolved relative to the solution root (`EventHorizon.slnx`) by `DatabaseConfigurationHelper`.

Apply EF Core migrations before starting the services for the first time:

```bash
dotnet tool run dotnet-ef database update --project src/EventHorizon.Infrastructure --startup-project src/EventHorizon.Api
```

*(You can switch providers using `EVENTHORIZON_DB_PROVIDER=SqlServer` and `EVENTHORIZON_CONNECTION_STRING` with SQL Server migrations if needed.)*

---

## Running the Application Locally

Run each component in its own terminal from the repository root:

1. **Start the ASP.NET Core Web API** (`http://localhost:5285`, Development environment):

   ```bash
   dotnet run --project src/EventHorizon.Api --launch-profile http
   ```

2. **Start the .NET Worker Service**:

   ```bash
   dotnet run --project src/EventHorizon.Worker
   ```

3. **Start the React Frontend** (`http://localhost:5173`, proxies `/api` to `http://localhost:5285`):

   ```bash
   cd frontend
   npm run dev -- --host localhost
   ```

Open **http://localhost:5173** in your browser.

---

## Demo Walkthrough

1. **Sign In**: Log in at `/login` using one of the local development accounts you configured in `appsettings.Development.json` (for example, `admin` or `analyst`).
2. **Inspect Operational Posture**: Review the **Overview** view showing ingested counts, pipeline distribution, alert lifecycle breakdown, active alert severity bars, recent processing attempts, and recent investigation activity.
3. **Run a Scenario**: Navigate to **Scenario Simulator**, customize optional overrides or leave defaults, and click **Run Scenario** on *Brute-Force Login Attempt* or *Privilege Escalation*. Watch the live execution panel transition events from `Pending` to `Processed` and generate an alert.
4. **Investigate an Incident**: Click **Investigate** on the generated alert (or open **Security Alerts**) to launch the **Alert Investigation Workspace**. Expand correlated event JSON payloads and processing attempt durations, submit an analyst investigation note, and transition the alert (`Open` → `Investigating` → `Resolved`) with resolution notes.
5. **Verify Governance & Live Tuning (Admin)**: Sign in as an `Admin` to manage operator accounts/roles and adjust worker `BatchSize` or `PollIntervalSeconds` in **Administration**, or create/toggle detection rules in **Detection Rules**.

---

## Screenshots & Demo Media

Add captured screenshots or recordings under `docs/screenshots/` and replace the placeholders below:

| View | Preview |
| :--- | :--- |
| **Operational Overview** | `![Overview Dashboard Placeholder](docs/screenshots/overview.png)` *(Placeholder — screenshot pending capture)* |
| **Security Scenario Simulator** | `![Scenario Simulator Placeholder](docs/screenshots/scenarios.png)` *(Placeholder — screenshot pending capture)* |
| **Alert Investigation Workspace** | `![Investigation Workspace Placeholder](docs/screenshots/investigation.png)` *(Placeholder — screenshot pending capture)* |
| **Administration & Governance** | `![Admin Console Placeholder](docs/screenshots/admin.png)` *(Placeholder — screenshot pending capture)* |

---

## Testing & Verification

### Automated .NET Test Suite

Run all unit and `WebApplicationFactory` SQLite integration tests:

```bash
dotnet test tests/EventHorizon.UnitTests/EventHorizon.UnitTests.csproj
```

**Verified Baseline (`EventHorizon.UnitTests`)**: **32 passed, 0 failed, 0 skipped** across:
- `DetectionEngineTests` (threshold windowing, single-event rules, disabled rules, cooldowns)
- `RetryBackoffCalculatorTests` (exponential backoff calculation and max cap)
- `SqliteEventProcessingTests` (end-to-end SQLite ingestion, alert correlation, expired lease recovery)
- `WorkerReliabilityAndDetectionTests` (multi-user windowing, retry exhaustion, dead-lettering, crash lease recovery, 4-writer + 4-worker SQLite WAL high-contention concurrency)
- `ApiEdgeCaseTests` (payload JSON validation, status transition rules, duplicate rule `409`, filtering & pagination)
- `AuthAndRbacTests` (`HttpOnly` + `SameSite=Strict` + `Secure` Production cookies, CSRF `403` enforcement, principal invalidation on role change/deactivation, Production demo-seeding guard, full RBAC matrix)
- `ScenarioAndInvestigationTests` (all 4 scenarios processed end-to-end, investigation notes & lifecycle history persistence, invalid config `400` rejection and live config updates during active batch processing)

### Frontend Type Check & Production Build

```bash
cd frontend
npm run build
```

Verified `tsc -b && vite build` succeeds cleanly with zero TypeScript errors.

---

## Future Enhancements

- **PostgreSQL / Multi-Node Support**: Replace single-file SQLite WAL locking with PostgreSQL (`FOR UPDATE SKIP LOCKED`) or SQL Server (`UPDLOCK, READPAST`) for horizontally scaled worker fleets.
- **External Alert Dispatching**: Webhook, Slack, Microsoft Teams, or PagerDuty notification sinks triggered when `High`/`Critical` alerts open.
- **OpenTelemetry & Structured Tracing**: Distributed trace propagation across API ingestion, worker claim batches, and rule evaluations.
- **Rule Simulation / Backtesting**: Test proposed detection rule changes against historical `Events` before enabling them live.
- **Real-Time Push Updates**: SignalR or Server-Sent Events (SSE) for instant UI updates without polling.
