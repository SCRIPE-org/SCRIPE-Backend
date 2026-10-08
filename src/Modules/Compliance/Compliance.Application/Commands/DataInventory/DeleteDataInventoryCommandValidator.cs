using FluentValidation;

namespace Compliance.Application.Commands.DataInventory;

/// <summary>
/// Validator for DeleteDataInventoryCommandValidator.
/// </summary>
public sealed class DeleteDataInventoryCommandValidator : AbstractValidator<DeleteDataInventoryCommand>
{
    public DeleteDataInventoryCommandValidator()
    {
            RuleFor(v => v.Id).NotEmpty();
        }
}
