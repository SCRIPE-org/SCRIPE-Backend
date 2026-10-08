using Core.Application.Localization;
using Core.Domain.Enums;
using Entitlements.Application.Commands.Subscriptions.ConvertTrial;
using Entitlements.Domain.Entities;
using FluentValidation;

namespace Entitlements.Application.Commands.Subscriptions.ConvertTrial;

/// <summary>
/// Validator for ConvertTrialCommand.
/// </summary>
public sealed class ConvertTrialCommandValidator : AbstractValidator<ConvertTrialCommand>
{
    public ConvertTrialCommandValidator()
    {
            RuleFor(v => v.TenantId).NotEmpty();
    }
}
