using FluentValidation;

namespace Identity.Application.Commands.TenantDomain;

/// <summary>
/// Validator for UpdateTenantDomainCommandValidator.
/// </summary>
public sealed class UpdateTenantDomainCommandValidator : AbstractValidator<UpdateTenantDomainCommand>
{
    public UpdateTenantDomainCommandValidator()
    {
            RuleFor(v => v.TenantId).NotEmpty().MaximumLength(200);
            RuleFor(v => v.DomainId).NotEmpty().MaximumLength(200);
            RuleFor(v => v.RowVersion).NotNull();
            RuleFor(v => v.null).NotNull();
            RuleFor(v => v.null).NotNull();
            // RowVersion is commonly required for updates
            // RuleFor(v => v.RowVersion).NotEmpty();
        }
}
