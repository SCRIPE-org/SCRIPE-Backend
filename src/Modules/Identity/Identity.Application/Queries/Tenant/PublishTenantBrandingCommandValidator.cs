using FluentValidation;

namespace Identity.Application.Queries.Tenant;

/// <summary>
/// Validator for PublishTenantBrandingCommandValidator.
/// </summary>
public sealed class PublishTenantBrandingCommandValidator : AbstractValidator<PublishTenantBrandingCommand>
{
    public PublishTenantBrandingCommandValidator()
    {
            RuleFor(v => v.ExpectedVersion).NotEmpty();
        }
}
