using Core.Application.Localization;
using Entitlements.Application.Commands.Connect.UpdateTenantCommissionRate;
using FluentValidation;

namespace Entitlements.Application.Commands.Connect.UpdateTenantCommissionRate;

/// <summary>
/// Validator for UpdateTenantCommissionRateCommand.
/// </summary>
public sealed class UpdateTenantCommissionRateCommandValidator
    : AbstractValidator<UpdateTenantCommissionRateCommand>
{
    public UpdateTenantCommissionRateCommandValidator()
    {
        RuleFor(v => v.TenantId).NotEmpty();
    }
}
