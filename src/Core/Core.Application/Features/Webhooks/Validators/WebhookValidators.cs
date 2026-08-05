using System.Text.RegularExpressions;
using Core.Application.Features.Webhooks.Commands;
using FluentValidation;

// WebhookUrlPolicy lives directly in Core.Application.Features.Webhooks; a nested
// namespace does not automatically see its parent's members in C#.
using Core.Application.Features.Webhooks;

namespace Core.Application.Features.Webhooks.Validators;

/// <summary>
/// Validates CreateWebhookSubscriptionCommand inputs.
/// Replaces manual if-checks in the handler with standard FluentValidation pipeline.
/// </summary>
public class CreateWebhookSubscriptionValidator : AbstractValidator<CreateWebhookSubscriptionCommand>
{
    /// <summary>
    /// Regex for safe event type format: lowercase alphanumeric with dots/underscores.
    /// Examples: "admin.created", "subscription.trial_ending"
    /// </summary>
    private static readonly Regex EventKeyPattern = new(@"^[a-z][a-z0-9._]{1,99}$", RegexOptions.Compiled);

    public CreateWebhookSubscriptionValidator()
    {
        RuleFor(x => x.Url)
            .NotEmpty().WithMessage("Webhook URL is required.")
            .Must(BeValidHttpUrl).WithMessage(
                "Webhook URL must be a valid HTTPS URL (localhost and loopback addresses are not allowed)."
            )
            .MaximumLength(2048);

        RuleFor(x => x.Description)
            .MaximumLength(500).WithMessage("Description must not exceed 500 characters.");

        RuleFor(x => x.Events)
            .NotEmpty().WithMessage("At least one event type must be selected.");

        RuleForEach(x => x.Events)
            .Must(e => EventKeyPattern.IsMatch(e ?? ""))
            .WithMessage("Event type '{PropertyValue}' is not a valid format. Use lowercase with dots (e.g., 'admin.created').");

        RuleFor(x => x.MaxRetries)
            .InclusiveBetween(0, 10).WithMessage("Max retries must be between 0 and 10.");

        RuleFor(x => x.MaxConsecutiveFailures)
            .InclusiveBetween(1, 100).WithMessage("Max consecutive failures must be between 1 and 100.");
    }

    private static bool BeValidHttpUrl(string url) => WebhookUrlPolicy.IsStructurallyValid(url);
}

/// <summary>
/// Validates UpdateWebhookSubscriptionCommand inputs.
/// </summary>
public class UpdateWebhookSubscriptionValidator : AbstractValidator<UpdateWebhookSubscriptionCommand>
{
    private static readonly Regex EventKeyPattern = new(@"^[a-z][a-z0-9._]{1,99}$", RegexOptions.Compiled);

    public UpdateWebhookSubscriptionValidator()
    {
        RuleFor(x => x.Id)
            .NotEmpty().WithMessage("Webhook ID is required.");

        When(x => x.Url is not null, () =>
        {
            RuleFor(x => x.Url!)
                .Must(BeValidHttpUrl).WithMessage(
                    "Webhook URL must be a valid HTTPS URL (localhost and loopback addresses are not allowed)."
                )
                .MaximumLength(2048);
        });

        RuleFor(x => x.Description)
            .MaximumLength(500).WithMessage("Description must not exceed 500 characters.");

        When(x => x.Events is not null, () =>
        {
            RuleFor(x => x.Events!)
                .NotEmpty().WithMessage("At least one event type must be selected.");

            RuleForEach(x => x.Events!)
                .Must(e => EventKeyPattern.IsMatch(e ?? ""))
                .WithMessage("Event type '{PropertyValue}' is not a valid format.");
        });

        When(x => x.MaxRetries.HasValue, () =>
        {
            RuleFor(x => x.MaxRetries!.Value)
                .InclusiveBetween(0, 10).WithMessage("Max retries must be between 0 and 10.");
        });

        When(x => x.MaxConsecutiveFailures.HasValue, () =>
        {
            RuleFor(x => x.MaxConsecutiveFailures!.Value)
                .InclusiveBetween(1, 100).WithMessage("Max consecutive failures must be between 1 and 100.");
        });
    }

    private static bool BeValidHttpUrl(string url) => WebhookUrlPolicy.IsStructurallyValid(url);
}
