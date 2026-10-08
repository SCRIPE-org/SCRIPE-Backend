using FluentValidation;

namespace Integrations.Application.Commands;

/// <summary>
/// Validator for DeleteIntegrationCommand.
/// </summary>
public sealed class DeleteIntegrationCommandValidator : AbstractValidator<DeleteIntegrationCommand>
{
    public DeleteIntegrationCommandValidator()
    {
            RuleFor(v => v.Id).NotEmpty();
    }
}
