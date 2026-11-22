using System.Linq;
using Compliance.Domain.Entities;
using Compliance.Domain.Enums;
using Compliance.Domain.Interfaces;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;

namespace Compliance.Application.Commands.Retention;

/// <summary>
/// Executes the business operations for processing the <see cref="CreateRetentionPolicy"/> command.
/// Integrates with atomic database tracking changes to validate rules, update records, and persist changes.
/// </summary>
public sealed class CreateRetentionPolicyCommandHandler(
    IComplianceUnitOfWork unitOfWork,
    IRetentionPolicyRepository repository,
    IRegulationProfileRepository regulationRepo,
    IFeatureChecker featureChecker
) : IRequestHandler<CreateRetentionPolicyCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(
        CreateRetentionPolicyCommand request,
        CancellationToken cancellationToken
    )
    {
        var regulations = await regulationRepo.GetAllActiveAsync(cancellationToken);
        var defaultRegId = regulations.FirstOrDefault()?.Id ?? Guid.Empty;

        // Per-tenant quota only applies when there IS a tenant: a platform/system principal (no
        // TenantId -- only reachable here as a genuine platform-level caller, since the
        // feature-check pipeline behavior already rejects any other no-tenant caller) is creating
        // a GLOBAL template, not consuming any one tenant's quota, so
        // Compliance.Regulations.MaxPerTenant doesn't apply to it at all -- mirrors
        // CreateCustomFieldCommandHandler. Previously this coalesced the no-tenant case to a fake
        // Guid.Empty "tenant" and checked the quota against THAT, so every no-tenant caller
        // platform-wide shared one fake quota bucket of size 1: the first-ever global create
        // succeeded, every subsequent one from any admin failed.
        if (request.TenantId is { } tenantId)
        {
            // Enforce Compliance.Regulations.MaxPerTenant quota check
            var maxRegulations = await featureChecker.GetLimitAsync(
                tenantId,
                "Compliance.Regulations.MaxPerTenant",
                cancellationToken
            );
            if (maxRegulations == 0)
            {
                return Result.Failure<Guid>(
                    Error.Validation(
                        ErrorCodes.QuotaExceeded,
                        "Regulations are unavailable under your current edition."
                    )
                );
            }

            if (maxRegulations != -1)
            {
                // Check if this regulation profile is already used in tenant's policies
                var alreadyUsed = await repository.ExistsAsync(
                    x =>
                        x.TenantId == tenantId
                        && x.RegulationProfileId == defaultRegId
                        && !x.IsDeleted,
                    cancellationToken
                );

                if (!alreadyUsed)
                {
                    // Count distinct regulation profiles currently used by the tenant
                    var policies = await repository.FindAsync(
                        x => x.TenantId == tenantId && !x.IsDeleted,
                        cancellationToken
                    );
                    var currentCount = policies
                        .Select(x => x.RegulationProfileId)
                        .Distinct()
                        .Count();

                    if (currentCount >= maxRegulations)
                    {
                        return Result.Failure<Guid>(
                            Error.Validation(
                                ErrorCodes.QuotaExceeded,
                                $"Maximum regulation limit reached ({maxRegulations})."
                            )
                        );
                    }
                }
            }
        }

        var policy = new RetentionPolicy
        {
            TenantId = request.TenantId,
            RegulationProfileId = defaultRegId,
            Category = Enum.TryParse<RetentionCategory>(request.Category, true, out var c)
                ? c
                : RetentionCategory.AuditLogs,
            Name = request.Name,
            Description = request.Description,
            RetentionDays = request.RetentionDays,
            ExpiryAction = request.ExpiryAction,
            IsActive = request.IsActive,
        };

        await repository.AddAsync(policy, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result<Guid>.Success(policy.Id);
    }
}
