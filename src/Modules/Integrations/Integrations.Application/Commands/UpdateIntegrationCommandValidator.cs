using FluentValidation;

namespace Integrations.Application.Commands;

/// <summary>
/// Validator for UpdateIntegrationCommand.
/// </summary>
public sealed class UpdateIntegrationCommandValidator : AbstractValidator<UpdateIntegrationCommand>
{
    public UpdateIntegrationCommandValidator()
    {
            RuleFor(v => v.Id).NotEmpty();
            RuleFor(v => v.Name).NotEmpty().MaximumLength(200);
            RuleFor(v => v.Description).MaximumLength(2000).When(v => v.Description != null);
    }
}
