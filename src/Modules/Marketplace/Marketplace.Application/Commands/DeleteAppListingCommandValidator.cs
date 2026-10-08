using FluentValidation;

namespace Marketplace.Application.Commands;

/// <summary>
/// Validator for DeleteAppListingCommandValidator.
/// </summary>
public sealed class DeleteAppListingCommandValidator : AbstractValidator<DeleteAppListingCommand>
{
    public DeleteAppListingCommandValidator()
    {
            RuleFor(v => v.Id).NotEmpty();
        }
}
