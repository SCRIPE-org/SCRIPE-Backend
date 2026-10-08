using FluentValidation;

namespace Entitlements.Application.Commands.Connect.SyncMyAccount;

/// <summary>
/// Validator for SyncMyAccountCommand.
/// </summary>
public sealed class SyncMyAccountCommandValidator : AbstractValidator<SyncMyAccountCommand>
{
    public SyncMyAccountCommandValidator()
    {
            RuleFor(v => v.TenantId).NotEmpty();
    }
}
