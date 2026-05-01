using Compliance.Application.Abstractions;
using Compliance.Domain.Entities;
using Compliance.Domain.Enums;
using Compliance.Domain.Events;
using Compliance.Domain.Interfaces;

namespace Compliance.Application.Commands.Dsr;

// ── Submit DSR ─────────────────────────────────────────────────────────────────

public record SubmitDsrCommand(
    Guid TenantId,
    SubjectType SubjectType,
    Guid SubjectId,
    string SubjectEmail,
    DsrRequestType RequestType,
    string RegulationCode,
    string? RequesterNotes
) : ICommand<string>;  // Returns encrypted DSR ID

public class SubmitDsrCommandHandler(
    IDataSubjectRequestRepository dsrRepo,
    IRegulationProfileRepository regulationRepo,
    IComplianceUnitOfWork uow
) : ICommandHandler<SubmitDsrCommand, string>
{
    public async Task<Result<string>> Handle(SubmitDsrCommand request, CancellationToken ct)
    {
        var regulation = await regulationRepo.GetByCodeAsync(request.RegulationCode, ct);
        if (regulation is null)
            return Result.Failure<string>(Error.NotFound("Regulation profile not found"));

        var dsr = new DataSubjectRequest
        {
            Id = Guid.NewGuid(),
            TenantId = request.TenantId,
            SubjectType = request.SubjectType,
            SubjectId = request.SubjectId,
            SubjectEmail = request.SubjectEmail,
            RequestType = request.RequestType,
            RegulationProfileId = regulation.Id,
            Status = DsrStatus.Pending,
            Deadline = DateTime.UtcNow.AddDays(regulation.DsrDeadlineDays),
            RequesterNotes = request.RequesterNotes,
        };

        var history = new DsrStatusHistory
        {
            Id = Guid.NewGuid(),
            DataSubjectRequestId = dsr.Id,
            FromStatus = DsrStatus.Pending,
            ToStatus = DsrStatus.Pending,
            Notes = "DSR submitted",
            OccurredAt = DateTime.UtcNow,
        };

        dsr.StatusHistory.Add(history);
        await dsrRepo.AddAsync(dsr, ct);
        await uow.SaveChangesAsync(ct);

        return Result.Success<string>(dsr.Id.ToString());
    }
}

// ── Review DSR ─────────────────────────────────────────────────────────────────

public record ReviewDsrCommand(
    Guid DsrId,
    bool IsApproved,
    Guid ReviewingAdminId,
    string? Resolution
) : ICommand;

public class ReviewDsrCommandHandler(
    IDataSubjectRequestRepository dsrRepo,
    IComplianceUnitOfWork uow
) : ICommandHandler<ReviewDsrCommand>
{
    public async Task<Result> Handle(ReviewDsrCommand request, CancellationToken ct)
    {
        var dsr = await dsrRepo.GetWithHistoryAsync(request.DsrId, ct);
        if (dsr is null) return Result.Failure(Error.NotFound("DSR not found"));
        if (dsr.Status != DsrStatus.Pending && dsr.Status != DsrStatus.InReview)
            return Result.Failure(Error.Validation("DSR cannot be reviewed in its current status"));

        var newStatus = request.IsApproved ? DsrStatus.Approved : DsrStatus.Rejected;

        // For erasure: calculate adaptive grace period
        if (request.IsApproved && dsr.RequestType == DsrRequestType.Erasure)
        {
            var timeToDeadline = dsr.Deadline - DateTime.UtcNow;
            var gracePeriod = timeToDeadline.TotalHours < 48
                ? TimeSpan.FromHours(2)  // Near SLA — minimum grace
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
            FromStatus = DsrStatus.InReview,
            ToStatus = newStatus,
            ChangedByAdminId = request.ReviewingAdminId,
            Notes = request.Resolution,
            OccurredAt = DateTime.UtcNow,
        };

        dsr.StatusHistory.Add(history);
        dsrRepo.Update(dsr);
        await uow.SaveChangesAsync(ct);

        return Result.Success();
    }
}

// ── Cancel DSR ─────────────────────────────────────────────────────────────────

public record CancelDsrCommand(Guid DsrId, Guid CancelledByAdminId, string? Reason) : ICommand;

public class CancelDsrCommandHandler(
    IDataSubjectRequestRepository dsrRepo,
    IComplianceUnitOfWork uow
) : ICommandHandler<CancelDsrCommand>
{
    public async Task<Result> Handle(CancelDsrCommand request, CancellationToken ct)
    {
        var dsr = await dsrRepo.GetWithHistoryAsync(request.DsrId, ct);
        if (dsr is null) return Result.Failure(Error.NotFound("DSR not found"));

        var cancellableStatuses = new[] { DsrStatus.Pending, DsrStatus.InReview, DsrStatus.Approved };
        if (!cancellableStatuses.Contains(dsr.Status))
            return Result.Failure(Error.Validation("DSR cannot be cancelled in its current status"));

        var history = new DsrStatusHistory
        {
            Id = Guid.NewGuid(),
            DataSubjectRequestId = dsr.Id,
            FromStatus = dsr.Status,
            ToStatus = DsrStatus.Cancelled,
            ChangedByAdminId = request.CancelledByAdminId,
            Notes = request.Reason ?? "Cancelled",
            OccurredAt = DateTime.UtcNow,
        };

        dsr.Status = DsrStatus.Cancelled;
        dsr.StatusHistory.Add(history);

        dsrRepo.Update(dsr);
        await uow.SaveChangesAsync(ct);

        return Result.Success();
    }
}

// ── Confirm Erasure Gate ───────────────────────────────────────────────────────

public record ConfirmErasureCommand(Guid DsrId, Guid AdminId) : ICommand;

public class ConfirmErasureCommandHandler(
    IDataSubjectRequestRepository dsrRepo,
    IComplianceUnitOfWork uow
) : ICommandHandler<ConfirmErasureCommand>
{
    public async Task<Result> Handle(ConfirmErasureCommand request, CancellationToken ct)
    {
        var dsr = await dsrRepo.GetByIdAsync(request.DsrId, ct);
        if (dsr is null) return Result.Failure(Error.NotFound("DSR not found"));
        if (dsr.RequestType != DsrRequestType.Erasure)
            return Result.Failure(Error.Validation("Confirmation gate only applies to Erasure DSRs"));
        if (dsr.Status != DsrStatus.Approved)
            return Result.Failure(Error.Validation("DSR must be approved before confirming erasure"));

        dsr.ErasureConfirmed = true;
        dsrRepo.Update(dsr);
        await uow.SaveChangesAsync(ct);

        return Result.Success();
    }
}
