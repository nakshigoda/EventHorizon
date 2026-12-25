using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using EventHorizon.Application.Contracts.Alerts;
using EventHorizon.Application.Contracts.Common;
using EventHorizon.Application.Contracts.Events;
using EventHorizon.Application.Contracts.Rules;
using EventHorizon.Domain.Entities;
using EventHorizon.Domain.Enums;
using EventHorizon.Infrastructure.Persistence;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace EventHorizon.UnitTests;

public sealed class ApiEdgeCaseTests
{
    private static readonly JsonSerializerOptions ApiJsonOptions = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() }
    };
    private sealed class IsolatedApiFactory : WebApplicationFactory<Program>, IDisposable
    {
        public string DbPath { get; } = Path.Combine(
            Path.GetTempPath(),
            $"eventhorizon-qa-api-{Guid.NewGuid():N}.db");

        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            builder.UseEnvironment("Development");
            builder.ConfigureAppConfiguration((_, config) =>
            {
                config.AddInMemoryCollection(new Dictionary<string, string?>
                {
                    ["Database:Provider"] = "Sqlite",
                    ["ConnectionStrings:DefaultConnection"] = $"Data Source={DbPath}",
                    ["DemoAuth:Enabled"] = "true",
                    ["DemoAuth:Users:0:Username"] = "admin",
                    ["DemoAuth:Users:0:DisplayName"] = "Test Admin",
                    ["DemoAuth:Users:0:Password"] = "EventHorizon#Admin2026!",
                    ["DemoAuth:Users:0:Role"] = "Admin"
                });
            });
        }

        public async Task EnsureInitializedAsync()
        {
            using var scope = Services.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<EventHorizonDbContext>();
            await db.Database.MigrateAsync();
            var seeder = scope.ServiceProvider.GetRequiredService<IDetectionRuleSeeder>();
            await seeder.EnsureDefaultRulesAsync();
            var userSeeder = scope.ServiceProvider.GetRequiredService<IDevelopmentUserSeeder>();
            await userSeeder.SeedDevelopmentUsersAsync();
        }

        public async Task<HttpClient> CreateAuthenticatedClientAsync(
            string username = "admin",
            string password = "EventHorizon#Admin2026!")
        {
            var client = CreateClient();
            var loginRes = await client.PostAsJsonAsync("/api/auth/login", new { username, password });
            loginRes.EnsureSuccessStatusCode();
            var xsrf = ExtractCookieValue(loginRes, "XSRF-TOKEN");
            if (!string.IsNullOrEmpty(xsrf))
            {
                client.DefaultRequestHeaders.Add("X-XSRF-TOKEN", xsrf);
            }
            return client;
        }

        public static string? ExtractCookieValue(HttpResponseMessage response, string cookieName)
        {
            if (!response.Headers.TryGetValues("Set-Cookie", out var headers))
                return null;

            var prefix = $"{cookieName}=";
            foreach (var header in headers)
            {
                if (header.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
                {
                    var end = header.IndexOf(';');
                    var raw = end > 0 ? header[prefix.Length..end] : header[prefix.Length..];
                    return Uri.UnescapeDataString(raw);
                }
            }
            return null;
        }

        public new void Dispose()
        {
            base.Dispose();
            TryDelete(DbPath);
            TryDelete($"{DbPath}-wal");
            TryDelete($"{DbPath}-shm");
        }

        private static void TryDelete(string path)
        {
            try
            {
                if (File.Exists(path)) File.Delete(path);
            }
            catch
            {
                // Ignore transient file lock during cleanup
            }
        }
    }

    [Fact]
    public async Task IngestEvent_MissingRequiredAndWhitespaceFields_ReturnsBadRequest()
    {
        using var factory = new IsolatedApiFactory();
        await factory.EnsureInitializedAsync();
        using var client = await factory.CreateAuthenticatedClientAsync();

        // Missing both required fields
        var r1 = await client.PostAsync("/api/events", new StringContent("{}", Encoding.UTF8, "application/json"));
        Assert.Equal(HttpStatusCode.BadRequest, r1.StatusCode);

        // Whitespace EventType
        var r2 = await client.PostAsJsonAsync("/api/events", new { eventType = "   ", source = "agent-1" });
        Assert.Equal(HttpStatusCode.BadRequest, r2.StatusCode);

        // Empty Source
        var r3 = await client.PostAsJsonAsync("/api/events", new { eventType = "auth.login", source = "" });
        Assert.Equal(HttpStatusCode.BadRequest, r3.StatusCode);
    }

    [Fact]
    public async Task IngestEvent_InvalidSeverityAndMalformedJsonAndOversizedFields_ReturnsBadRequest()
    {
        using var factory = new IsolatedApiFactory();
        await factory.EnsureInitializedAsync();
        using var client = await factory.CreateAuthenticatedClientAsync();

        // Invalid severity string
        var badSeverityStr = await client.PostAsync(
            "/api/events",
            new StringContent("""{"eventType":"auth.login","source":"s1","severity":"UltraCritical"}""", Encoding.UTF8, "application/json"));
        Assert.Equal(HttpStatusCode.BadRequest, badSeverityStr.StatusCode);

        // Invalid out-of-range severity integer
        var badSeverityInt = await client.PostAsync(
            "/api/events",
            new StringContent("""{"eventType":"auth.login","source":"s1","severity":999}""", Encoding.UTF8, "application/json"));
        Assert.Equal(HttpStatusCode.BadRequest, badSeverityInt.StatusCode);

        // Malformed PayloadJson
        var badJson = await client.PostAsJsonAsync("/api/events", new
        {
            eventType = "auth.login",
            source = "s1",
            payloadJson = "{not-valid-json"
        });
        Assert.Equal(HttpStatusCode.BadRequest, badJson.StatusCode);

        // Oversized EventType (> 128 chars)
        var longType = await client.PostAsJsonAsync("/api/events", new
        {
            eventType = new string('x', 129),
            source = "s1"
        });
        Assert.Equal(HttpStatusCode.BadRequest, longType.StatusCode);

        // Oversized IpAddress (> 64 chars)
        var longIp = await client.PostAsJsonAsync("/api/events", new
        {
            eventType = "auth.login",
            source = "s1",
            ipAddress = new string('1', 65)
        });
        Assert.Equal(HttpStatusCode.BadRequest, longIp.StatusCode);
    }

    [Fact]
    public async Task IngestEvent_OptionalFieldsOmittedAndDuplicates_PersistsWithDefaults()
    {
        using var factory = new IsolatedApiFactory();
        await factory.EnsureInitializedAsync();
        using var client = await factory.CreateAuthenticatedClientAsync();

        var r1 = await client.PostAsJsonAsync("/api/events", new
        {
            eventType = "custom.unmatched.event",
            source = "edge-sensor"
        });
        var r2 = await client.PostAsJsonAsync("/api/events", new
        {
            eventType = "custom.unmatched.event",
            source = "edge-sensor"
        });

        Assert.Equal(HttpStatusCode.Accepted, r1.StatusCode);
        Assert.Equal(HttpStatusCode.Accepted, r2.StatusCode);

        var body1 = await r1.Content.ReadFromJsonAsync<IngestEventResponse>(ApiJsonOptions);
        var body2 = await r2.Content.ReadFromJsonAsync<IngestEventResponse>(ApiJsonOptions);
        Assert.NotNull(body1);
        Assert.NotNull(body2);
        Assert.NotEqual(body1.Id, body2.Id);
        Assert.Equal(ProcessingStatus.Pending, body1.ProcessingStatus);

        var detail = await client.GetFromJsonAsync<EventDetailDto>($"/api/events/{body1.Id}", ApiJsonOptions);
        Assert.NotNull(detail);
        Assert.Equal(EventSeverity.Info, detail.Severity);
        Assert.Equal("{}", detail.PayloadJson);
        Assert.Null(detail.Actor);
    }

    [Fact]
    public async Task ManualRetry_RejectsPendingAndMissing_AllowsFailedAndDeadLettered()
    {
        using var factory = new IsolatedApiFactory();
        await factory.EnsureInitializedAsync();
        using var client = await factory.CreateAuthenticatedClientAsync();

        var ingest = await client.PostAsJsonAsync("/api/events", new
        {
            eventType = "custom.event",
            source = "agent-1"
        });
        var created = await ingest.Content.ReadFromJsonAsync<IngestEventResponse>(ApiJsonOptions);
        Assert.NotNull(created);

        // Pending event cannot be manually retried -> 409 Conflict
        var pendingRetry = await client.PostAsync($"/api/events/{created.Id}/retry", null);
        Assert.Equal(HttpStatusCode.Conflict, pendingRetry.StatusCode);

        // Non-existent ID -> 404 NotFound
        var missingRetry = await client.PostAsync($"/api/events/{Guid.NewGuid()}/retry", null);
        Assert.Equal(HttpStatusCode.NotFound, missingRetry.StatusCode);

        // Force DeadLettered state in DB, then retry via API
        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<EventHorizonDbContext>();
            var ev = await db.Events.SingleAsync(e => e.Id == created.Id);
            ev.ProcessingStatus = ProcessingStatus.DeadLettered;
            ev.RetryCount = 3;
            ev.LastError = "Simulated failure";
            await db.SaveChangesAsync();
        }

        var dlqRetry = await client.PostAsync($"/api/events/{created.Id}/retry", null);
        Assert.Equal(HttpStatusCode.Accepted, dlqRetry.StatusCode);

        var reloaded = await client.GetFromJsonAsync<EventDetailDto>($"/api/events/{created.Id}", ApiJsonOptions);
        Assert.NotNull(reloaded);
        Assert.Equal(ProcessingStatus.Pending, reloaded.ProcessingStatus);
        Assert.Equal(0, reloaded.RetryCount);
        Assert.Null(reloaded.LastError);
    }

    [Fact]
    public async Task AlertLifecycleApi_EnforcesValidTransitionsReopeningAndValidation()
    {
        using var factory = new IsolatedApiFactory();
        await factory.EnsureInitializedAsync();
        using var client = await factory.CreateAuthenticatedClientAsync();

        Guid alertId;
        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<EventHorizonDbContext>();
            var rule = await db.DetectionRules.FirstAsync();
            var alert = new SecurityAlert
            {
                Title = "QA Alert",
                Description = "QA lifecycle test",
                Severity = AlertSeverity.High,
                Status = AlertStatus.Open,
                RuleId = rule.Id,
                OccurredAt = DateTimeOffset.UtcNow,
                CreatedAt = DateTimeOffset.UtcNow
            };
            db.SecurityAlerts.Add(alert);
            await db.SaveChangesAsync();
            alertId = alert.Id;
        }

        // Open -> Acknowledged (200)
        var ack = await client.PatchAsJsonAsync($"/api/alerts/{alertId}/status", new
        {
            status = "Acknowledged",
            resolutionNotes = "Triaging incident"
        });
        Assert.Equal(HttpStatusCode.OK, ack.StatusCode);
        var ackDto = await ack.Content.ReadFromJsonAsync<AlertDetailDto>(ApiJsonOptions);
        Assert.NotNull(ackDto);
        Assert.NotNull(ackDto.AcknowledgedAt);
        Assert.Null(ackDto.ResolvedAt);

        // Acknowledged -> Resolved (200)
        var resolve = await client.PatchAsJsonAsync($"/api/alerts/{alertId}/status", new
        {
            status = "Resolved",
            resolutionNotes = "Blocked IP"
        });
        Assert.Equal(HttpStatusCode.OK, resolve.StatusCode);
        var resolvedDto = await resolve.Content.ReadFromJsonAsync<AlertDetailDto>(ApiJsonOptions);
        Assert.NotNull(resolvedDto?.ResolvedAt);

        // Invalid: Resolved -> Dismissed (409)
        var invalid = await client.PatchAsJsonAsync($"/api/alerts/{alertId}/status", new
        {
            status = "Dismissed"
        });
        Assert.Equal(HttpStatusCode.Conflict, invalid.StatusCode);

        // Invalid: ResolutionNotes > 2000 chars (should return 400 BadRequest)
        var tooLongNotes = await client.PatchAsJsonAsync($"/api/alerts/{alertId}/status", new
        {
            status = "Resolved",
            resolutionNotes = new string('a', 2001)
        });
        Assert.Equal(HttpStatusCode.BadRequest, tooLongNotes.StatusCode);

        // Valid reopen: Resolved -> Open clears ResolvedAt
        var reopen = await client.PatchAsJsonAsync($"/api/alerts/{alertId}/status", new
        {
            status = "Open",
            resolutionNotes = "Reopened for review"
        });
        Assert.Equal(HttpStatusCode.OK, reopen.StatusCode);
        var reopenedDto = await reopen.Content.ReadFromJsonAsync<AlertDetailDto>(ApiJsonOptions);
        Assert.NotNull(reopenedDto);
        Assert.Null(reopenedDto.ResolvedAt);
    }

    [Fact]
    public async Task RulesApi_ValidatesConfigHandlesDuplicatesAndPersistsAcrossRestart()
    {
        using var factory1 = new IsolatedApiFactory();
        await factory1.EnsureInitializedAsync();
        using var client1 = await factory1.CreateAuthenticatedClientAsync();

        // Invalid Threshold rule missing GroupByField -> 400
        var missingGroup = await client1.PostAsJsonAsync("/api/rules", new
        {
            name = "Invalid Threshold",
            description = "Missing groupBy",
            conditionType = "Threshold",
            eventTypePattern = "auth.*",
            thresholdCount = 3,
            windowSeconds = 60,
            resultingSeverity = "High"
        });
        Assert.Equal(HttpStatusCode.BadRequest, missingGroup.StatusCode);

        // Invalid ThresholdCount = 0 -> 400
        var zeroThreshold = await client1.PostAsJsonAsync("/api/rules", new
        {
            name = "Zero Threshold",
            description = "Bad count",
            conditionType = "Threshold",
            eventTypePattern = "auth.*",
            groupByField = "Actor",
            thresholdCount = 0,
            windowSeconds = 60,
            resultingSeverity = "High"
        });
        Assert.Equal(HttpStatusCode.BadRequest, zeroThreshold.StatusCode);

        // Duplicate built-in rule name (exact and case-variant) -> 409 Conflict
        var dupExact = await client1.PostAsJsonAsync("/api/rules", new
        {
            name = "Account Lockout Detected",
            description = "Duplicate",
            conditionType = "SeverityMatch",
            eventTypePattern = "*lock*",
            minimumSeverity = "Info",
            thresholdCount = 1,
            windowSeconds = 60,
            resultingSeverity = "High"
        });
        Assert.Equal(HttpStatusCode.Conflict, dupExact.StatusCode);

        var dupCase = await client1.PostAsJsonAsync("/api/rules", new
        {
            name = "account lockout detected",
            description = "Case-variant duplicate",
            conditionType = "SeverityMatch",
            eventTypePattern = "*lock*",
            minimumSeverity = "Info",
            thresholdCount = 1,
            windowSeconds = 60,
            resultingSeverity = "High"
        });
        Assert.Equal(HttpStatusCode.Conflict, dupCase.StatusCode);

        // Create valid custom rule
        var createRes = await client1.PostAsJsonAsync("/api/rules", new
        {
            name = "QA Custom Rule",
            description = "Detects custom IP burst",
            conditionType = "Threshold",
            eventTypePattern = "api.auth.failed",
            groupByField = "IpAddress",
            thresholdCount = 4,
            windowSeconds = 120,
            resultingSeverity = "Critical",
            cooldownSeconds = 60,
            isEnabled = true
        });
        Assert.Equal(HttpStatusCode.Created, createRes.StatusCode);
        var createdRule = await createRes.Content.ReadFromJsonAsync<DetectionRuleDto>(ApiJsonOptions);
        Assert.NotNull(createdRule);

        // Restart API against same DB file and verify persistence
        var dbPath = factory1.DbPath;
        using var factory2 = new WebApplicationFactory<Program>().WithWebHostBuilder(b =>
        {
            b.UseEnvironment("Development");
            b.ConfigureAppConfiguration((_, config) =>
            {
                config.AddInMemoryCollection(new Dictionary<string, string?>
                {
                    ["Database:Provider"] = "Sqlite",
                    ["ConnectionStrings:DefaultConnection"] = $"Data Source={dbPath}"
                });
            });
        });

        using var client2 = factory2.CreateClient();
        var loginRes2 = await client2.PostAsJsonAsync("/api/auth/login", new
        {
            username = "admin",
            password = "EventHorizon#Admin2026!"
        });
        loginRes2.EnsureSuccessStatusCode();
        var xsrf2 = IsolatedApiFactory.ExtractCookieValue(loginRes2, "XSRF-TOKEN");
        if (!string.IsNullOrEmpty(xsrf2))
        {
            client2.DefaultRequestHeaders.Add("X-XSRF-TOKEN", xsrf2);
        }
        var fetched = await client2.GetFromJsonAsync<DetectionRuleDto>($"/api/rules/{createdRule.Id}", ApiJsonOptions);
        Assert.NotNull(fetched);
        Assert.Equal("QA Custom Rule", fetched.Name);
        Assert.Equal(AlertSeverity.Critical, fetched.ResultingSeverity);
    }

    [Fact]
    public async Task FrontendBackedEndpoints_FilteringPaginationRuleEditToggleAndDashboard_ReturnExpectedContracts()
    {
        using var factory = new IsolatedApiFactory();
        await factory.EnsureInitializedAsync();
        using var client = await factory.CreateAuthenticatedClientAsync();

        // Ingest 3 events with varied severities/sources
        await client.PostAsJsonAsync("/api/events", new { eventType = "auth.login.failed", source = "idp-a", severity = "Low", actor = "u1" });
        await client.PostAsJsonAsync("/api/events", new { eventType = "windows.service.stopped", source = "win-b", severity = "Medium", target = "Spooler" });
        await client.PostAsJsonAsync("/api/events", new { eventType = "auth.account.locked", source = "idp-a", severity = "High", actor = "u1" });

        // Filter by source & pagination
        var filteredEvents = await client.GetFromJsonAsync<PagedResult<EventSummaryDto>>(
            "/api/events?source=idp-a&page=1&pageSize=1",
            ApiJsonOptions);
        Assert.NotNull(filteredEvents);
        Assert.Equal(2, filteredEvents.TotalCount);
        Assert.Equal(2, filteredEvents.TotalPages);
        Assert.Single(filteredEvents.Items);

        // Toggle & edit a rule via PATCH /api/rules/{id}
        var rules = await client.GetFromJsonAsync<List<DetectionRuleDto>>("/api/rules", ApiJsonOptions);
        Assert.NotNull(rules);
        var targetRule = rules.First(r => r.Name == "Windows Service Stopped");

        var patchRes = await client.PatchAsJsonAsync($"/api/rules/{targetRule.Id}", new
        {
            isEnabled = false,
            cooldownSeconds = 120
        });
        Assert.Equal(HttpStatusCode.OK, patchRes.StatusCode);
        var patchedRule = await patchRes.Content.ReadFromJsonAsync<DetectionRuleDto>(ApiJsonOptions);
        Assert.NotNull(patchedRule);
        Assert.False(patchedRule.IsEnabled);
        Assert.Equal(120, patchedRule.CooldownSeconds);

        // Verify dashboard endpoints
        var status = await client.GetFromJsonAsync<EventHorizon.Application.Contracts.Dashboard.SystemStatusDto>("/api/dashboard/status", ApiJsonOptions);
        var overview = await client.GetFromJsonAsync<EventHorizon.Application.Contracts.Dashboard.DashboardOverviewDto>("/api/dashboard/overview", ApiJsonOptions);
        var health = await client.GetFromJsonAsync<EventHorizon.Application.Contracts.Dashboard.ProcessingHealthDto>("/api/dashboard/processing-health", ApiJsonOptions);

        Assert.NotNull(status);
        Assert.True(status.DatabaseConnected);
        Assert.Contains("Sqlite", status.DatabaseProvider);

        Assert.NotNull(overview);
        Assert.Equal(3, overview.TotalEvents);
        Assert.Equal(3, overview.PendingEvents);
        Assert.Equal(3, overview.EnabledRules);

        Assert.NotNull(health);
        Assert.Equal(3, health.PendingCount);
    }
}
