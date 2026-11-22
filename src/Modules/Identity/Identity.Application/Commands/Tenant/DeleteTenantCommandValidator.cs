using FluentValidation;

namespace Identity.Application.Commands.Tenant;

/// <summary>
/// Validator for DeleteTenantCommand.
/// </summary>
public sealed class DeleteTenantCommandValidator : AbstractValidator<DeleteTenantCommand>
{
    /// <summary>
    /// Initializes a new instance of the <see cref="DeleteTenantCommandValidator"/> class.
    /// </summary>
    public DeleteTenantCommandValidator()
    {
        RuleFor(v => v.Id).NotEmpty();
    }
}
