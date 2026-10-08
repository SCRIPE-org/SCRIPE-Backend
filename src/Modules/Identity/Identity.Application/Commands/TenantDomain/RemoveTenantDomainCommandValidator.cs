using FluentValidation;

namespace Identity.Application.Commands.TenantDomain;

/// <summary>
/// Validator for RemoveTenantDomainCommand.
/// </summary>
public sealed class RemoveTenantDomainCommandValidator : AbstractValidator<RemoveTenantDomainCommand>
{
    public RemoveTenantDomainCommandValidator()
    {
            RuleFor(v => v.TenantId).NotEmpty();
            RuleFor(v => v.DomainId).NotEmpty();
    }
}
