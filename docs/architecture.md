# EventHorizon Architecture

EventHorizon follows a layered Clean Architecture split across four .NET projects (`Domain`, `Application`, `Infrastructure`, `Api`), a dedicated `.NET` background worker (`EventHorizon.Worker`), and a React/TypeScript SPA (`frontend/`). Both the Web API and the Worker Service share the same SQLite database (`data/eventhorizon.db`) via Entity Framework Core in WAL mode.

## System Component & Flow Diagram

```mermaid
flowchart LR
    UI["React / TypeScript SPA\n(Vite Dev :5173 -> /api proxy)"]
    API["ASP.NET Core Web API\n(:5285 · Cookie Auth + CSRF + RBAC)"]
    INF["EventHorizon.Infrastructure\n(Services & EF Core DbContext)"]
    DB[("SQLite Database\n(WAL Mode · data/eventhorizon.db)")]
    WRK["EventHorizon.Worker\n(BackgroundService Polling Loop)"]
    ENG["DetectionEngine\n(Threshold / SeverityMatch / FieldPattern)"]

    UI -->|"HTTPS/HTTP + Session Cookie + X-XSRF-TOKEN"| API
    API --> INF
    INF -->|"Persist Events, Rules, Users, Config"| DB

    WRK -->|"1. Sweep Expired Leases & Claim Batch"| DB
    WRK -->|"2. Evaluate Event Against Enabled Rules"| ENG
    ENG -->|"3. Query Sliding Time Window"| DB
    ENG -->|"4. Return RuleMatchResult(s)"| WRK
    WRK -->|"5. Persist SecurityAlert, AlertEvent,\nProcessingAttempt & AlertHistoryEntry"| DB

    API -->|"6. Query Alerts, Correlated Events,\nNotes & Lifecycle History"| DB
    API -->|"7. Alert Investigation & Triage Updates"| UI
```

## End-to-End Ingestion, Processing, and Investigation Sequence

```mermaid
sequenceDiagram
    actor Analyst as Operator (Analyst / Admin)
    participant UI as React Console
    participant API as ASP.NET Core API
    participant DB as SQLite (EF Core)
    participant Worker as Worker Service
    participant Engine as DetectionEngine

    Analyst->>UI: Run Scenario or Submit Event
    UI->>API: POST /api/scenarios/{key}/run or POST /api/events (+ X-XSRF-TOKEN)
    API->>DB: Insert EventRecord (Status=Pending, ConcurrencyToken=Guid)
    API-->>UI: 202 Accepted (CorrelationId / EventId)

    loop Poll every PollIntervalSeconds
        Worker->>DB: Sweep Expired Leases (LockedUntil < Now)
        Worker->>DB: Claim Pending/Due Failed Events (Set ClaimedBy, LockedUntil, Rotate ConcurrencyToken)
        Worker->>Engine: EvaluateAsync(event, enabledRules, contextProvider)
        Engine->>DB: Query sliding-window matches (if Threshold rule)
        Engine-->>Worker: RuleMatchResult(s)
        alt Match found
            Worker->>DB: Upsert SecurityAlert (cooldown check) + AlertEvent + AlertHistoryEntry (Created / EventsCorrelated)
        end
        Worker->>DB: Mark Event Processed + Insert ProcessingAttempt (Succeeded)
    end

    Analyst->>UI: Open Alert Investigation Workspace
    UI->>API: GET /api/alerts/{id}/investigation
    API->>DB: Load SecurityAlert, DetectionRule, Correlated Events, Notes & History
    API-->>UI: AlertInvestigationDto
    Analyst->>UI: Add Investigation Note & Transition Status -> Resolved
    UI->>API: POST /api/alerts/{id}/notes & PATCH /api/alerts/{id}/status
    API->>DB: Persist AlertInvestigationNote, Update Status/ResolvedAt, Append AlertHistoryEntry
```

## Layer & Component Responsibilities

