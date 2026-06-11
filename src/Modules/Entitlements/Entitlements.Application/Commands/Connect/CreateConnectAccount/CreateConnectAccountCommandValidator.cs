using Entitlements.Application.Commands.Connect.CreateConnectAccount;
using Core.Application.Localization;
using FluentValidation;

namespace Entitlements.Application.Commands.Connect.CreateConnectAccount;

/// <summary>
/// Validates CreateConnectAccountCommand.
/// OWASP: Input validation (A03:2021)
/// ASVS: V5.1 Input Validation Requirements
/// </summary>
public sealed class CreateConnectAccountCommandValidator : AbstractValidator<CreateConnectAccountCommand>
{
    public CreateConnectAccountCommandValidator(ILocalizer l)
    {
        RuleFor(x => x.TenantId)
            .NotEmpty()
            .WithMessage(l["validation.required", new { field = l["fields.tenantId"] }]);
    }
}
