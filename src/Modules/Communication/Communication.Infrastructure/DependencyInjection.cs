using Communication.Application;
using Communication.Application.Abstractions;
using Communication.Infrastructure.BackgroundJobs;
using Communication.Infrastructure.Persistence;
using Communication.Infrastructure.Providers;
using Core.Application.Abstractions.Seeding;
using Core.Domain.Abstractions;
using Core.Infrastructure;
using Core.Infrastructure.Architecture;
using Core.Infrastructure.BackgroundJobs;
using Core.Infrastructure.Database;
using Core.Infrastructure.Persistence;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace Communication.Infrastructure;

/// <summary>
/// Communication module dependency injection registration.
/// NOTE: Audit logs and notifications are centralized in the Identity module.
/// This module does NOT register IAuditDbContext or INotificationDbContext.
/// </summary>
public static class DependencyInjection
{
    /// <summary>
    /// Add Communication module services
    /// </summary>
    public static IServiceCollection AddCommunicationModule(
        this IServiceCollection services,
        IConfiguration configuration,
        IHostEnvironment? environment = null
    )
    {
        // Register Application services (mapping rules)
        services.AddCommunicationApplication();

        // Multi-Database Architecture
        services.AddModuleMultiProviderDatabase<
            CommunicationDbContext,
            SqlServerCommunicationDbContext,
            OracleCommunicationDbContext,
            PostgreSqlCommunicationDbContext
        >(configuration, "Communication");

        // Register Communication context in the outbox processing registry
        services.AddOutboxProcessing<CommunicationDbContext>();

        // Register Communication context for durable idempotency receipts
        services.AddModuleReceiptContext<CommunicationDbContext>("Communication");

        // Register repositories
        services.AddScoped<
            Core.Domain.Abstractions.IMessageTemplateRepository,
            Communication.Infrastructure.Persistence.Repositories.MessageTemplateRepository
        >();
        services.AddScoped<
            Communication.Domain.Interfaces.IMessageTemplateVersionRepository,
            Communication.Infrastructure.Persistence.Repositories.MessageTemplateVersionRepository
        >();
        services.AddScoped<
            Core.Domain.Abstractions.ISentEmailLogRepository,
            Communication.Infrastructure.Persistence.Repositories.SentEmailLogRepository
        >();
        services.AddScoped<
            Communication.Domain.Interfaces.ICommunicationEmailRetryRepository,
            Communication.Infrastructure.Persistence.Repositories.SentEmailLogRepository
        >();
        services.AddScoped<
            Communication.Domain.Interfaces.ISentSmsLogRepository,
            Communication.Infrastructure.Persistence.Repositories.SentSmsLogRepository
        >();
        services.AddScoped<
            Communication.Domain.Interfaces.IChannelConfigurationRepository,
            Communication.Infrastructure.Persistence.Repositories.ChannelConfigurationRepository
        >();
        services.AddScoped<
            Communication.Domain.Interfaces.IDeliveryAttemptRepository,
            Communication.Infrastructure.Persistence.Repositories.DeliveryAttemptRepository
        >();

        // Register Email/SMS Settings configurations ("Sms" primary, "SmsSettings" legacy fallback)
        services.Configure<Communication.Infrastructure.Settings.EmailSettings>(
            configuration.GetSection(
                Communication.Infrastructure.Settings.EmailSettings.SectionName
            )
        );
        var smsSection = configuration.GetSection("Sms");
        if (smsSection.Exists())
        {
            services.Configure<Communication.Infrastructure.Settings.SmsSettings>(smsSection);
        }
        var legacySmsSection = configuration.GetSection(
            Communication.Infrastructure.Settings.SmsSettings.SectionName
        );
        if (legacySmsSection.Exists() || !smsSection.Exists())
        {
            services.Configure<Communication.Infrastructure.Settings.SmsSettings>(legacySmsSection);
        }

        // Register Template Rendering and Processor
        services.AddScoped<
            Core.Application.Abstractions.ITemplateRenderer,
            Core.Infrastructure.Services.TemplateRenderer
        >();
        services.AddScoped<Core.Infrastructure.Services.EmailJobProcessor>();

        // Register Shared Email Template Service
        services.AddScoped<
            Communication.Infrastructure.Services.IScripeEmailTemplateService,
            Communication.Infrastructure.Services.ScripeEmailTemplateService
        >();

        // Register Email service (Resend, Smtp, or Dev based on configuration)
        var emailSection = configuration.GetSection(
            Communication.Infrastructure.Settings.EmailSettings.SectionName
        );
        var boundEmailSettings = new Communication.Infrastructure.Settings.EmailSettings();
        emailSection.Bind(boundEmailSettings);

        var provider = emailSection["Provider"];
        var emailMode = emailSection["Mode"];
        var isDevelopment =
            environment?.IsDevelopment() == true
            || string.Equals(
                configuration["ASPNETCORE_ENVIRONMENT"] ?? configuration["DOTNET_ENVIRONMENT"],
                "Development",
                StringComparison.OrdinalIgnoreCase
            );

        if (
            string.Equals(emailMode, "Dev", StringComparison.OrdinalIgnoreCase)
            && (
                string.IsNullOrWhiteSpace(provider)
                || provider.Equals("Resend", StringComparison.OrdinalIgnoreCase)
                || provider.Equals("Smtp", StringComparison.OrdinalIgnoreCase)
                || provider.Equals("Dev", StringComparison.OrdinalIgnoreCase)
            )
        )
        {
            // Explicit Dev mode uses DevEmailSender when base config specifies a valid provider.
            provider = "Dev";
        }
        else if (string.IsNullOrWhiteSpace(provider))
        {
            provider = string.Equals(emailMode, "Prod", StringComparison.OrdinalIgnoreCase)
                ? "Resend"
                : "Dev";
        }

        if (
            provider.Equals("Resend", StringComparison.OrdinalIgnoreCase)
            && isDevelopment
            && Communication.Infrastructure.Services.ResendEmailSender.IsMissingOrPlaceholderApiKey(
                Communication.Infrastructure.Services.ResendEmailSender.ResolveApiKey(
                    boundEmailSettings
                )
            )
        )
        {
            // Keep Development resilient when local overrides (.env / appsettings.local.json) leave
            // Email:Provider="Resend" without a valid API key.
            provider = "Dev";
        }

        if (
            provider.Equals("Smtp", StringComparison.OrdinalIgnoreCase)
            && isDevelopment
            && string.IsNullOrWhiteSpace(boundEmailSettings.Host)
        )
        {
            provider = "Dev";
        }

        if (provider.Equals("Resend", StringComparison.OrdinalIgnoreCase))
        {
            services.AddHttpClient<
                Core.Application.Abstractions.IEmailSender,
                Communication.Infrastructure.Services.ResendEmailSender
            >(
                (sp, client) =>
                {
                    var settings =
                        sp.GetRequiredService<Microsoft.Extensions.Options.IOptions<Communication.Infrastructure.Settings.EmailSettings>>().Value;
                    var apiUrl = string.IsNullOrWhiteSpace(settings.Resend.ApiUrl)
                        ? "https://api.resend.com"
                        : settings.Resend.ApiUrl.TrimEnd('/');
                    client.BaseAddress = new Uri(apiUrl);
                    client.Timeout = TimeSpan.FromSeconds(15);
                }
            );
        }
        else if (provider.Equals("Smtp", StringComparison.OrdinalIgnoreCase))
        {
            services.AddScoped<
                Core.Application.Abstractions.IEmailSender,
                Communication.Infrastructure.Services.SmtpEmailSender
            >();
        }
        else if (provider.Equals("Dev", StringComparison.OrdinalIgnoreCase) || isDevelopment)
        {
            services.AddScoped<
                Core.Application.Abstractions.IEmailSender,
                Communication.Infrastructure.Services.DevEmailSender
            >();
        }
        else
        {
            throw new InvalidOperationException(
                $"Unsupported Email:Provider '{provider}' in non-Development environment. "
                    + "Supported providers are 'Resend', 'Smtp', or 'Dev'."
            );
        }

        // Register SMS service (Prod/Twilio, Dev in Development/Testing only, or Disabled fail-closed)
        var isTesting =
            environment?.IsEnvironment("Testing") == true
            || string.Equals(
                configuration["ASPNETCORE_ENVIRONMENT"] ?? configuration["DOTNET_ENVIRONMENT"],
                "Testing",
                StringComparison.OrdinalIgnoreCase
            );
        var smsMode =
            configuration["Sms:Mode"]
            ?? configuration[
                $"{Communication.Infrastructure.Settings.SmsSettings.SectionName}:Mode"
            ]
            ?? (isDevelopment ? "Dev" : "Disabled");
        if (
            smsMode.Equals("Prod", StringComparison.OrdinalIgnoreCase)
            || smsMode.Equals("Twilio", StringComparison.OrdinalIgnoreCase)
        )
        {
            services.AddHttpClient<
                Core.Application.Abstractions.ISmsSender,
                Communication.Infrastructure.Services.TwilioSmsSender
            >();
        }
        else if (
            smsMode.Equals("Dev", StringComparison.OrdinalIgnoreCase)
            && (isDevelopment || isTesting)
        )
        {
            services.AddScoped<
                Core.Application.Abstractions.ISmsSender,
                Communication.Infrastructure.Services.DevSmsSender
            >();
        }
        else
        {
            services.AddScoped<
                Core.Application.Abstractions.ISmsSender,
                Communication.Infrastructure.Services.DisabledSmsSender
            >();
        }

        // Register UnitOfWork for Communication context
        services.AddScoped<ICommunicationUnitOfWork, CommunicationUnitOfWork>();

        // Register background jobs
        services.AddScoped<CommunicationSoftDeleteCleanupJob>();
        services.AddScoped<IAutoRegisteredJob>(sp =>
            sp.GetRequiredService<CommunicationSoftDeleteCleanupJob>()
        );

        services.AddScoped<MessageRetryJob>();
        services.AddScoped<IAutoRegisteredJob>(sp => sp.GetRequiredService<MessageRetryJob>());

        // Register module in the Module Registry
        services.AddSingleton<IModuleRegistration>(new CommunicationModuleRegistration());

        // Register module seeder (orchestrated via DatabaseSeeder / IModuleSeeder)
        services.AddSingleton<IModuleSeeder, CommunicationModuleSeeder>();
        services.AddScoped<IModuleDevDataSeeder, Persistence.Seeding.CommunicationDevDataSeeder>();

        // Register permission, menu, and feature providers (auto-discovered by DatabaseSeeder/FeatureSeeder at startup)
        services.AddSingleton<IModulePermissionProvider, CommunicationPermissionProvider>();
        services.AddSingleton<IModuleMenuProvider, CommunicationMenuProvider>();
        services.AddSingleton<IModuleFeatureProvider, CommunicationFeatureProvider>();

        return services;
    }
}

/// <summary>
/// Communication module registration (auto-registers in ModuleRegistry at startup)
/// </summary>
internal class CommunicationModuleRegistration : IModuleRegistration
{
    public void Register(ModuleRegistry registry)
    {
        registry.Register("Communication", "/api/v1/communication", "1.0");
    }
}
