using FluentValidation;

namespace Identity.Application.Commands.RecycleBin;

/// <summary>
/// Validator for RestoreDeletedItemCommandValidator.
/// </summary>
public sealed class RestoreDeletedItemCommandValidator : AbstractValidator<RestoreDeletedItemCommand>
{
    public RestoreDeletedItemCommandValidator()
    {
        // No validation rules necessary for this internal or saga command
    }
}

