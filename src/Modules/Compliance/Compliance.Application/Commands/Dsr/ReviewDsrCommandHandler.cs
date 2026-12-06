using Compliance.Application.Common;
using Compliance.Domain.Entities;
using Compliance.Domain.Enums;
using Compliance.Domain.Interfaces;
using Core.Application.Abstractions;
using Core.Application.Common;

namespace Compliance.Application.Commands.Dsr;

/// <summary>
/// Executes the business operations for processing the <see cref="ReviewDsr"/> command.
/// Integrates with atomic database tracking changes to validate rules, update records, and persist changes.
/// </summary>
public sealed class ReviewDsrCommandHandler(
    IDataSubjectRequestRepository dsrRepo,
    IComplianceUnitOfWork uow,
    ICurrentUser currentUser
) : IRequestHandler<ReviewDsrCommand, Result>
{
    public async Task<Result> Handle(ReviewDsrCommand request, CancellationToken ct)
    {
        // SECURITY: GetWithHistoryForUpdateAsync deliberately bypasses the tenant filter
        // (IgnoreQueryFilters) so the DSR background jobs (which run with no HttpContext/tenant
        // context) can reach every tenant's rows. This handler runs on an authenticated HTTP
        // request path instead, so it must re-check ownership itself — the repository method
        // gives it no such guarantee.
        var dsr = await dsrRepo.GetWithHistoryForUpdateAsync(request.DsrId, ct);
        if (dsr is null || !ComplianceTenantScopeHelper.CanAccessDsr(currentUser, dsr.TenantId))
            return Result.Failure(Error.NotFound("DSR not found"));
        if (dsr.Status != DsrStatus.Pending && dsr.Status != DsrStatus.InReview)
            return Result.Failure(Error.Validation("DSR cannot be reviewed in its current status"));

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
        dsr.Resolution = request.Resolution;
        dsr.AssignedToAdminId = request.ReviewingAdminId;

        var history = new DsrStatusHistory
        {
            Id = Guid.NewGuid(),
            DataSubjectRequestId = dsr.Id,
            TenantId = dsr.TenantId,
            FromStatus = previousStatus,
            ToStatus = newStatus,
            ChangedByAdminId = request.ReviewingAdminId,
            Notes = request.Resolution,
            OccurredAt = DateTime.UtcNow,
        };

        dsr.StatusHistory.Add(history);
        // No dsrRepo.Update() needed — tracked entity, SaveChangesAsync detects changes
        await uow.SaveChangesAsync(ct);

        return Result.Success();
    }
}
