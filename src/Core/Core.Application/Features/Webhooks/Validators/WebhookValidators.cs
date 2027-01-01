using Core.Application.Features.Webhooks.Commands;
using Core.Domain.Enums;
using FluentValidation;

namespace Core.Application.Features.Webhooks.Validators;

public sealed class CreateWebhookSubscriptionCommandValidator
    : AbstractValidator<CreateWebhookSubscriptionCommand>
{
    public CreateWebhookSubscriptionCommandValidator()
    {
        RuleFor(v => v.Url)
            .NotEmpty()
            .MaximumLength(2048)
            .Must(url => WebhookUrlPolicy.IsStructurallyValid(url))
            .WithMessage(
                "Webhook URL must be a valid HTTPS URL (localhost and loopback addresses are not allowed)."
            );
        RuleFor(v => v.Description).MaximumLength(500).When(v => v.Description != null);
        RuleFor(v => v.Events)
            .NotNull()
            .NotEmpty()
            .Must(events =>
                events.Length <= 50
                && events.All(e => !string.IsNullOrWhiteSpace(e) && e.Trim().Length <= 200)
            )
            .WithMessage("Between 1 and 50 non-empty webhook event types are required.")
            .When(v => !v.SubscribeAllEvents);
        RuleFor(v => v.Scope)
            .NotEmpty()
            .Must(scope => CreateWebhookSubscriptionCommandHandler.TryParseScope(scope, out _))
            .WithMessage(
                "Webhook scope must be tenant_only, tenant_with_children, platform_only, or all_tenants."
            );
        RuleFor(v => v.MaxRetries).InclusiveBetween(0, 10);
        RuleFor(v => v.MaxConsecutiveFailures).InclusiveBetween(0, 100);
        RuleFor(v => v.Name).MaximumLength(100).When(v => v.Name != null);
        RuleFor(v => v.Environment)
            .Must(env => WebhookEnvironmentExtensions.TryParseStrict(env, out _))
            .WithMessage("Environment must be Production, Staging, or Development.")
            .When(v => v.Environment is not null);
        RuleFor(v => v.UseCase)
            .Must(v => WebhookMetadataAllowlist.IsValidUseCase(WebhookMetadataAllowlist.NormalizeOptional(v)))
            .WithMessage("Invalid webhook use case.")
            .When(v => v.UseCase != null);
        RuleFor(v => v.IconKey)
            .Must(v => WebhookMetadataAllowlist.IsValidIconKey(WebhookMetadataAllowlist.NormalizeOptional(v)))
            .WithMessage("Invalid webhook icon key.")
            .When(v => v.IconKey != null);
        RuleFor(v => v.IconColor)
            .Must(v => WebhookMetadataAllowlist.IsValidIconColor(WebhookMetadataAllowlist.NormalizeOptional(v)))
            .WithMessage("Invalid webhook icon color.")
            .When(v => v.IconColor != null);
        RuleFor(v => v.TimeoutSeconds)
            .InclusiveBetween(
                WebhookSubscriptionPolicy.MinTimeoutSeconds,
                WebhookSubscriptionPolicy.MaxTimeoutSeconds
            );
        RuleFor(v => v.RetryBackoffStrategy)
            .Must(s => WebhookRetryBackoffStrategyExtensions.TryParseStrict(s, out _))
            .WithMessage("RetryBackoffStrategy must be Exponential, Linear, or Fixed.");
        RuleFor(v => v.InitialRetryDelaySeconds)
            .InclusiveBetween(
                WebhookSubscriptionPolicy.MinInitialRetryDelaySeconds,
                WebhookSubscriptionPolicy.MaxInitialRetryDelaySeconds
            );
        RuleFor(v => v.MaxRetryDelaySeconds)
            .InclusiveBetween(
                WebhookSubscriptionPolicy.MinMaxRetryDelaySeconds,
                WebhookSubscriptionPolicy.MaxMaxRetryDelaySeconds
            )
            .GreaterThanOrEqualTo(v => v.InitialRetryDelaySeconds)
            .WithMessage("MaxRetryDelaySeconds must be greater than or equal to InitialRetryDelaySeconds.");
        RuleFor(v => v.Tags)
            .Must(tags => WebhookMetadataAllowlist.TryNormalizeTags(tags, out _, out _))
            .WithMessage(
                $"At most {WebhookMetadataAllowlist.MaxTags} distinct lowercase ASCII tags (max {WebhookMetadataAllowlist.MaxTagLength} chars, matching ^[a-z0-9][a-z0-9._-]*$) are allowed."
            )
            .When(v => v.Tags != null);
        RuleFor(v => v.AlertFailureRatePercent)
            .InclusiveBetween(
                WebhookSubscriptionPolicy.MinAlertFailureRatePercent,
                WebhookSubscriptionPolicy.MaxAlertFailureRatePercent
            );
        RuleFor(v => v.AlertWindowMinutes)
            .InclusiveBetween(
                WebhookSubscriptionPolicy.MinAlertWindowMinutes,
                WebhookSubscriptionPolicy.MaxAlertWindowMinutes
            );
    }
}

