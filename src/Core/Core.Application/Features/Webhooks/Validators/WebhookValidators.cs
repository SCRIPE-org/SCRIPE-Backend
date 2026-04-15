using Core.Application.Features.Webhooks.Commands;
using FluentValidation;

namespace Core.Application.Features.Webhooks.Validators;

/// <summary>
/// Validates CreateWebhookSubscriptionCommand inputs.
/// Replaces manual if-checks in the handler with standard FluentValidation pipeline.
/// </summary>
public class CreateWebhookSubscriptionValidator : AbstractValidator<CreateWebhookSubscriptionCommand>
{
    public CreateWebhookSubscriptionValidator()
    {
        RuleFor(x => x.Url)
            .NotEmpty().WithMessage("Webhook URL is required.")
            .Must(BeValidHttpUrl).WithMessage("Webhook URL must be a valid HTTP or HTTPS URL.")
            .MaximumLength(2048);

        RuleFor(x => x.Events)
            .NotEmpty().WithMessage("At least one event type must be selected.");

        RuleFor(x => x.MaxRetries)
            .InclusiveBetween(0, 10).WithMessage("Max retries must be between 0 and 10.");

        RuleFor(x => x.MaxConsecutiveFailures)
            .InclusiveBetween(1, 100).WithMessage("Max consecutive failures must be between 1 and 100.");
    }

    private static bool BeValidHttpUrl(string url) =>
        Uri.TryCreate(url, UriKind.Absolute, out var uri)
        && (uri.Scheme == "https" || uri.Scheme == "http");
}

/// <summary>
/// Validates UpdateWebhookSubscriptionCommand inputs.
/// </summary>
public class UpdateWebhookSubscriptionValidator : AbstractValidator<UpdateWebhookSubscriptionCommand>
{
    public UpdateWebhookSubscriptionValidator()
    {
        RuleFor(x => x.Id)
            .NotEmpty().WithMessage("Webhook ID is required.");

        When(x => x.Url is not null, () =>
        {
            RuleFor(x => x.Url!)
                .Must(BeValidHttpUrl).WithMessage("Webhook URL must be a valid HTTP or HTTPS URL.")
                .MaximumLength(2048);
        });

        When(x => x.Events is not null, () =>
        {
            RuleFor(x => x.Events!)
                .NotEmpty().WithMessage("At least one event type must be selected.");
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

    private static bool BeValidHttpUrl(string url) =>
        Uri.TryCreate(url, UriKind.Absolute, out var uri)
        && (uri.Scheme == "https" || uri.Scheme == "http");
}
