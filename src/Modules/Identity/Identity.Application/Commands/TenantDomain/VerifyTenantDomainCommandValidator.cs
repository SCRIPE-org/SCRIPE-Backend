using FluentValidation;

namespace Identity.Application.Commands.TenantDomain;

/// <summary>
/// Validator for VerifyTenantDomainCommandValidator.
/// </summary>
public sealed class VerifyTenantDomainCommandValidator : AbstractValidator<VerifyTenantDomainCommand>
{
    public VerifyTenantDomainCommandValidator()
    {
            RuleFor(v => v.TenantId).NotEmpty().MaximumLength(200);
            RuleFor(v => v.DomainId).NotEmpty().MaximumLength(200);
        }
}
