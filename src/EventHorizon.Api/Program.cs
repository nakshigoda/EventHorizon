using System.Security.Claims;
using System.Text.Json.Serialization;
using EventHorizon.Api.ExceptionHandling;
using EventHorizon.Application.Interfaces;
using EventHorizon.Infrastructure;
using EventHorizon.Infrastructure.Persistence;
using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);

var isDevelopment = builder.Environment.IsDevelopment();
var cookieSecurePolicy = isDevelopment
    ? CookieSecurePolicy.SameAsRequest
    : CookieSecurePolicy.Always;

builder.Services.AddControllers()
    .AddJsonOptions(options =>
    {
        options.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter());
    });

builder.Services.AddProblemDetails();
builder.Services.AddExceptionHandler<DomainExceptionHandler>();
builder.Services.AddOpenApi();
builder.Services.AddEventHorizonInfrastructure(builder.Configuration);

builder.Services.AddAntiforgery(options =>
{
    options.HeaderName = "X-XSRF-TOKEN";
    options.Cookie.Name = "EventHorizon.Csrf";
    options.Cookie.HttpOnly = true;
    options.Cookie.IsEssential = true;
    options.Cookie.Path = "/";
    options.Cookie.SameSite = SameSiteMode.Strict;
    options.Cookie.SecurePolicy = cookieSecurePolicy;
});

builder.Services.AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme)
    .AddCookie(options =>
    {
        options.Cookie.Name = "EventHorizon.Session";
        options.Cookie.HttpOnly = true;
        options.Cookie.IsEssential = true;
        options.Cookie.Path = "/";
        options.Cookie.SameSite = SameSiteMode.Strict;
        options.Cookie.SecurePolicy = cookieSecurePolicy;
        options.ExpireTimeSpan = TimeSpan.FromHours(8);
        options.SlidingExpiration = true;
        options.Events.OnValidatePrincipal = async ctx =>
        {
            var idClaim = ctx.Principal?.FindFirstValue(ClaimTypes.NameIdentifier);
            var roleClaim = ctx.Principal?.FindFirstValue(ClaimTypes.Role);
            if (!Guid.TryParse(idClaim, out var userId))
            {
                ctx.RejectPrincipal();
                await ctx.HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
                return;
            }

            var authService = ctx.HttpContext.RequestServices.GetRequiredService<IAuthService>();
            var user = await authService.GetByIdAsync(userId, ctx.HttpContext.RequestAborted);
            if (user is null || !string.Equals(user.Role.ToString(), roleClaim, StringComparison.Ordinal))
            {
                ctx.RejectPrincipal();
                await ctx.HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
            }
        };
        options.Events.OnRedirectToLogin = ctx =>
        {
            ctx.Response.StatusCode = StatusCodes.Status401Unauthorized;
            return Task.CompletedTask;
        };
        options.Events.OnRedirectToAccessDenied = ctx =>
        {
            ctx.Response.StatusCode = StatusCodes.Status403Forbidden;
            return Task.CompletedTask;
        };
    });

builder.Services.AddAuthorization(options =>
{
    options.AddPolicy("RequireReadAccess", policy =>
        policy.RequireRole("Admin", "SecurityAnalyst", "Viewer"));
    options.AddPolicy("RequireAnalystAccess", policy =>
        policy.RequireRole("Admin", "SecurityAnalyst"));
    options.AddPolicy("RequireAdminAccess", policy =>
        policy.RequireRole("Admin"));
});

builder.Services.Configure<ForwardedHeadersOptions>(options =>
{
    options.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
    options.KnownIPNetworks.Clear();
    options.KnownProxies.Clear();
});

var allowedOrigins = builder.Configuration.GetSection("Cors:AllowedOrigins").Get<string[]>()
    ?? ["http://localhost:5173", "http://localhost:4173"];

builder.Services.AddCors(options =>
{
    options.AddPolicy("FrontendPolicy", policy =>
        policy.WithOrigins(allowedOrigins)
            .AllowAnyHeader()
            .AllowAnyMethod()
            .AllowCredentials());
});

var app = builder.Build();

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
}

try
{
    using var scope = app.Services.CreateScope();
    var db = scope.ServiceProvider.GetRequiredService<EventHorizonDbContext>();
    if (app.Configuration.GetValue("Database:AutoMigrate", true))
    {
        await db.Database.MigrateAsync();
    }

    if (await db.Database.CanConnectAsync() &&
        !(await db.Database.GetPendingMigrationsAsync()).Any())
    {
        var ruleSeeder = scope.ServiceProvider.GetRequiredService<IDetectionRuleSeeder>();
        await ruleSeeder.EnsureDefaultRulesAsync();

        if (app.Environment.IsDevelopment())
        {
            var userSeeder = scope.ServiceProvider.GetRequiredService<IDevelopmentUserSeeder>();
            await userSeeder.SeedDevelopmentUsersAsync();
        }

        var initialAdminSeeder = scope.ServiceProvider.GetRequiredService<IInitialAdminSeeder>();
        await initialAdminSeeder.EnsureInitialAdminAsync();
    }
}
catch
{
    // Database may not be available during design-time tooling.
}

app.UseForwardedHeaders();
app.UseExceptionHandler();
app.UseCors("FrontendPolicy");
app.UseAuthentication();
app.UseAuthorization();

app.Use(async (context, next) =>
{
    var method = context.Request.Method;
    var isUnsafeMethod =
        HttpMethods.IsPost(method) ||
        HttpMethods.IsPut(method) ||
        HttpMethods.IsPatch(method) ||
        HttpMethods.IsDelete(method);

    var isLoginRoute = context.Request.Path.Equals("/api/auth/login", StringComparison.OrdinalIgnoreCase);

    if (isUnsafeMethod && !isLoginRoute && context.User.Identity?.IsAuthenticated == true)
    {
        var antiforgery = context.RequestServices.GetRequiredService<IAntiforgery>();
        try
        {
            await antiforgery.ValidateRequestAsync(context);
        }
        catch (AntiforgeryValidationException)
        {
            context.Response.StatusCode = StatusCodes.Status403Forbidden;
            var problemService = context.RequestServices.GetRequiredService<IProblemDetailsService>();
            await problemService.TryWriteAsync(new ProblemDetailsContext
            {
                HttpContext = context,
                ProblemDetails = new ProblemDetails
                {
                    Status = StatusCodes.Status403Forbidden,
                    Title = "CSRF validation failed",
                    Detail = "Invalid or missing anti-forgery CSRF token."
                }
            });
            return;
        }
    }

    await next();
});

app.MapControllers();

app.Run();

public partial class Program;
