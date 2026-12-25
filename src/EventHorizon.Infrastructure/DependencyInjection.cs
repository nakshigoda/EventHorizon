using System.ComponentModel.DataAnnotations;
using EventHorizon.Application.Detection;
using EventHorizon.Application.Interfaces;
using EventHorizon.Application.Options;
using EventHorizon.Domain.Entities;
using EventHorizon.Infrastructure.Persistence;
using EventHorizon.Infrastructure.Services;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace EventHorizon.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddEventHorizonInfrastructure(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        services.AddOptions<EventProcessingOptions>()
            .Bind(configuration.GetSection(EventProcessingOptions.SectionName))
            .Validate(
                options => Validator.TryValidateObject(
                    options,
                    new ValidationContext(options),
                    validationResults: null,
                    validateAllProperties: true),
                "EventProcessing configuration contains out-of-range values.")
            .ValidateOnStart();

        services.Configure<DemoSeedOptions>(
            configuration.GetSection(DemoSeedOptions.SectionName));

        services.AddDbContext<EventHorizonDbContext>(options =>
            DatabaseConfigurationHelper.ConfigureDbContext(options, configuration));

        services.AddSingleton<IPasswordHasher<AppUser>, PasswordHasher<AppUser>>();
        services.AddSingleton<IDetectionEngine, DetectionEngine>();
        services.AddScoped<IDetectionContextProvider, EfDetectionContextProvider>();
        services.AddScoped<IDetectionRuleSeeder, DetectionRuleSeeder>();
        services.AddScoped<IDevelopmentUserSeeder, DevelopmentUserSeeder>();
        services.AddScoped<IInitialAdminSeeder, InitialAdminSeeder>();

        services.AddScoped<IAuthService, AuthService>();
        services.AddScoped<IUserService, UserService>();
        services.AddScoped<IEventService, EventService>();
        services.AddScoped<IAlertService, AlertService>();
        services.AddScoped<IRuleService, RuleService>();
        services.AddScoped<IDashboardService, DashboardService>();
        services.AddScoped<IScenarioService, ScenarioService>();
        services.AddScoped<ISystemConfigService, SystemConfigService>();
        services.AddScoped<IEventProcessingService, EventProcessingService>();

        return services;
    }
}
