using FluentValidation;

namespace Identity.Application.Commands.TenantDomain;

/// <summary>
/// Validator for VerifyTenantDomainCommand.
/// </summary>
public sealed class VerifyTenantDomainCommandValidator : AbstractValidator<VerifyTenantDomainCommand>
{
    public VerifyTenantDomainCommandValidator()
    {
            RuleFor(v => v.TenantId).NotEmpty();
            RuleFor(v => v.DomainId).NotEmpty();
    }
}
