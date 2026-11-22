using FluentValidation;

namespace Identity.Application.Commands.Tenant;

/// <summary>
/// Validator for PublishTenantBrandingCommand.
/// </summary>
public sealed class PublishTenantBrandingCommandValidator
    : AbstractValidator<PublishTenantBrandingCommand>
{
    /// <summary>
    /// Initializes a new instance of the <see cref="PublishTenantBrandingCommandValidator"/> class.
    /// </summary>
    public PublishTenantBrandingCommandValidator()
    {
        // Specific rules were not generated
    }
}
