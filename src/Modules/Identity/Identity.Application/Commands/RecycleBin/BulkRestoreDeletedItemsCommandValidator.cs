using FluentValidation;

namespace Identity.Application.Commands.RecycleBin;

/// <summary>
/// Validator for BulkRestoreDeletedItemsCommand.
/// </summary>
public sealed class BulkRestoreDeletedItemsCommandValidator
    : AbstractValidator<BulkRestoreDeletedItemsCommand>
{
    /// <summary>
    /// Initializes a new instance of the <see cref="BulkRestoreDeletedItemsCommandValidator"/> class.
    /// </summary>
    public BulkRestoreDeletedItemsCommandValidator()
    {
        RuleFor(v => v.Items).NotNull();
    }
}
