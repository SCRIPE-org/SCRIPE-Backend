using Entitlements.Application.Commands.Connect.RefreshOnboardingLink;
using Core.Application.Localization;
using FluentValidation;

namespace Entitlements.Application.Commands.Connect.RefreshOnboardingLink;

/// <summary>
/// Validates RefreshOnboardingLinkCommand.
/// OWASP: Input validation (A03:2021)
/// </summary>
public sealed class RefreshOnboardingLinkCommandValidator : AbstractValidator<RefreshOnboardingLinkCommand>
{
    public RefreshOnboardingLinkCommandValidator(ILocalizer l)
    {
        RuleFor(x => x.TenantId)
            .NotEmpty()
            .WithMessage(l["validation.required", new { field = l["fields.tenantId"] }]);
    }
}
