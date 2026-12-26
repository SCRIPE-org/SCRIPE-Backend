using Compliance.Application.Common;
using Compliance.Domain.Entities;
using Compliance.Domain.Enums;
using Compliance.Domain.Interfaces;
using Core.Application.Abstractions;
using Core.Application.Behaviors;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Application.RowLevelSecurity;
using Core.Application.Services;
using Core.Domain.RowLevelSecurity;

namespace Compliance.Application.Commands.Dsr;

/// <summary>
/// Executes the business operations for processing the <see cref="ReviewDsr"/> command.
/// Integrates with atomic database tracking changes to validate rules, update records, and persist changes.
/// </summary>
public sealed class ReviewDsrCommandHandler(
    IDataSubjectRequestRepository dsrRepo,
    IComplianceUnitOfWork uow,
    ICurrentUser currentUser,
    IRlsElevationScope? rlsElevation = null
) : IRequestHandler<ReviewDsrCommand, Result>
{
    public async Task<Result> Handle(ReviewDsrCommand request, CancellationToken ct)
    {
        // Elevate ONLY for verified platform administrators; tenant-scoped callers execute
        // under standard fail-closed RLS in addition to ComplianceTenantScopeHelper.CanAccessDsr.
        using var rlsScope = ComplianceTenantScopeHelper.IsPlatformCaller(currentUser)
            ? rlsElevation?.Begin(RlsElevationReason.ComplianceDsr, "ReviewDsr.PlatformCaller")
            : null;
        var dsr = await dsrRepo.GetWithHistoryForUpdateAsync(request.DsrId, ct);
        if (dsr is null || !ComplianceTenantScopeHelper.CanAccessDsr(currentUser, dsr.TenantId))
            return Result.Failure(Error.NotFound("DSR not found"));
        if (dsr.Status != DsrStatus.Pending && dsr.Status != DsrStatus.InReview)
            return Result.Failure(Error.Validation("DSR cannot be reviewed in its current status"));

        // The pipeline rejects restricted non-null values. Also guard direct calls before
        // changing the tracked request, its erasure schedule or its audit history.
        var fields = RestrictedFieldsResolver.Resolve(currentUser, request.RestrictableResource);
        if (FieldRestrictionWriteValidator.HasRestrictedWriteViolation(request, fields))
            return Result.Failure(
                Error.Forbidden(
                    ErrorCodes.FieldRestricted,
                    "Write access denied for restricted fields on compliance_dsr."
                )
            );

        var previousStatus = dsr.Status;
        var newStatus = request.IsApproved ? DsrStatus.Approved : DsrStatus.Rejected;

        // For erasure: calculate adaptive grace period
        if (request.IsApproved && dsr.RequestType == DsrRequestType.Erasure)
        {
            var timeToDeadline = dsr.Deadline - DateTime.UtcNow;
            var gracePeriod =
                timeToDeadline.TotalHours < 48
                    ? TimeSpan.FromHours(2) // Near SLA — minimum grace
                    : TimeSpan.FromHours(24);
            dsr.ErasureExecuteAfter = DateTime.UtcNow.Add(gracePeriod);
        }

        dsr.Status = newStatus;
        // Null clears the value only for a reviewer who can edit it.
        if (!fields.Contains(nameof(request.Resolution)))
            dsr.Resolution = request.Resolution;
        dsr.AssignedToUserId = request.ReviewingUserId;

        var history = new DsrStatusHistory
        {
            Id = Guid.NewGuid(),
            DataSubjectRequestId = dsr.Id,
            TenantId = dsr.TenantId,
            FromStatus = previousStatus,
            ToStatus = newStatus,
            ChangedByUserId = request.ReviewingUserId,
            Notes = request.Resolution,
            OccurredAt = DateTime.UtcNow,
        };

        dsr.StatusHistory.Add(history);
        // No dsrRepo.Update() needed — tracked entity, SaveChangesAsync detects changes
        await uow.SaveChangesAsync(ct);

        return Result.Success();
    }
}
