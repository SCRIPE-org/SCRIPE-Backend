using FluentValidation;

namespace Identity.Application.Commands.UserGroup;

/// <summary>
/// Validator for AddMembersToGroupCommand.
/// </summary>
public sealed class AddMembersToGroupCommandValidator : AbstractValidator<AddMembersToGroupCommand>
{
    /// <summary>
    /// Initializes a new instance of the <see cref="AddMembersToGroupCommandValidator"/> class.
    /// </summary>
    public AddMembersToGroupCommandValidator()
    {
        RuleFor(v => v.GroupId).NotEmpty();
        RuleFor(v => v.AdminIds).NotEmpty();
    }
}
