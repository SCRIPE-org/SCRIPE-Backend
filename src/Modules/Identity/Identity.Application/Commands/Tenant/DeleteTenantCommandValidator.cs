using FluentValidation;

namespace Identity.Application.Commands.Tenant;

/// <summary>
/// Validator for DeleteTenantCommandValidator.
/// </summary>
public sealed class DeleteTenantCommandValidator : AbstractValidator<DeleteTenantCommand>
{
    public DeleteTenantCommandValidator()
    {
            RuleFor(v => v.Id).NotEmpty().MaximumLength(200);
            RuleFor(v => v.false).NotNull();
        }
}
