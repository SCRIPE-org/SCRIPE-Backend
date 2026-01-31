using FluentValidation;

namespace Identity.Application.Commands.Tenant;

public class CreateTenantCommandValidator : AbstractValidator<CreateTenantCommand>
{
    public CreateTenantCommandValidator()
    {
        RuleFor(v => v.Name)
            .NotEmpty().WithMessage("Tenant Name is required")
            .MaximumLength(200).WithMessage("Tenant Name must not exceed 200 characters");

        RuleFor(v => v.Code)
            .NotEmpty().WithMessage("Tenant Code is required")
            .MaximumLength(50).WithMessage("Tenant Code must not exceed 50 characters")
            .Matches("^[a-zA-Z0-9_-]+$").WithMessage("Tenant Code can only contain letters, numbers, underscores, and dashes");
    }
}
