using FluentValidation;

namespace Integrations.Application.Commands;

/// <summary>
/// Validator for DeleteIntegrationCommandValidator.
/// </summary>
public sealed class DeleteIntegrationCommandValidator : AbstractValidator<DeleteIntegrationCommand>
{
    public DeleteIntegrationCommandValidator()
    {
            RuleFor(v => v.Id).NotEmpty().MaximumLength(200);
        }
}
