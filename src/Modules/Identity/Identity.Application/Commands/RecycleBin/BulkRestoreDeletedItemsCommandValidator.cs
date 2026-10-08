using FluentValidation;

namespace Identity.Application.Commands.RecycleBin;

/// <summary>
/// Validator for BulkRestoreDeletedItemsCommandValidator.
/// </summary>
public sealed class BulkRestoreDeletedItemsCommandValidator : AbstractValidator<BulkRestoreDeletedItemsCommand>
{
    public BulkRestoreDeletedItemsCommandValidator()
    {
        // No validation rules necessary for this internal or saga command
    }
}

