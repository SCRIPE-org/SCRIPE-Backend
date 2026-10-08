using FluentValidation;

namespace Identity.Application.Commands.UserGroup;

/// <summary>
/// Validator for AddMembersToGroupCommand.
/// </summary>
public sealed class AddMembersToGroupCommandValidator : AbstractValidator<AddMembersToGroupCommand>
{
    public AddMembersToGroupCommandValidator()
    {
            RuleFor(v => v.GroupId).NotEmpty();
            RuleFor(v => v.AdminIds).NotEmpty();
    }
}
