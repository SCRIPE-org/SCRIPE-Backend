using FluentValidation;

namespace Identity.Application.Commands.UserGroup;

/// <summary>
/// Validator for AddMembersToGroupCommandValidator.
/// </summary>
public sealed class AddMembersToGroupCommandValidator : AbstractValidator<AddMembersToGroupCommand>
{
    public AddMembersToGroupCommandValidator()
    {
            RuleFor(v => v.GroupId).NotEmpty().MaximumLength(200);
            RuleFor(v => v.AdminIds).NotNull();
        }
}
