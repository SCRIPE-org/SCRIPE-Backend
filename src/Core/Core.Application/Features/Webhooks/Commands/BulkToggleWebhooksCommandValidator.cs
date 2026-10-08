using FluentValidation;

namespace Core.Application.Features.Webhooks.Commands;

/// <summary>
/// Validator for BulkToggleWebhooksCommandValidator.
/// </summary>
public sealed class BulkToggleWebhooksCommandValidator : AbstractValidator<BulkToggleWebhooksCommand>
{
    public BulkToggleWebhooksCommandValidator()
    {
            RuleFor(v => v.IsActive).NotNull();
        }
}
