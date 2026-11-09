using FluentValidation;

namespace Identity.Application.Commands.RecycleBin;

/// <summary>
/// Validator for BulkRestoreDeletedItemsCommand.
/// </summary>
public sealed class BulkRestoreDeletedItemsCommandValidator
    : AbstractValidator<BulkRestoreDeletedItemsCommand>
{
    public BulkRestoreDeletedItemsCommandValidator()
    {
        RuleFor(v => v.Items).NotNull();
    }
}
