using FluentValidation;

namespace Identity.Application.Queries.Tenant;

/// <summary>
/// Validator for DiscardDraftBrandingCommandValidator.
/// </summary>
public sealed class DiscardDraftBrandingCommandValidator : AbstractValidator<DiscardDraftBrandingCommand>
{
    public DiscardDraftBrandingCommandValidator()
    {
        // No properties to validate
    }
}
