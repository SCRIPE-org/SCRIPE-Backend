using FluentValidation;

namespace Identity.Application.Commands.Tenant;

/// <summary>
/// Validator for DiscardDraftBrandingCommand.
/// </summary>
public sealed class DiscardDraftBrandingCommandValidator
    : AbstractValidator<DiscardDraftBrandingCommand>
{
    /// <summary>
    /// Initializes a new instance of the <see cref="DiscardDraftBrandingCommandValidator"/> class.
    /// </summary>
    public DiscardDraftBrandingCommandValidator()
    {
        // Specific rules were not generated
    }
}
