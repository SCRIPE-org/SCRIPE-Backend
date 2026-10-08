using FluentValidation;

namespace Identity.Application.Commands.UserGroup;

/// <summary>
/// Validator for RemoveMemberFromGroupCommand.
/// </summary>
public sealed class RemoveMemberFromGroupCommandValidator : AbstractValidator<RemoveMemberFromGroupCommand>
{
    public RemoveMemberFromGroupCommandValidator()
    {
            RuleFor(v => v.GroupId).NotEmpty();
            RuleFor(v => v.AdminId).NotEmpty();
    }
}
