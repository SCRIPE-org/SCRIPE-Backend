using Compliance.Application.Common;
using Compliance.Domain.Entities;
using Compliance.Domain.Enums;
using Compliance.Domain.Interfaces;
using Core.Application.Abstractions;
using Core.Application.Common;

namespace Compliance.Application.Commands.Dsr;

/// <summary>
/// Executes the business operations for processing the <see cref="CancelDsr"/> command.
/// Integrates with atomic database tracking changes to validate rules, update records, and persist changes.
/// </summary>
public sealed class CancelDsrCommandHandler(
    IDataSubjectRequestRepository dsrRepo,
    IComplianceUnitOfWork uow,
    ICurrentUser currentUser
) : IRequestHandler<CancelDsrCommand, Result>
{
    public async Task<Result> Handle(CancelDsrCommand request, CancellationToken ct)
    {
        // SECURITY: see ReviewDsrCommandHandler — GetWithHistoryForUpdateAsync bypasses the
        // tenant filter for the background-job callers it's primarily built for; an
        // HTTP-request-path handler like this one must re-check ownership itself.
        var dsr = await dsrRepo.GetWithHistoryForUpdateAsync(request.DsrId, ct);
        if (dsr is null || !ComplianceTenantScopeHelper.CanAccessDsr(currentUser, dsr.TenantId))
            return Result.Failure(Error.NotFound("DSR not found"));

        var cancellableStatuses = new[]
        {
            DsrStatus.Pending,
            DsrStatus.InReview,
            DsrStatus.Approved,
        };
        if (!cancellableStatuses.Contains(dsr.Status))
            return Result.Failure(
                Error.Validation("DSR cannot be cancelled in its current status")
            );

        var history = new DsrStatusHistory
        {
            Id = Guid.NewGuid(),
            DataSubjectRequestId = dsr.Id,
            TenantId = dsr.TenantId,
            FromStatus = dsr.Status,
            ToStatus = DsrStatus.Cancelled,
            ChangedByAdminId = request.CancelledByAdminId,
            Notes = request.Reason ?? "Cancelled",
            OccurredAt = DateTime.UtcNow,
        };

        dsr.Status = DsrStatus.Cancelled;
        dsr.StatusHistory.Add(history);

        // No dsrRepo.Update() needed — tracked entity, SaveChangesAsync detects changes
        await uow.SaveChangesAsync(ct);

        return Result.Success();
    }
}
