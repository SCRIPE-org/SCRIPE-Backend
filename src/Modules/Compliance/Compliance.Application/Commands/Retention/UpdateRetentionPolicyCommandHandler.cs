using AstraFlow.Mediator;
using Compliance.Domain.Interfaces;

namespace Compliance.Application.Commands.Retention;

/// <summary>
/// Executes the business operations for processing the <see cref="UpdateRetentionPolicy"/> command.
/// Integrates with atomic database tracking changes to validate rules, update records, and persist changes.
/// </summary>
public sealed class UpdateRetentionPolicyCommandHandler(
    IRetentionPolicyRepository policyRepo,
    IComplianceUnitOfWork uow
) : IRequestHandler<UpdateRetentionPolicyCommand, Result>
{
    public async Task<Result> Handle(UpdateRetentionPolicyCommand request, CancellationToken ct)
    {
        var policy = await policyRepo.GetByIdAsync(request.PolicyId, ct);
        if (policy is null)
            return Result.Failure(Error.NotFound("Retention policy not found"));
        if (policy.TenantId != request.TenantId)
            return Result.Failure(Error.Forbidden("Access denied"));

        // Enforce platform guardrails
        if (request.RetentionDays < policy.MinRetentionDays)
            return Result.Failure(
                Error.Validation(
                    $"Retention days cannot be less than {policy.MinRetentionDays} (platform minimum)"
                )
            );
        if (request.RetentionDays > policy.MaxRetentionDays)
            return Result.Failure(
                Error.Validation(
                    $"Retention days cannot exceed {policy.MaxRetentionDays} (platform maximum)"
                )
            );

        var validActions = new[] { "Anonymize", "Delete" };
        if (!validActions.Contains(request.ExpiryAction))
            return Result.Failure(Error.Validation("ExpiryAction must be 'Anonymize' or 'Delete'"));

        policy.RetentionDays = request.RetentionDays;
        policy.ExpiryAction = request.ExpiryAction;
        policy.IsActive = request.IsActive;

        policyRepo.Update(policy);
        await uow.SaveChangesAsync(ct);

        return Result.Success();
    }
}
