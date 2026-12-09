using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Caching;
using Core.Application.Idempotency;
using FluentValidation;
using Hrms.Application.DTOs;
using Hrms.Application.Services;

namespace Hrms.Application.Commands.Recruitment;

// ═══════════════════════════════════════════════════════════════════════════
//  Convert Accepted Candidate to Employee
// ═══════════════════════════════════════════════════════════════════════════

public sealed record ConvertCandidateToEmployeeCommand(
    string CandidateId,
    string? EmployeeCode = null,
    string? FullName = null,
    string? FirstName = null,
    string? LastName = null,
    string? Email = null,
    string? Phone = null,
    string? JobTitle = null,
    DateTime? HireDate = null,
    string? HomeBranchId = null,
    string? PrimaryDepartmentId = null,
    List<string>? AdditionalDepartmentIds = null,
    string? JobDefinitionId = null,
    string? JobGradeId = null,
    string? DirectManagerId = null,
    DateTime? ProbationStartDate = null,
    DateTime? ProbationEndDate = null,
    bool IsActive = true
)
    : ICommand<ConvertCandidateToEmployeeResponse>,
        IInvalidatesCache,
        IRequireFeature,
        IIdempotentCommand
{
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
    public string RequiredFeatureName => "Hrms.Enabled";
    public string[] CachePrefixesToInvalidate => ["Candidates:", "StaffMembers:"];
}

public sealed class ConvertCandidateToEmployeeCommandValidator
    : AbstractValidator<ConvertCandidateToEmployeeCommand>
{
    public ConvertCandidateToEmployeeCommandValidator()
    {
        RuleFor(x => x.CandidateId).NotEmpty().WithMessage("Candidate ID is required.");
        RuleFor(x => x.FullName)
            .MaximumLength(300)
            .When(x => !string.IsNullOrWhiteSpace(x.FullName));
        RuleFor(x => x.FirstName)
            .MaximumLength(200)
            .When(x => !string.IsNullOrWhiteSpace(x.FirstName));
        RuleFor(x => x.LastName)
            .MaximumLength(200)
            .When(x => !string.IsNullOrWhiteSpace(x.LastName));
        RuleFor(x => x.Email)
            .EmailAddress()
            .WithMessage("Invalid email address format.")
            .MaximumLength(320)
            .When(x => !string.IsNullOrWhiteSpace(x.Email));
        RuleFor(x => x.Phone)
            .MaximumLength(50)
            .Must(CandidateReferenceValidationHelper.IsValidPhone)
            .WithMessage(
                "Invalid phone number. Egyptian mobiles must be 11 digits starting with 010, 011, 012, or 015 (or +201...); international numbers must use a valid country code."
            )
            .When(x => !string.IsNullOrEmpty(x.Phone));
        RuleFor(x => x.JobTitle)
            .MaximumLength(200)
            .When(x => !string.IsNullOrWhiteSpace(x.JobTitle));
        RuleFor(x => x.EmployeeCode)
            .Matches(@"^[A-Za-z0-9\-_]{3,30}$")
            .WithMessage(
                "Employee Code must be 3-30 alphanumeric characters, dashes, or underscores."
            )
            .When(x => !string.IsNullOrWhiteSpace(x.EmployeeCode));
        When(
            x => x.ProbationStartDate.HasValue && x.ProbationEndDate.HasValue,
            () =>
            {
                RuleFor(x => x.ProbationEndDate!.Value)
                    .GreaterThanOrEqualTo(x => x.ProbationStartDate!.Value)
                    .WithMessage("Probation end date must be on or after probation start date.");
            }
        );
    }
}
