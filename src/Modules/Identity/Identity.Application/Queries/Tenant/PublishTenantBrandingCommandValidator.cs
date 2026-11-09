using FluentValidation;

namespace Identity.Application.Queries.Tenant;

/// <summary>
/// Validator for PublishTenantBrandingCommand.
/// </summary>
public sealed class PublishTenantBrandingCommandValidator
    : AbstractValidator<PublishTenantBrandingCommand>
{
    public PublishTenantBrandingCommandValidator()
    {
        // Specific rules were not generated
    }
}
