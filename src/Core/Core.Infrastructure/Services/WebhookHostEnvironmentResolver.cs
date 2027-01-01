using Core.Application.Abstractions;
using Core.Domain.Enums;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;

namespace Core.Infrastructure.Services;

/// <summary>
/// Runtime configuration bound to <c>Webhooks</c> controlling outbound webhook environment isolation.
/// </summary>
public sealed class WebhookRuntimeOptions
{
    public const string SectionName = "Webhooks";

    /// <summary>
    /// Explicit host webhook environment (<c>Production</c>, <c>Staging</c>, or <c>Development</c>).
    /// Ignored in Production where <see cref="WebhookEnvironment.Production"/> is non-overridable.
    /// Matching against this environment is unconditionally enforced across all hosts.
    /// </summary>
    public string? HostEnvironment { get; set; }
}

/// <summary>
/// Default fail-closed implementation of <see cref="IWebhookHostEnvironmentResolver"/>.
/// Never derives environment from subscription URLs, names, or descriptions.
/// </summary>
public sealed class WebhookHostEnvironmentResolver : IWebhookHostEnvironmentResolver
{
    public WebhookEnvironment CurrentEnvironment { get; }
    public bool IsConfigurationValid { get; }

    public WebhookHostEnvironmentResolver(
        IOptions<WebhookRuntimeOptions>? options = null,
        IHostEnvironment? hostEnvironment = null
    )
    {
        var opts = options?.Value ?? new WebhookRuntimeOptions();

        // Production host is non-overridable and strictly fail-closed.
        if (hostEnvironment is not null && hostEnvironment.IsProduction())
        {
            CurrentEnvironment = WebhookEnvironment.Production;
            IsConfigurationValid = true;
            return;
        }

        if (!string.IsNullOrWhiteSpace(opts.HostEnvironment))
        {
            if (
                WebhookEnvironmentExtensions.TryParseStrict(
                    opts.HostEnvironment,
                    out var configured
                )
            )
            {
                CurrentEnvironment = configured;
                IsConfigurationValid = true;
                return;
            }

            CurrentEnvironment = WebhookEnvironment.Production;
            IsConfigurationValid = false;
            return;
        }

        if (hostEnvironment is null)
        {
            // Isolated unit tests without an IHostEnvironment default safely to Production.
            CurrentEnvironment = WebhookEnvironment.Production;
            IsConfigurationValid = true;
            return;
        }

        if (hostEnvironment.IsStaging())
        {
            CurrentEnvironment = WebhookEnvironment.Staging;
            IsConfigurationValid = true;
            return;
        }

        if (hostEnvironment.IsDevelopment() || hostEnvironment.IsEnvironment("Testing"))
        {
            CurrentEnvironment = WebhookEnvironment.Development;
            IsConfigurationValid = true;
            return;
        }

        // Any other unconfigured non-Development host (e.g. UAT/QA/PreProd) fails closed.
        CurrentEnvironment = WebhookEnvironment.Production;
        IsConfigurationValid = false;
    }
}
