using Core.Application.Localization;
using FluentValidation;

namespace Identity.Application.Commands.Tenant;

/// <summary>
/// Validator for CreateTenantCommand.
/// </summary>
public sealed class CreateTenantCommandValidator : AbstractValidator<CreateTenantCommand>
{
    /// <summary>
    /// Initializes a new instance of the <see cref="CreateTenantCommandValidator"/> class.
    /// </summary>
    public CreateTenantCommandValidator()
    {
        RuleFor(v => v.Name).NotEmpty().MaximumLength(200);
        RuleFor(v => v.Code).NotEmpty().MaximumLength(200);
        RuleFor(v => v.Description).MaximumLength(2000).When(v => v.Description != null);
        RuleFor(v => v.Address).MaximumLength(200).When(v => v.Address != null);
        RuleFor(v => v.UserEmail).NotEmpty().MaximumLength(200);
        RuleFor(v => v.OperationalUsername).MaximumLength(200).When(v => v.OperationalUsername != null);
    }
}
