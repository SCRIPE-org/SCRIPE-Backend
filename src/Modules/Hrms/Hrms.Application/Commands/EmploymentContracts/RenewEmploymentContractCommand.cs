using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Idempotency;
using FluentValidation;
using Hrms.Application.DTOs;
using Hrms.Domain.Entities;

namespace Hrms.Application.Commands.EmploymentContracts;

public sealed record RenewEmploymentContractCommand(RenewEmploymentContractRequest Request)
    : ICommand<EmploymentContractResponse>,
        IRequireFeature,
        IIdempotentCommand
{
    public string RequiredFeatureName => "Hrms.Enabled";
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
}

public sealed class RenewEmploymentContractCommandValidator
    : AbstractValidator<RenewEmploymentContractCommand>
{
    public RenewEmploymentContractCommandValidator()
    {
        RuleFor(x => x.Request.PreviousContractId)
            .NotEmpty()
            .WithMessage("Previous contract ID is required.");

        RuleFor(x => x.Request.AmendmentReason)
            .NotEmpty()
            .WithMessage("Renewal or amendment reason is required.")
            .MaximumLength(500)
            .WithMessage("Amendment reason cannot exceed 500 characters.");

        RuleFor(x => x.Request.ContractType)
            .NotEmpty()
            .WithMessage("Contract type is required.")
            .Must(type => Enum.TryParse<EmploymentContractType>(type, true, out _))
            .WithMessage("Invalid contract type.");

        RuleFor(x => x.Request.StartDate).NotEmpty().WithMessage("Start date is required.");

        When(
            x => x.Request.EndDate.HasValue,
            () =>
            {
                RuleFor(x => x.Request.EndDate!.Value)
                    .GreaterThanOrEqualTo(x => x.Request.StartDate)
                    .WithMessage("End date must be on or after start date.");
            }
        );

        When(
            x => x.Request.WorkingHoursPerWeek.HasValue,
            () =>
            {
                RuleFor(x => x.Request.WorkingHoursPerWeek!.Value)
                    .GreaterThan(0)
                    .WithMessage("Working hours per week must be greater than 0.")
                    .LessThanOrEqualTo(168)
                    .WithMessage("Working hours per week cannot exceed 168.");
            }
        );

        When(
            x => x.Request.NoticePeriodDays.HasValue,
            () =>
            {
                RuleFor(x => x.Request.NoticePeriodDays!.Value)
                    .GreaterThanOrEqualTo(0)
                    .WithMessage("Notice period days cannot be negative.");
            }
        );

        When(
            x => x.Request.BaseSalary.HasValue,
            () =>
            {
                RuleFor(x => x.Request.BaseSalary!.Value)
                    .GreaterThan(0)
                    .WithMessage("Amount must be greater than 0.")
                    .LessThanOrEqualTo(999_999_999_999.99m)
                    .WithMessage("Amount exceeds maximum allowed limit.")
                    .Must(a => decimal.Round(a, 2) == a)
                    .WithMessage("Amount supports at most 2 decimal places.");
            }
        );
    }
}
