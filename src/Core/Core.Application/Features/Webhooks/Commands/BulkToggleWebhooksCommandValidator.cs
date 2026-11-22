using FluentValidation;

namespace Core.Application.Features.Webhooks.Commands;

/// <summary>
/// Validator for BulkToggleWebhooksCommand.
/// </summary>
public sealed class BulkToggleWebhooksCommandValidator
    : AbstractValidator<BulkToggleWebhooksCommand>
{
    public BulkToggleWebhooksCommandValidator()
    {
        // Specific rules were not generated
    }
}
