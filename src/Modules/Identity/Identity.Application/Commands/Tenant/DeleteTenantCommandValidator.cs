using FluentValidation;

namespace Identity.Application.Commands.Tenant;

/// <summary>
/// Validator for DeleteTenantCommand.
/// </summary>
public sealed class DeleteTenantCommandValidator : AbstractValidator<DeleteTenantCommand>
{
    public DeleteTenantCommandValidator()
    {
            RuleFor(v => v.Id).NotEmpty();
    }
}
