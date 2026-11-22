using FluentValidation;

namespace Entitlements.Application.Commands.Connect.SyncCurrentTenantConnectAccount;

/// <summary>
/// Validator for SyncCurrentTenantConnectAccountCommand.
/// </summary>
public sealed class SyncCurrentTenantConnectAccountCommandValidator
    : AbstractValidator<SyncCurrentTenantConnectAccountCommand>
{
    public SyncCurrentTenantConnectAccountCommandValidator()
    {
        RuleFor(v => v.TenantId).NotEmpty();
    }
}
