using FluentValidation;

namespace Marketplace.Application.Commands;

/// <summary>
/// Validator for PublishAppListingCommandValidator.
/// </summary>
public sealed class PublishAppListingCommandValidator : AbstractValidator<PublishAppListingCommand>
{
    public PublishAppListingCommandValidator()
    {
            RuleFor(v => v.Id).NotEmpty();
        }
}