public sealed class UpdateWebhookSubscriptionCommandValidator
    : AbstractValidator<UpdateWebhookSubscriptionCommand>
{
    public UpdateWebhookSubscriptionCommandValidator()
    {
        RuleFor(v => v.Id).NotEmpty();
        RuleFor(v => v.Url)
            .MaximumLength(2048)
            .Must(url => WebhookUrlPolicy.IsStructurallyValid(url))
            .WithMessage(
                "Webhook URL must be a valid HTTPS URL (localhost and loopback addresses are not allowed)."
            )
            .When(v => v.Url != null);
        RuleFor(v => v.Description).MaximumLength(500).When(v => v.Description != null);
        RuleFor(v => v.Events)
            .Must(events =>
                events is { Length: > 0 and <= 50 }
                && events.All(e => !string.IsNullOrWhiteSpace(e) && e.Trim().Length <= 200)
            )
            .WithMessage("Between 1 and 50 non-empty webhook event types are required.")
            .When(v => v.Events != null && v.SubscribeAllEvents != true);
        RuleFor(v => v.Scope)
            .Must(scope => CreateWebhookSubscriptionCommandHandler.TryParseScope(scope, out _))
            .WithMessage(
                "Webhook scope must be tenant_only, tenant_with_children, platform_only, or all_tenants."
            )
            .When(v => v.Scope != null);
        RuleFor(v => v.MaxRetries)
            .InclusiveBetween(0, 10)
            .When(v => v.MaxRetries.HasValue);
        RuleFor(v => v.MaxConsecutiveFailures)
            .InclusiveBetween(0, 100)
            .When(v => v.MaxConsecutiveFailures.HasValue);
        RuleFor(v => v.Name).MaximumLength(100).When(v => v.Name != null);
        RuleFor(v => v.UseCase)
            .Must(v => WebhookMetadataAllowlist.IsValidUseCase(WebhookMetadataAllowlist.NormalizeOptional(v)))
            .WithMessage("Invalid webhook use case.")
            .When(v => v.UseCase != null);
        RuleFor(v => v.IconKey)
            .Must(v => WebhookMetadataAllowlist.IsValidIconKey(WebhookMetadataAllowlist.NormalizeOptional(v)))
            .WithMessage("Invalid webhook icon key.")
            .When(v => v.IconKey != null);
        RuleFor(v => v.IconColor)
            .Must(v => WebhookMetadataAllowlist.IsValidIconColor(WebhookMetadataAllowlist.NormalizeOptional(v)))
            .WithMessage("Invalid webhook icon color.")
            .When(v => v.IconColor != null);
        RuleFor(v => v.TimeoutSeconds)
            .InclusiveBetween(
                WebhookSubscriptionPolicy.MinTimeoutSeconds,
                WebhookSubscriptionPolicy.MaxTimeoutSeconds
            )
            .When(v => v.TimeoutSeconds.HasValue);
        RuleFor(v => v.RetryBackoffStrategy)
            .Must(s => WebhookRetryBackoffStrategyExtensions.TryParseStrict(s, out _))
            .WithMessage("RetryBackoffStrategy must be Exponential, Linear, or Fixed.")
            .When(v => v.RetryBackoffStrategy is not null);
        RuleFor(v => v.InitialRetryDelaySeconds)
            .InclusiveBetween(
                WebhookSubscriptionPolicy.MinInitialRetryDelaySeconds,
                WebhookSubscriptionPolicy.MaxInitialRetryDelaySeconds
            )
            .When(v => v.InitialRetryDelaySeconds.HasValue);
        RuleFor(v => v.MaxRetryDelaySeconds)
            .InclusiveBetween(
                WebhookSubscriptionPolicy.MinMaxRetryDelaySeconds,
                WebhookSubscriptionPolicy.MaxMaxRetryDelaySeconds
            )
            .When(v => v.MaxRetryDelaySeconds.HasValue);
        RuleFor(v => v.MaxRetryDelaySeconds)
            .GreaterThanOrEqualTo(v => v.InitialRetryDelaySeconds!.Value)
            .WithMessage("MaxRetryDelaySeconds must be greater than or equal to InitialRetryDelaySeconds.")
            .When(v => v.MaxRetryDelaySeconds.HasValue && v.InitialRetryDelaySeconds.HasValue);
        RuleFor(v => v.Tags)
            .Must(tags => WebhookMetadataAllowlist.TryNormalizeTags(tags, out _, out _))
            .WithMessage(
                $"At most {WebhookMetadataAllowlist.MaxTags} distinct lowercase ASCII tags (max {WebhookMetadataAllowlist.MaxTagLength} chars, matching ^[a-z0-9][a-z0-9._-]*$) are allowed."
            )
            .When(v => v.Tags != null);
        RuleFor(v => v.AlertFailureRatePercent)
            .InclusiveBetween(
                WebhookSubscriptionPolicy.MinAlertFailureRatePercent,
                WebhookSubscriptionPolicy.MaxAlertFailureRatePercent
            )
            .When(v => v.AlertFailureRatePercent.HasValue);
        RuleFor(v => v.AlertWindowMinutes)
            .InclusiveBetween(
                WebhookSubscriptionPolicy.MinAlertWindowMinutes,
                WebhookSubscriptionPolicy.MaxAlertWindowMinutes
            )
            .When(v => v.AlertWindowMinutes.HasValue);
    }
}
