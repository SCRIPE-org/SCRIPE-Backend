using FluentValidation;

namespace Identity.Application.Commands.RecycleBin;

/// <summary>
/// Validator for RestoreDeletedItemCommand.
/// </summary>
public sealed class RestoreDeletedItemCommandValidator
    : AbstractValidator<RestoreDeletedItemCommand>
{
    /// <summary>
    /// Initializes a new instance of the <see cref="RestoreDeletedItemCommandValidator"/> class.
    /// </summary>
    public RestoreDeletedItemCommandValidator()
    {
        RuleFor(v => v.EntityType).NotEmpty().MaximumLength(200);
        RuleFor(v => v.Id).NotEmpty();
    }
}
