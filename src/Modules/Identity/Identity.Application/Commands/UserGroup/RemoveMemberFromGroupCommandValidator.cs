using FluentValidation;

namespace Identity.Application.Commands.UserGroup;

/// <summary>
/// Validator for RemoveMemberFromGroupCommand.
/// </summary>
public sealed class RemoveMemberFromGroupCommandValidator
    : AbstractValidator<RemoveMemberFromGroupCommand>
{
    /// <summary>
    /// Initializes a new instance of the <see cref="RemoveMemberFromGroupCommandValidator"/> class.
    /// </summary>
    public RemoveMemberFromGroupCommandValidator()
    {
        RuleFor(v => v.GroupId).NotEmpty();
        RuleFor(v => v.AdminId).NotEmpty();
    }
}
