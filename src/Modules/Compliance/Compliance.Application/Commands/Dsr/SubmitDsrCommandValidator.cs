using FluentValidation;

namespace Compliance.Application.Commands.Dsr;

/// <summary>
/// Validator for SubmitDsrCommandValidator.
/// </summary>
public sealed class SubmitDsrCommandValidator : AbstractValidator<SubmitDsrCommand>
{
    public SubmitDsrCommandValidator()
    {
            RuleFor(v => v.SubjectType).NotNull();
            RuleFor(v => v.SubjectId).NotEmpty();
            RuleFor(v => v.SubjectEmail).NotEmpty().MaximumLength(200);
            RuleFor(v => v.RequestType).NotNull();
            RuleFor(v => v.RegulationCode).NotEmpty().MaximumLength(200);
            RuleFor(v => v.RequesterNotes).MaximumLength(200);
        }
}
