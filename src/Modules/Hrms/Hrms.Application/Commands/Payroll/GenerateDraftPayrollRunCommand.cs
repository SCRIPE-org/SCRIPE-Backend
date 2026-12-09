using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Idempotency;
using FluentValidation;
using Hrms.Application.DTOs;

namespace Hrms.Application.Commands.Payroll;

public sealed record GenerateDraftPayrollRunCommand(GenerateDraftPayrollRunRequest Request)
    : ICommand<PayrollRunListResponse>,
        IRequireFeature,
        IIdempotentCommand
{
    public string RequiredFeatureName => "Hrms.Enabled";
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
}

public sealed class GenerateDraftPayrollRunCommandValidator
    : AbstractValidator<GenerateDraftPayrollRunCommand>
{
    public GenerateDraftPayrollRunCommandValidator()
    {
        RuleFor(x => x.Request.PayrollPeriodId)
            .NotEmpty()
            .WithMessage("Payroll period ID is required.");

        When(
            x => !string.IsNullOrWhiteSpace(x.Request.Notes),
            () =>
            {
                RuleFor(x => x.Request.Notes!)
                    .MaximumLength(500)
                    .WithMessage("Notes cannot exceed 500 characters.");
            }
        );
    }
}
