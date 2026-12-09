using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Idempotency;
using FluentValidation;
using Hrms.Application.DTOs;

namespace Hrms.Application.Commands.Payroll;

public sealed record RecalculateDraftPayrollRunCommand(
    string RunId,
    RecalculateDraftPayrollRunRequest Request
) : ICommand<PayrollRunListResponse>, IRequireFeature, IIdempotentCommand
{
    public string RequiredFeatureName => "Hrms.Enabled";
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
}

public sealed class RecalculateDraftPayrollRunCommandValidator
    : AbstractValidator<RecalculateDraftPayrollRunCommand>
{
    public RecalculateDraftPayrollRunCommandValidator()
    {
        RuleFor(x => x.RunId).NotEmpty().WithMessage("Run ID is required.");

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
