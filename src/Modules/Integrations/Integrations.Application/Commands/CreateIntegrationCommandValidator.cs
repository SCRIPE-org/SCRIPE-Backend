using FluentValidation;

namespace Integrations.Application.Commands;

/// <summary>
/// Validator for CreateIntegrationCommandValidator.
/// </summary>
public sealed class CreateIntegrationCommandValidator : AbstractValidator<CreateIntegrationCommand>
{
    public CreateIntegrationCommandValidator()
    {
            RuleFor(v => v.Name).NotEmpty().MaximumLength(200);
            RuleFor(v => v.Description).MaximumLength(200);
        }
}
