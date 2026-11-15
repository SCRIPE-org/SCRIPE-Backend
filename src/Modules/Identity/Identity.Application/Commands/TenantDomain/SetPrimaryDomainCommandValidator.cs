using FluentValidation;

namespace Identity.Application.Commands.TenantDomain;

/// <summary>
/// Validator for SetPrimaryDomainCommand.
/// </summary>
public sealed class SetPrimaryDomainCommandValidator : AbstractValidator<SetPrimaryDomainCommand>
{
    /// <summary>
    /// Initializes a new instance of the <see cref="SetPrimaryDomainCommandValidator"/> class.
    /// </summary>
    public SetPrimaryDomainCommandValidator()
    {
        RuleFor(v => v.TenantId).NotEmpty();
        RuleFor(v => v.DomainId).NotEmpty();
    }
}
