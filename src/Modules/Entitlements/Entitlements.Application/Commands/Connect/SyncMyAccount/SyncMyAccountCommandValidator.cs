using FluentValidation;

namespace Entitlements.Application.Commands.Connect.SyncMyAccount;

/// <summary>
/// Validator for SyncMyAccountCommandValidator.
/// </summary>
public sealed class SyncMyAccountCommandValidator : AbstractValidator<SyncMyAccountCommand>
{
    public SyncMyAccountCommandValidator()
    {
            RuleFor(v => v.TenantId).NotEmpty().MaximumLength(200);
        }
}
