using Core.Application.Localization;
using FluentValidation;

namespace Identity.Application.Commands.Admin;

/// <summary>
/// Validator for CreateAdminCommand.
/// </summary>
public sealed class CreateAdminCommandValidator : AbstractValidator<CreateAdminCommand>
{
    /// <summary>
    /// Initializes a new instance of the <see cref="CreateAdminCommandValidator"/> class.
    /// </summary>
    public CreateAdminCommandValidator()
    {
        // Specific rules were not generated
    }
}
