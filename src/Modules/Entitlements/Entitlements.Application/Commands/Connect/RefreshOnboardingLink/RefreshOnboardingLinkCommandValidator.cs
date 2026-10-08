using Core.Application.Localization;
using Entitlements.Application.Commands.Connect.RefreshOnboardingLink;
using FluentValidation;

namespace Entitlements.Application.Commands.Connect.RefreshOnboardingLink;

/// <summary>
/// Validator for RefreshOnboardingLinkCommand.
/// </summary>
public sealed class RefreshOnboardingLinkCommandValidator : AbstractValidator<RefreshOnboardingLinkCommand>
{
    public RefreshOnboardingLinkCommandValidator()
    {
            RuleFor(v => v.TenantId).NotEmpty();
    }
}
