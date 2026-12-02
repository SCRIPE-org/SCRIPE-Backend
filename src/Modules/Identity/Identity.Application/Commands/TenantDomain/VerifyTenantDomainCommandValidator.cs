using FluentValidation;

namespace Identity.Application.Commands.TenantDomain;

/// <summary>
/// Validator for VerifyTenantDomainCommand.
/// </summary>
public sealed class VerifyTenantDomainCommandValidator
    : AbstractValidator<VerifyTenantDomainCommand>
{
    /// <summary>
    /// Initializes a new instance of the <see cref="VerifyTenantDomainCommandValidator"/> class.
    /// </summary>
    public VerifyTenantDomainCommandValidator()
    {
        RuleFor(v => v.TenantId).NotEmpty();
        RuleFor(v => v.DomainId).NotEmpty();
    }
}