| Layer / Project | Responsibilities |
| :--- | :--- |
| `EventHorizon.Domain` | Core entities (`EventRecord`, `ProcessingAttempt`, `DetectionRule`, `SecurityAlert`, `AlertEvent`, `AlertInvestigationNote`, `AlertHistoryEntry`, `AppUser`, `SystemConfig`) and enums (`EventSeverity`, `ProcessingStatus`, `AttemptOutcome`, `RuleConditionType`, `AlertSeverity`, `AlertStatus`, `UserRole`). Zero external dependencies. |
| `EventHorizon.Application` | Contracts (DTOs), service interfaces, `EventProcessingOptions` / `DemoSeedOptions`, domain exceptions (`RequestValidationException`, `ConflictException`), pure `DetectionEngine`, `DefaultDetectionRules`, and `RetryBackoffCalculator`. |
| `EventHorizon.Infrastructure` | `EventHorizonDbContext`, EF Core entity configurations and SQLite migrations, `SqliteWalConnectionInterceptor`, `DatabaseConfigurationHelper`, `DetectionRuleSeeder`, `DevelopmentUserSeeder`, and all concrete service implementations (`EventService`, `EventProcessingService`, `AlertService`, `RuleService`, `ScenarioService`, `AuthService`, `UserService`, `SystemConfigService`, `DashboardService`). |
| `EventHorizon.Api` | ASP.NET Core Web API controllers, cookie authentication (`EventHorizon.Session`), `OnValidatePrincipal` user/role validation, anti-forgery CSRF middleware (`X-XSRF-TOKEN`), named RBAC authorization policies, `DomainExceptionHandler` (`ProblemDetails`), OpenAPI (Development only), and CORS policy. |
| `EventHorizon.Worker` | Standalone `.NET` `BackgroundService` (`EventProcessingWorker`) that ensures default detection rules exist, reads live worker parameters from `SystemConfigService`, recovers expired leases, claims event batches, executes rule evaluation, and records processing attempts and alerts. |
| `frontend/` | React 19 + TypeScript + Vite SPA styled in the Midnight Plum theme (`Newsreader`, `IBM Plex Sans`, `IBM Plex Mono`). Enforces authenticated routing, attaches CSRF tokens to mutating requests, and adapts UI controls to the signed-in operator's `UserRole`. |

## Reliability & Concurrency Design

1. **Lease-Based Claiming with Optimistic Concurrency**:
   - SQLite lacks SQL Server's native `rowversion` column, so `EventHorizonDbContext` rotates a `Guid ConcurrencyToken` property configured with `.IsConcurrencyToken()` on `EventRecord` during `SaveChanges` / `SaveChangesAsync`.
   - `EventProcessingService.ClaimBatchAsync` sets `ProcessingStatus = Processing`, `ClaimedBy = workerInstance`, and `LockedUntil = now + LeaseDurationSeconds`, saving candidate claims individually and catching `DbUpdateConcurrencyException` if another worker claimed or requeued the row first.
2. **Expired Lease Recovery**:
   - Before claiming a new batch, `RecoverExpiredLeasesAsync` sweeps rows still marked `Processing` whose `LockedUntil < now`:
     - Events with `RetryCount < MaxRetries` are reset to `Pending` with `NextRetryAt = now` and `ConcurrencyToken` rotated.
     - Events with `RetryCount >= MaxRetries` are transitioned to `DeadLettered`.
3. **Retries, Exponential Backoff & Dead-Letter Queue**:
   - On processing exception, `RecordFailureAsync` rolls back the active transaction, increments `RetryCount`, and either marks the event `Failed` with `NextRetryAt` calculated by `RetryBackoffCalculator.ComputeNextRetryAt` (`min(3600, baseSeconds * 2^clamp(retryCount - 1, 0, 12))`) or moves it to `DeadLettered` once `RetryCount >= MaxRetries`.
   - Failed or `DeadLettered` events can be manually requeued (`POST /api/events/{id}/retry`), resetting `RetryCount = 0` and clearing `LastError` / `NextRetryAt`.
4. **SQLite WAL Mode**:
   - `SqliteWalConnectionInterceptor` configures `PRAGMA journal_mode = WAL; PRAGMA synchronous = NORMAL; PRAGMA busy_timeout = 5000;` on every opened SQLite connection to support concurrent reads and writes between the API and Worker processes.
