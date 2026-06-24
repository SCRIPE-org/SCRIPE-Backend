using Compliance.Domain.Entities;
using Core.Application.Abstractions;
using Core.Application.Common;
using Compliance.Domain.Interfaces;
using Compliance.Domain.Enums;

namespace Compliance.Application.Commands.Retention;

/// <summary>
/// Executes the business operations for processing the <see cref="CreateRetentionPolicy"/> command.
/// Integrates with atomic database tracking changes to validate rules, update records, and persist changes.
/// </summary>
public sealed class CreateRetentionPolicyCommandHandler(IComplianceUnitOfWork unitOfWork, IRetentionPolicyRepository repository, IRegulationProfileRepository regulationRepo) : IRequestHandler<CreateRetentionPolicyCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(CreateRetentionPolicyCommand request, CancellationToken cancellationToken)
    {
        var regulations = await regulationRepo.GetAllActiveAsync(cancellationToken);
        var defaultRegId = regulations.FirstOrDefault()?.Id ?? Guid.Empty;

        var policy = new RetentionPolicy
        {
            TenantId = request.TenantId,
            RegulationProfileId = defaultRegId,
            Category = Enum.TryParse<RetentionCategory>(request.Category, true, out var c) ? c : RetentionCategory.AuditLogs,
            Name = request.Name,
            Description = request.Description,
            RetentionDays = request.RetentionDays,
            ExpiryAction = request.ExpiryAction,
            IsActive = request.IsActive
        };


        await repository.AddAsync(policy, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result<Guid>.Success(policy.Id);
    }
}
