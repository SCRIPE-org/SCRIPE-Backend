using Compliance.Domain.Entities;
using Compliance.Domain.Interfaces;
using Core.Application.Abstractions;
using Core.Application.Common;

namespace Compliance.Application.Commands.Retention;

/// <summary>
/// Executes the business operations for processing the <see cref="DeleteRetentionPolicy"/> command.
/// Integrates with atomic database tracking changes to validate rules, update records, and persist changes.
/// </summary>
public sealed class DeleteRetentionPolicyCommandHandler(
    IComplianceUnitOfWork unitOfWork,
    IRetentionPolicyRepository repository
) : IRequestHandler<DeleteRetentionPolicyCommand, Result>
{
    public async Task<Result> Handle(
        DeleteRetentionPolicyCommand request,
        CancellationToken cancellationToken
    )
    {
        var policy = await repository.GetByIdAsync(request.PolicyId, cancellationToken);

        if (policy == null || policy.TenantId != request.TenantId)
            return Error.NotFound("NotFound", "Retention policy not found");

        repository.Delete(policy);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
