using Core.Application.Localization;
using FluentValidation;

namespace Identity.Application.Commands.Tenant;

/// <summary>
/// Validator for UpdateTenantCommand.
/// </summary>
public sealed class UpdateTenantCommandValidator : AbstractValidator<UpdateTenantCommand>
{
    /// <summary>
    /// Initializes a new instance of the <see cref="UpdateTenantCommandValidator"/> class.
    /// </summary>
    public UpdateTenantCommandValidator()
    {
        RuleFor(v => v.Id).NotEmpty();
        RuleFor(v => v.Name).NotEmpty().MaximumLength(200);
        RuleFor(v => v.Description).MaximumLength(2000).When(v => v.Description != null);
        RuleFor(v => v.Address).MaximumLength(200).When(v => v.Address != null);
        RuleFor(v => v.CountryCode).MaximumLength(200).When(v => v.CountryCode != null);
        RuleFor(v => v.TimeZone).MaximumLength(200).When(v => v.TimeZone != null);
    }
}
