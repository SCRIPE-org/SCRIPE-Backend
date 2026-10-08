using FluentValidation;

namespace Marketplace.Application.Commands;

/// <summary>
/// Validator for UnpublishAppListingCommandValidator.
/// </summary>
public sealed class UnpublishAppListingCommandValidator : AbstractValidator<UnpublishAppListingCommand>
{
    public UnpublishAppListingCommandValidator()
    {
            RuleFor(v => v.Id).NotEmpty();
        }
}
