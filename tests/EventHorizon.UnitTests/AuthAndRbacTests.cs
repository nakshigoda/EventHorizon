using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using EventHorizon.Application.Contracts.Auth;
using EventHorizon.Application.Contracts.Rules;
using EventHorizon.Application.Contracts.System;
using EventHorizon.Domain.Entities;
using EventHorizon.Domain.Enums;
using EventHorizon.Infrastructure.Persistence;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace EventHorizon.UnitTests;

public sealed class AuthAndRbacTests
{
    private static readonly JsonSerializerOptions ApiJsonOptions = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() }
    };

    private sealed class IsolatedAuthFactory : WebApplicationFactory<Program>, IDisposable
    {
        private readonly string _environmentName;
        private readonly Dictionary<string, string?> _extraConfig;
        private readonly string _dbPath = Path.Combine(
            Path.GetTempPath(),
            $"eventhorizon-auth-{Guid.NewGuid():N}.db");

        public IsolatedAuthFactory(
            string environmentName = "Development",
            Dictionary<string, string?>? extraConfig = null)
        {
            _environmentName = environmentName;
            _extraConfig = extraConfig ?? new Dictionary<string, string?>();
        }

        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            builder.UseEnvironment(_environmentName);
            builder.ConfigureAppConfiguration((_, config) =>
            {
                var dict = new Dictionary<string, string?>
                {
                    ["Database:Provider"] = "Sqlite",
                    ["ConnectionStrings:DefaultConnection"] = $"Data Source={_dbPath}"
                };
                if (_environmentName == "Development")
                {
                    dict["DemoAuth:Enabled"] = "true";
                    dict["DemoAuth:Users:0:Username"] = "admin";
                    dict["DemoAuth:Users:0:DisplayName"] = "Test Admin";
                    dict["DemoAuth:Users:0:Password"] = "EventHorizon#Admin2026!";
                    dict["DemoAuth:Users:0:Role"] = "Admin";
                    dict["DemoAuth:Users:1:Username"] = "analyst";
                    dict["DemoAuth:Users:1:DisplayName"] = "Test Analyst";
                    dict["DemoAuth:Users:1:Password"] = "EventHorizon#Analyst2026!";
                    dict["DemoAuth:Users:1:Role"] = "SecurityAnalyst";
                    dict["DemoAuth:Users:2:Username"] = "viewer";
                    dict["DemoAuth:Users:2:DisplayName"] = "Test Viewer";
                    dict["DemoAuth:Users:2:Password"] = "EventHorizon#Viewer2026!";
                    dict["DemoAuth:Users:2:Role"] = "Viewer";
                }
                foreach (var kvp in _extraConfig)
                {
                    dict[kvp.Key] = kvp.Value;
                }
                config.AddInMemoryCollection(dict);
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

        public async Task<HttpClient> CreateClientForUserAsync(
            string username,
            string password,
            bool attachCsrfHeader = true)
        {
            var client = CreateClient();
            var res = await client.PostAsJsonAsync("/api/auth/login", new { username, password });
            res.EnsureSuccessStatusCode();
            if (attachCsrfHeader)
            {
                var xsrf = ExtractCookieValue(res, "XSRF-TOKEN");
                if (!string.IsNullOrEmpty(xsrf))
                {
                    client.DefaultRequestHeaders.Add("X-XSRF-TOKEN", xsrf);
                }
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
            TryDelete(_dbPath);
            TryDelete($"{_dbPath}-wal");
            TryDelete($"{_dbPath}-shm");
        }

        private static void TryDelete(string path)
        {
            try { if (File.Exists(path)) File.Delete(path); } catch { }
        }
    }

    [Fact]
    public async Task UnauthenticatedRequests_ReturnUnauthorizedExceptHealthStatus()
    {
        using var factory = new IsolatedAuthFactory();
        await factory.EnsureInitializedAsync();
        using var client = factory.CreateClient();

        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/api/dashboard/status")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/api/auth/me")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/api/dashboard/overview")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/api/dashboard/activity")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/api/events")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/api/alerts")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/api/rules")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/api/scenarios")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/api/users")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/api/system/config")).StatusCode);
        Assert.Equal(
            HttpStatusCode.Unauthorized,
            (await client.PostAsJsonAsync("/api/events", new { eventType = "test", source = "s1" })).StatusCode);
    }

    [Fact]
    public async Task LoginLogout_EnforcesCookieSecurityAttributesAndCsrfProtection()
    {
        using var factory = new IsolatedAuthFactory();
        await factory.EnsureInitializedAsync();
        using var client = factory.CreateClient();

        var badLogin = await client.PostAsJsonAsync("/api/auth/login", new
        {
            username = "analyst",
            password = "WrongPassword!"
        });
        Assert.Equal(HttpStatusCode.Unauthorized, badLogin.StatusCode);

        var okLogin = await client.PostAsJsonAsync("/api/auth/login", new
        {
            username = "analyst",
            password = "EventHorizon#Analyst2026!"
        });
        Assert.Equal(HttpStatusCode.OK, okLogin.StatusCode);
        var user = await okLogin.Content.ReadFromJsonAsync<AuthUserDto>(ApiJsonOptions);
        Assert.NotNull(user);
        Assert.Equal("analyst", user.Username);
        Assert.Equal(UserRole.SecurityAnalyst, user.Role);

        // Verify HttpOnly + SameSite=Strict on session cookie
        Assert.True(okLogin.Headers.TryGetValues("Set-Cookie", out var setCookies));
        var sessionCookie = setCookies.FirstOrDefault(c => c.StartsWith("EventHorizon.Session=", StringComparison.OrdinalIgnoreCase));
        Assert.NotNull(sessionCookie);
        Assert.Contains("httponly", sessionCookie, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("samesite=strict", sessionCookie, StringComparison.OrdinalIgnoreCase);

        // CSRF protection: authenticated POST without X-XSRF-TOKEN must be rejected with 403 Forbidden
        var noCsrfIngest = await client.PostAsJsonAsync("/api/events", new
        {
            eventType = "csrf.test",
            source = "browser"
        });
        Assert.Equal(HttpStatusCode.Forbidden, noCsrfIngest.StatusCode);

        var noCsrfLogout = await client.PostAsync("/api/auth/logout", null);
        Assert.Equal(HttpStatusCode.Forbidden, noCsrfLogout.StatusCode);

        // With valid X-XSRF-TOKEN header, mutations and logout succeed
        var xsrfToken = IsolatedAuthFactory.ExtractCookieValue(okLogin, "XSRF-TOKEN");
        Assert.False(string.IsNullOrWhiteSpace(xsrfToken));
        client.DefaultRequestHeaders.Add("X-XSRF-TOKEN", xsrfToken);

        var csrfIngest = await client.PostAsJsonAsync("/api/events", new
        {
            eventType = "csrf.test.valid",
            source = "browser"
        });
        Assert.Equal(HttpStatusCode.Accepted, csrfIngest.StatusCode);

        var meRes = await client.GetAsync("/api/auth/me");
        Assert.Equal(HttpStatusCode.OK, meRes.StatusCode);

        var logoutRes = await client.PostAsync("/api/auth/logout", null);
        Assert.Equal(HttpStatusCode.NoContent, logoutRes.StatusCode);

        var afterLogoutMe = await client.GetAsync("/api/auth/me");
        Assert.Equal(HttpStatusCode.Unauthorized, afterLogoutMe.StatusCode);
    }

    [Fact]
    public async Task ProductionEnvironment_EnforcesSecureCookiesAndNeverSeedsDemoAccounts()
    {
        var prodConfig = new Dictionary<string, string?>
        {
            ["DemoAuth:Enabled"] = "true",
            ["DemoAuth:Users:0:Username"] = "admin",
            ["DemoAuth:Users:0:DisplayName"] = "Accidental Prod Admin",
            ["DemoAuth:Users:0:Password"] = "EventHorizon#Admin2026!",
            ["DemoAuth:Users:0:Role"] = "Admin"
        };

        using var factory = new IsolatedAuthFactory("Production", prodConfig);
        await factory.EnsureInitializedAsync();

        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<EventHorizonDbContext>();
            Assert.Empty(await db.Users.ToListAsync());

            // Seed one real non-demo admin directly to verify Production Secure cookie flag over HTTPS
            var hasher = scope.ServiceProvider.GetRequiredService<IPasswordHasher<AppUser>>();
            var realAdmin = new AppUser
            {
                Username = "prod.operator",
                DisplayName = "Production Operator",
                Role = UserRole.Admin,
                IsActive = true,
                CreatedAt = DateTimeOffset.UtcNow
            };
            realAdmin.PasswordHash = hasher.HashPassword(realAdmin, "ProdPass#999!");
            db.Users.Add(realAdmin);
            await db.SaveChangesAsync();
        }

        using var httpsClient = factory.CreateClient(new WebApplicationFactoryClientOptions
        {
            BaseAddress = new Uri("https://localhost")
        });

        // Demo account was never seeded in Production
        var demoLogin = await httpsClient.PostAsJsonAsync("/api/auth/login", new
        {
            username = "admin",
            password = "EventHorizon#Admin2026!"
        });
        Assert.Equal(HttpStatusCode.Unauthorized, demoLogin.StatusCode);

        // Real operator login sets Secure + HttpOnly + SameSite=Strict
        var prodLogin = await httpsClient.PostAsJsonAsync("/api/auth/login", new
        {
            username = "prod.operator",
            password = "ProdPass#999!"
        });
        Assert.Equal(HttpStatusCode.OK, prodLogin.StatusCode);
        Assert.True(prodLogin.Headers.TryGetValues("Set-Cookie", out var cookies));
        var sessionCookie = cookies.FirstOrDefault(c => c.StartsWith("EventHorizon.Session=", StringComparison.OrdinalIgnoreCase));
        Assert.NotNull(sessionCookie);
        Assert.Contains("secure", sessionCookie, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("httponly", sessionCookie, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("samesite=strict", sessionCookie, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task Rbac_EnforcesPoliciesAcrossAllMutatingEndpoints_AndInvalidatesStalePrincipals()
    {
        using var factory = new IsolatedAuthFactory();
        await factory.EnsureInitializedAsync();

        Guid seededRuleId;
        Guid seededAlertId;
        Guid seededEventId;
        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<EventHorizonDbContext>();
            var rule = await db.DetectionRules.FirstAsync();
            seededRuleId = rule.Id;

            var ev = new EventRecord
            {
                EventType = "test.rbac",
                Source = "sensor",
                Severity = EventSeverity.High,
                PayloadJson = "{}",
                ProcessingStatus = ProcessingStatus.DeadLettered,
                OccurredAt = DateTimeOffset.UtcNow,
                ReceivedAt = DateTimeOffset.UtcNow
            };
            db.Events.Add(ev);

            var alert = new SecurityAlert
            {
                Title = "RBAC Alert",
                Description = "RBAC check",
                Severity = AlertSeverity.High,
                Status = AlertStatus.Open,
                RuleId = rule.Id,
                TriggeringEventId = ev.Id,
                OccurredAt = DateTimeOffset.UtcNow,
                CreatedAt = DateTimeOffset.UtcNow
            };
            db.SecurityAlerts.Add(alert);
            await db.SaveChangesAsync();
            seededEventId = ev.Id;
            seededAlertId = alert.Id;
        }

        // 1. Viewer: read access allowed, every mutating & admin route returns 403 Forbidden
        using (var viewer = await factory.CreateClientForUserAsync("viewer", "EventHorizon#Viewer2026!"))
        {
            Assert.Equal(HttpStatusCode.OK, (await viewer.GetAsync("/api/dashboard/overview")).StatusCode);
            Assert.Equal(HttpStatusCode.OK, (await viewer.GetAsync("/api/events")).StatusCode);
            Assert.Equal(HttpStatusCode.OK, (await viewer.GetAsync("/api/alerts")).StatusCode);
            Assert.Equal(HttpStatusCode.OK, (await viewer.GetAsync("/api/rules")).StatusCode);
            Assert.Equal(HttpStatusCode.OK, (await viewer.GetAsync("/api/scenarios")).StatusCode);

            Assert.Equal(HttpStatusCode.Forbidden, (await viewer.PostAsJsonAsync("/api/events", new { eventType = "t", source = "s" })).StatusCode);
            Assert.Equal(HttpStatusCode.Forbidden, (await viewer.PostAsync($"/api/events/{seededEventId}/retry", null)).StatusCode);
            Assert.Equal(HttpStatusCode.Forbidden, (await viewer.PatchAsJsonAsync($"/api/alerts/{seededAlertId}/status", new { status = "Acknowledged" })).StatusCode);
            Assert.Equal(HttpStatusCode.Forbidden, (await viewer.PostAsJsonAsync($"/api/alerts/{seededAlertId}/notes", new { content = "note" })).StatusCode);
            Assert.Equal(HttpStatusCode.Forbidden, (await viewer.PostAsJsonAsync("/api/scenarios/brute-force-login/run", new { })).StatusCode);
            Assert.Equal(HttpStatusCode.Forbidden, (await viewer.PostAsJsonAsync("/api/rules", new { })).StatusCode);
            Assert.Equal(HttpStatusCode.Forbidden, (await viewer.PatchAsJsonAsync($"/api/rules/{seededRuleId}", new { isEnabled = false })).StatusCode);
            Assert.Equal(HttpStatusCode.Forbidden, (await viewer.GetAsync("/api/users")).StatusCode);
            Assert.Equal(HttpStatusCode.Forbidden, (await viewer.PostAsJsonAsync("/api/users", new { })).StatusCode);
            Assert.Equal(HttpStatusCode.Forbidden, (await viewer.GetAsync("/api/system/config")).StatusCode);
            Assert.Equal(HttpStatusCode.Forbidden, (await viewer.PutAsJsonAsync("/api/system/config", new { })).StatusCode);
        }

        // 2. SecurityAnalyst: operational mutations allowed, admin routes return 403 Forbidden
        using (var analyst = await factory.CreateClientForUserAsync("analyst", "EventHorizon#Analyst2026!"))
        {
            Assert.Equal(HttpStatusCode.Accepted, (await analyst.PostAsJsonAsync("/api/events", new { eventType = "custom.analyst.signal", source = "sensor-01", severity = "Medium" })).StatusCode);
            Assert.Equal(HttpStatusCode.Accepted, (await analyst.PostAsync($"/api/events/{seededEventId}/retry", null)).StatusCode);
            Assert.Equal(HttpStatusCode.OK, (await analyst.PatchAsJsonAsync($"/api/alerts/{seededAlertId}/status", new { status = "Investigating" })).StatusCode);
            Assert.Equal(HttpStatusCode.Created, (await analyst.PostAsJsonAsync($"/api/alerts/{seededAlertId}/notes", new { content = "Triaging" })).StatusCode);

            Assert.Equal(HttpStatusCode.Forbidden, (await analyst.PostAsJsonAsync("/api/rules", new
            {
                name = "AnalystBlockedRule",
                description = "Should fail",
                conditionType = "SeverityMatch",
                eventTypePattern = "*",
                minimumSeverity = "High",
                thresholdCount = 1,
                windowSeconds = 60,
                resultingSeverity = "High"
            })).StatusCode);
            Assert.Equal(HttpStatusCode.Forbidden, (await analyst.PatchAsJsonAsync($"/api/rules/{seededRuleId}", new { isEnabled = false })).StatusCode);
            Assert.Equal(HttpStatusCode.Forbidden, (await analyst.GetAsync("/api/users")).StatusCode);
            Assert.Equal(HttpStatusCode.Forbidden, (await analyst.GetAsync("/api/system/config")).StatusCode);
            Assert.Equal(HttpStatusCode.Forbidden, (await analyst.PutAsJsonAsync("/api/system/config", new UpdateSystemConfigRequest(3, 25, 3, 5, 30))).StatusCode);
        }

        // 3. Admin + active-session principal invalidation on deactivation / role change
        using (var admin = await factory.CreateClientForUserAsync("admin", "EventHorizon#Admin2026!"))
        {
            var createUserRes = await admin.PostAsJsonAsync("/api/users", new
            {
                username = "j.mercer",
                displayName = "Jordan Mercer",
                password = "StrongPassword#2026",
                role = "SecurityAnalyst"
            });
            Assert.Equal(HttpStatusCode.Created, createUserRes.StatusCode);
            var createdUser = await createUserRes.Content.ReadFromJsonAsync<UserSummaryDto>(ApiJsonOptions);
            Assert.NotNull(createdUser);

            using var activeUserClient = await factory.CreateClientForUserAsync("j.mercer", "StrongPassword#2026");
            Assert.Equal(HttpStatusCode.OK, (await activeUserClient.GetAsync("/api/auth/me")).StatusCode);

            // Admin downgrades role -> active stale session cookie must be rejected immediately
            var downgradeRes = await admin.PatchAsJsonAsync($"/api/users/{createdUser.Id}", new { role = "Viewer" });
            Assert.Equal(HttpStatusCode.OK, downgradeRes.StatusCode);
            Assert.Equal(HttpStatusCode.Unauthorized, (await activeUserClient.GetAsync("/api/auth/me")).StatusCode);

            // Re-login as Viewer and then deactivate -> stale session cookie rejected immediately
            using var reauthViewerClient = await factory.CreateClientForUserAsync("j.mercer", "StrongPassword#2026");
            Assert.Equal(HttpStatusCode.OK, (await reauthViewerClient.GetAsync("/api/auth/me")).StatusCode);

            var deactivateRes = await admin.PatchAsJsonAsync($"/api/users/{createdUser.Id}", new { isActive = false });
            Assert.Equal(HttpStatusCode.OK, deactivateRes.StatusCode);
            Assert.Equal(HttpStatusCode.Unauthorized, (await reauthViewerClient.GetAsync("/api/auth/me")).StatusCode);

            var blockedLogin = await factory.CreateClient().PostAsJsonAsync("/api/auth/login", new
            {
                username = "j.mercer",
                password = "StrongPassword#2026"
            });
            Assert.Equal(HttpStatusCode.Unauthorized, blockedLogin.StatusCode);

            var updateCfgRes = await admin.PutAsJsonAsync("/api/system/config", new UpdateSystemConfigRequest(
                PollIntervalSeconds: 2,
                BatchSize: 30,
                DefaultMaxRetries: 4,
                RetryBackoffBaseSeconds: 5,
                LeaseDurationSeconds: 45));
            Assert.Equal(HttpStatusCode.OK, updateCfgRes.StatusCode);
            var updatedCfg = await updateCfgRes.Content.ReadFromJsonAsync<SystemConfigDto>(ApiJsonOptions);
            Assert.NotNull(updatedCfg);
            Assert.Equal(30, updatedCfg.BatchSize);
            Assert.Equal("admin", updatedCfg.UpdatedBy);
        }
    }

    [Fact]
    public async Task ProductionEnvironment_AutoMigratesAndBootstrapsInitialAdminOnce()
    {
        // Short password (<8 chars) must be ignored
        using (var weakFactory = new IsolatedAuthFactory("Production", new Dictionary<string, string?>
        {
            ["EVENTHORIZON_BOOTSTRAP_ADMIN_USERNAME"] = "prod.root",
            ["EVENTHORIZON_BOOTSTRAP_ADMIN_PASSWORD"] = "short"
        }))
        {
            using var client = weakFactory.CreateClient();
            var status = await client.GetAsync("/api/dashboard/status");
            Assert.Equal(HttpStatusCode.OK, status.StatusCode);

            using var scope = weakFactory.Services.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<EventHorizonDbContext>();
            Assert.Empty(await db.Users.ToListAsync());
            Assert.NotEmpty(await db.DetectionRules.ToListAsync());
        }

        // Valid >=8 char passwords bootstrap Admin + optional Analyst/Viewer on startup
        using var factory = new IsolatedAuthFactory("Production", new Dictionary<string, string?>
        {
            ["EVENTHORIZON_BOOTSTRAP_ADMIN_USERNAME"] = "prod.root",
            ["EVENTHORIZON_BOOTSTRAP_ADMIN_PASSWORD"] = "admin@123",
            ["EVENTHORIZON_BOOTSTRAP_ANALYST_PASSWORD"] = "analyst@123",
            ["EVENTHORIZON_BOOTSTRAP_VIEWER_PASSWORD"] = "viewer@123"
        });

        using var httpsClient = factory.CreateClient(new WebApplicationFactoryClientOptions
        {
            BaseAddress = new Uri("https://localhost")
        });

        var loginRes = await httpsClient.PostAsJsonAsync("/api/auth/login", new
        {
            username = "prod.root",
            password = "admin@123"
        });
        Assert.Equal(HttpStatusCode.OK, loginRes.StatusCode);
        var user = await loginRes.Content.ReadFromJsonAsync<AuthUserDto>(ApiJsonOptions);
        Assert.NotNull(user);
        Assert.Equal("prod.root", user.Username);
        Assert.Equal(UserRole.Admin, user.Role);

        // Re-running seeder when Users is non-empty is a no-op
        using (var scope = factory.Services.CreateScope())
        {
            var seeder = scope.ServiceProvider.GetRequiredService<IInitialAdminSeeder>();
            await seeder.EnsureInitialAdminAsync();
            var db = scope.ServiceProvider.GetRequiredService<EventHorizonDbContext>();
            Assert.Equal(3, await db.Users.CountAsync());
        }
    }
}
