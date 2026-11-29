using Core.Application.Localization;
using Entitlements.Application.Commands.Connect.CreateConnectAccount;
using FluentValidation;

namespace Entitlements.Application.Commands.Connect.CreateConnectAccount;

/// <summary>
/// Validator for CreateConnectAccountCommand.
/// </summary>
public sealed class CreateConnectAccountCommandValidator
    : AbstractValidator<CreateConnectAccountCommand>
{
    public CreateConnectAccountCommandValidator()
    {
        RuleFor(v => v.TenantId).NotEmpty();
    }
}
