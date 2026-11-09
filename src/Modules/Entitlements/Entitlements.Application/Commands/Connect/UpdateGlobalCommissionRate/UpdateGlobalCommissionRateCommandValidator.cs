using Core.Application.Localization;
using Entitlements.Application.Commands.Connect.UpdateGlobalCommissionRate;
using FluentValidation;

namespace Entitlements.Application.Commands.Connect.UpdateGlobalCommissionRate;

/// <summary>
/// Validator for UpdateGlobalCommissionRateCommand.
/// </summary>
public sealed class UpdateGlobalCommissionRateCommandValidator
    : AbstractValidator<UpdateGlobalCommissionRateCommand>
{
    public UpdateGlobalCommissionRateCommandValidator()
    {
        // Specific rules were not generated
    }
}
