using FluentValidation;

namespace Identity.Application.Commands.TenantDomain;

/// <summary>
/// Validator for RemoveTenantDomainCommand.
/// </summary>
public sealed class RemoveTenantDomainCommandValidator
    : AbstractValidator<RemoveTenantDomainCommand>
{
    /// <summary>
    /// Initializes a new instance of the <see cref="RemoveTenantDomainCommandValidator"/> class.
    /// </summary>
    public RemoveTenantDomainCommandValidator()
    {
        RuleFor(v => v.TenantId).NotEmpty();
        RuleFor(v => v.DomainId).NotEmpty();
    }
}
