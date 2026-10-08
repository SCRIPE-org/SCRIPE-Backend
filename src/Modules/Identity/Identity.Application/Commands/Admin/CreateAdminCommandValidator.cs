using Core.Application.Localization;
using FluentValidation;

namespace Identity.Application.Commands.Admin;

/// <summary>
/// Validator for CreateAdminCommand.
/// </summary>
public sealed class CreateAdminCommandValidator : AbstractValidator<CreateAdminCommand>
{
    public CreateAdminCommandValidator()
    {
            // Specific rules were not generated
    }
}
