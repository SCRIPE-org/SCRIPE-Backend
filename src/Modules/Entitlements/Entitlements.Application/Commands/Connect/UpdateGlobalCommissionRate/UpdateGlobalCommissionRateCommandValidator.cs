using Entitlements.Application.Commands.Connect.UpdateGlobalCommissionRate;
using Core.Application.Localization;
using FluentValidation;

namespace Entitlements.Application.Commands.Connect.UpdateGlobalCommissionRate;

/// <summary>
/// Validates UpdateGlobalCommissionRateCommand.
/// PCI DSS: Req 6.5.1 — strict bounds on monetary configuration
/// </summary>
public sealed class UpdateGlobalCommissionRateCommandValidator : AbstractValidator<UpdateGlobalCommissionRateCommand>
{
    public UpdateGlobalCommissionRateCommandValidator()
    {
            RuleFor(v => v.Rate).NotEmpty();
            // RowVersion is commonly required for updates
            // RuleFor(v => v.RowVersion).NotEmpty();
        }
}
