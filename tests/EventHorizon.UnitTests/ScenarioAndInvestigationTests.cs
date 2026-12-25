using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using EventHorizon.Application.Contracts.Alerts;
using EventHorizon.Application.Contracts.Dashboard;
using EventHorizon.Application.Contracts.Events;
using EventHorizon.Application.Contracts.Scenarios;
using EventHorizon.Application.Contracts.System;
using EventHorizon.Application.Exceptions;
using EventHorizon.Application.Interfaces;
using EventHorizon.Domain.Enums;
using EventHorizon.Infrastructure.Persistence;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace EventHorizon.UnitTests;

public sealed class ScenarioAndInvestigationTests
{
    private static readonly JsonSerializerOptions ApiJsonOptions = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() }
    };

    private sealed class IsolatedScenarioFactory : WebApplicationFactory<Program>, IDisposable
    {
        private readonly string _dbPath = Path.Combine(
            Path.GetTempPath(),
            $"eventhorizon-scenario-{Guid.NewGuid():N}.db");

        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            builder.UseEnvironment("Development");
            builder.ConfigureAppConfiguration((_, config) =>
            {
                config.AddInMemoryCollection(new Dictionary<string, string?>
                {
                    ["Database:Provider"] = "Sqlite",
                    ["ConnectionStrings:DefaultConnection"] = $"Data Source={_dbPath}",
                    ["DemoAuth:Enabled"] = "true",
                    ["DemoAuth:Users:0:Username"] = "admin",
                    ["DemoAuth:Users:0:DisplayName"] = "Test Admin",
                    ["DemoAuth:Users:0:Password"] = "EventHorizon#Admin2026!",
                    ["DemoAuth:Users:0:Role"] = "Admin",
                    ["DemoAuth:Users:1:Username"] = "analyst",
                    ["DemoAuth:Users:1:DisplayName"] = "Test Analyst",
                    ["DemoAuth:Users:1:Password"] = "EventHorizon#Analyst2026!",
                    ["DemoAuth:Users:1:Role"] = "SecurityAnalyst"
                });
            });
        }

        public async Task EnsureInitializedAsync()
        {
            using var scope = Services.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<EventHorizonDbContext>();
            await db.Database.MigrateAsync();
            var ruleSeeder = scope.ServiceProvider.GetRequiredService<IDetectionRuleSeeder>();
            await ruleSeeder.EnsureDefaultRulesAsync();
            var userSeeder = scope.ServiceProvider.GetRequiredService<IDevelopmentUserSeeder>();
            await userSeeder.SeedDevelopmentUsersAsync();
        }

        public async Task<HttpClient> CreateClientForUserAsync(string username, string password)
        {
            var client = CreateClient();
            var res = await client.PostAsJsonAsync("/api/auth/login", new { username, password });
            res.EnsureSuccessStatusCode();
            if (res.Headers.TryGetValues("Set-Cookie", out var headers))
            {
                const string prefix = "XSRF-TOKEN=";
                foreach (var header in headers)
                {
                    if (header.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
                    {
                        var end = header.IndexOf(';');
                        var raw = end > 0 ? header[prefix.Length..end] : header[prefix.Length..];
                        client.DefaultRequestHeaders.Add("X-XSRF-TOKEN", Uri.UnescapeDataString(raw));
                        break;
                    }
                }
            }
            return client;
        }

        public Task<HttpClient> CreateAnalystClientAsync() =>
            CreateClientForUserAsync("analyst", "EventHorizon#Analyst2026!");

        public Task<HttpClient> CreateAdminClientAsync() =>
            CreateClientForUserAsync("admin", "EventHorizon#Admin2026!");

        public async Task DrainWorkerQueueAsync()
        {
            using var scope = Services.CreateScope();
            var processor = scope.ServiceProvider.GetRequiredService<IEventProcessingService>();
            while (await processor.ProcessPendingBatchAsync("test-worker") > 0)
            {
            }
        }

        public new void Dispose()
        {
            base.Dispose();
            TryDelete(_dbPath);
            TryDelete($"{_dbPath}-wal");
            TryDelete($"{_dbPath}-shm");
        }

        private static void TryDelete(string path)
        {
            try { if (File.Exists(path)) File.Delete(path); } catch { }
        }
    }

    [Theory]
    [InlineData("brute-force-login", 6, "Repeated Failed Login Attempts", AlertSeverity.High)]
    [InlineData("privilege-escalation", 1, "Privileged Access Change", AlertSeverity.High)]
    [InlineData("account-lockout", 4, "Account Lockout Detected", AlertSeverity.High)]
    [InlineData("windows-service-stopped", 1, "Windows Service Stopped", AlertSeverity.Medium)]
    public async Task Scenarios_SubmitEvents_ProcessViaWorker_AndGenerateExpectedAlert(
        string scenarioKey,
        int expectedEvents,
        string expectedRuleName,
        AlertSeverity expectedSeverity)
    {
        using var factory = new IsolatedScenarioFactory();
        await factory.EnsureInitializedAsync();
        using var analyst = await factory.CreateAnalystClientAsync();

        var runRes = await analyst.PostAsJsonAsync($"/api/scenarios/{scenarioKey}/run", new { });
        Assert.Equal(HttpStatusCode.Accepted, runRes.StatusCode);

        var runDto = await runRes.Content.ReadFromJsonAsync<ScenarioRunResponse>(ApiJsonOptions);
        Assert.NotNull(runDto);
        Assert.Equal(expectedEvents, runDto.GeneratedEventCount);
        Assert.Equal(expectedEvents, runDto.EventIds.Count);

        await factory.DrainWorkerQueueAsync();

        var statusDto = await analyst.GetFromJsonAsync<ScenarioRunStatusDto>(
            $"/api/scenarios/runs/{Uri.EscapeDataString(runDto.CorrelationId)}",
            ApiJsonOptions);

        Assert.NotNull(statusDto);
        Assert.True(statusDto.IsCompleted);
        Assert.Equal(expectedEvents, statusDto.ProcessedEvents);
        Assert.Equal(0, statusDto.PendingEvents);
        Assert.Contains(
            statusDto.Alerts,
            a => a.RuleName == expectedRuleName && a.Severity == expectedSeverity);
    }

    [Fact]
    public async Task AlertInvestigation_TracksNotesLifecycleHistoryAndDashboardActivity()
    {
        using var factory = new IsolatedScenarioFactory();
        await factory.EnsureInitializedAsync();
        using var analyst = await factory.CreateAnalystClientAsync();

        var runRes = await analyst.PostAsJsonAsync("/api/scenarios/privilege-escalation/run", new
        {
            actor = "ops.contractor",
            target = "finance.admin",
            ipAddress = "198.51.100.77"
        });
        Assert.Equal(HttpStatusCode.Accepted, runRes.StatusCode);
        var runDto = await runRes.Content.ReadFromJsonAsync<ScenarioRunResponse>(ApiJsonOptions);
        Assert.NotNull(runDto);

        await factory.DrainWorkerQueueAsync();

        var statusDto = await analyst.GetFromJsonAsync<ScenarioRunStatusDto>(
            $"/api/scenarios/runs/{Uri.EscapeDataString(runDto.CorrelationId)}",
            ApiJsonOptions);
        Assert.NotNull(statusDto);
        var alert = Assert.Single(statusDto.Alerts);

        var inv1 = await analyst.GetFromJsonAsync<AlertInvestigationDto>(
            $"/api/alerts/{alert.Id}/investigation",
            ApiJsonOptions);
        Assert.NotNull(inv1);
        Assert.Equal("Privileged Access Change", inv1.Rule.Name);
        Assert.Single(inv1.CorrelatedEvents);
        Assert.Equal("ops.contractor", inv1.CorrelatedEvents[0].Actor);
        Assert.Equal("198.51.100.77", inv1.CorrelatedEvents[0].IpAddress);
        Assert.NotEmpty(inv1.CorrelatedEvents[0].Attempts);
        Assert.NotEmpty(inv1.History);
        Assert.False(string.IsNullOrWhiteSpace(inv1.RecommendedAction));

        var noteRes = await analyst.PostAsJsonAsync($"/api/alerts/{alert.Id}/notes", new
        {
            content = "Verified role elevation ticket was missing change-control approval."
        });
        Assert.Equal(HttpStatusCode.Created, noteRes.StatusCode);

        var invStatusRes = await analyst.PatchAsJsonAsync($"/api/alerts/{alert.Id}/status", new
        {
            status = "Investigating",
            resolutionNotes = "Temporarily suspended session tokens."
        });
        Assert.Equal(HttpStatusCode.OK, invStatusRes.StatusCode);

        var resolveRes = await analyst.PatchAsJsonAsync($"/api/alerts/{alert.Id}/status", new
        {
            status = "Resolved",
            resolutionNotes = "Reverted GlobalAdministrator assignment and rotated credentials."
        });
        Assert.Equal(HttpStatusCode.OK, resolveRes.StatusCode);

        var inv2 = await analyst.GetFromJsonAsync<AlertInvestigationDto>(
            $"/api/alerts/{alert.Id}/investigation",
            ApiJsonOptions);
        Assert.NotNull(inv2);
        Assert.Equal(AlertStatus.Resolved, inv2.Alert.Status);
        Assert.NotNull(inv2.Alert.ResolvedAt);
        var savedNote = Assert.Single(inv2.Notes);
        Assert.Equal("analyst", savedNote.AuthorUsername);
        Assert.Contains("change-control approval", savedNote.Content);
        Assert.Contains(inv2.History, h => h.Action == "NoteAdded" && h.ActorUsername == "analyst");
        Assert.Contains(inv2.History, h => h.Action == "StatusChanged" && h.ToStatus == AlertStatus.Resolved && h.ActorUsername == "analyst");

        var activity = await analyst.GetFromJsonAsync<DashboardActivityDto>(
            "/api/dashboard/activity",
            ApiJsonOptions);
        Assert.NotNull(activity);
        Assert.Equal(1, activity.AlertLifecycle.Resolved);
        Assert.NotEmpty(activity.RecentAttempts);
        Assert.NotEmpty(activity.RecentInvestigations);
    }

    [Fact]
    public async Task WorkerConfig_RejectsInvalidValues_AndAppliesLiveChangesDuringActiveProcessing()
    {
        using var factory = new IsolatedScenarioFactory();
        await factory.EnsureInitializedAsync();
        using var admin = await factory.CreateAdminClientAsync();

        // 1. Out-of-range API requests return 400 BadRequest
        Assert.Equal(
            HttpStatusCode.BadRequest,
            (await admin.PutAsJsonAsync("/api/system/config", new UpdateSystemConfigRequest(0, 25, 3, 5, 30))).StatusCode);
        Assert.Equal(
            HttpStatusCode.BadRequest,
            (await admin.PutAsJsonAsync("/api/system/config", new UpdateSystemConfigRequest(3, 501, 3, 5, 30))).StatusCode);
        Assert.Equal(
            HttpStatusCode.BadRequest,
            (await admin.PutAsJsonAsync("/api/system/config", new UpdateSystemConfigRequest(3, 25, -1, 5, 30))).StatusCode);
        Assert.Equal(
            HttpStatusCode.BadRequest,
            (await admin.PutAsJsonAsync("/api/system/config", new UpdateSystemConfigRequest(3, 25, 3, 5, 2))).StatusCode);

        // Service-level validation guard rejects invalid values directly
        using (var scope = factory.Services.CreateScope())
        {
            var cfgService = scope.ServiceProvider.GetRequiredService<ISystemConfigService>();
            await Assert.ThrowsAsync<RequestValidationException>(() =>
                cfgService.UpdateAsync(new UpdateSystemConfigRequest(3, 0, 3, 5, 30), "admin"));
        }

        // 2. Configure small BatchSize = 2 and DefaultMaxRetries = 1, then ingest 5 events
        var initialCfg = await admin.PutAsJsonAsync(
            "/api/system/config",
            new UpdateSystemConfigRequest(1, 2, 1, 5, 10));
        Assert.Equal(HttpStatusCode.OK, initialCfg.StatusCode);

        var firstEventIds = new List<Guid>();
        for (var i = 0; i < 5; i++)
        {
            var ingestRes = await admin.PostAsJsonAsync("/api/events", new
            {
                eventType = "custom.config.test",
                source = "cfg-sensor",
                severity = "Info"
            });
            Assert.Equal(HttpStatusCode.Accepted, ingestRes.StatusCode);
            var body = await ingestRes.Content.ReadFromJsonAsync<IngestEventResponse>(ApiJsonOptions);
            Assert.NotNull(body);
            firstEventIds.Add(body.Id);
        }

        var firstDetail = await admin.GetFromJsonAsync<EventDetailDto>($"/api/events/{firstEventIds[0]}", ApiJsonOptions);
        Assert.NotNull(firstDetail);
        Assert.Equal(1, firstDetail.MaxRetries);

        // Worker processes exactly 2 events in the first batch
        using (var scope = factory.Services.CreateScope())
        {
            var processor = scope.ServiceProvider.GetRequiredService<IEventProcessingService>();
            var processed1 = await processor.ProcessPendingBatchAsync("live-config-worker");
            Assert.Equal(2, processed1);
        }

        // 3. Reconfigure BatchSize = 5 and DefaultMaxRetries = 4 while 3 events remain pending
        var updatedCfg = await admin.PutAsJsonAsync(
            "/api/system/config",
            new UpdateSystemConfigRequest(1, 5, 4, 2, 20));
        Assert.Equal(HttpStatusCode.OK, updatedCfg.StatusCode);

        // Next batch picks up all remaining 3 events immediately with new BatchSize
        using (var scope = factory.Services.CreateScope())
        {
            var processor = scope.ServiceProvider.GetRequiredService<IEventProcessingService>();
            var processed2 = await processor.ProcessPendingBatchAsync("live-config-worker");
            Assert.Equal(3, processed2);
        }

        // Newly ingested events receive updated DefaultMaxRetries = 4
        var afterCfgIngest = await admin.PostAsJsonAsync("/api/events", new
        {
            eventType = "custom.config.test.after",
            source = "cfg-sensor",
            severity = "Info"
        });
        Assert.Equal(HttpStatusCode.Accepted, afterCfgIngest.StatusCode);
        var afterBody = await afterCfgIngest.Content.ReadFromJsonAsync<IngestEventResponse>(ApiJsonOptions);
        Assert.NotNull(afterBody);
        var afterDetail = await admin.GetFromJsonAsync<EventDetailDto>($"/api/events/{afterBody.Id}", ApiJsonOptions);
        Assert.NotNull(afterDetail);
        Assert.Equal(4, afterDetail.MaxRetries);
    }
}
