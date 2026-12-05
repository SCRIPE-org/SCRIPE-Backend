using Compliance.Application.DTOs;
using Compliance.Domain.Interfaces;
using Core.Application.Abstractions;
using Core.Application.Common;

namespace Compliance.Application.Queries.Dsr;

/// <summary>
/// Executes read operations to resolve the <see cref="GetDsrById"/> query.
/// Fetches target data views from the database repositories, mapping output fields to clean responses.
/// </summary>
public sealed class GetDsrByIdQueryHandler(
    IDataSubjectRequestRepository dsrRepo,
    IIdEncryptionService enc,
    ICurrentUser currentUser
) : IRequestHandler<GetDsrByIdQuery, Result<DsrDetailResponse>>
{
    public async Task<Result<DsrDetailResponse>> Handle(
        GetDsrByIdQuery request,
        CancellationToken ct
    )
    {
        var dsr = await dsrRepo.GetWithHistoryAsync(request.DsrId, ct);
        if (dsr is null)
            return Result.Failure<DsrDetailResponse>(Error.NotFound("DSR not found"));

        // NotFound (not Forbidden) for a cross-tenant hit -- same as ConfirmErasureCommandHandler
        // -- so a wrong-tenant caller can't distinguish "doesn't exist" from "exists, not yours".
        // request.TenantId collapses to null both for a true super admin AND for an ordinary
        // null-tenant admin (see ComplianceDsrController's `IsSuperAdmin ? null : TenantId`), so
        // the null branch has to re-check the caller directly rather than trust that collapse.
        var isPlatformCaller =
            !currentUser.ClaimTenantId.HasValue
            && !currentUser.EffectiveTenantId.HasValue
            && !currentUser.IsMembershipContext
            && (currentUser.IsSystemProtectedAdmin || currentUser.IsSuperAdmin);

        if (request.TenantId.HasValue)
        {
            var callerTenantId = currentUser.EffectiveTenantId
                ?? currentUser.ClaimTenantId
                ?? currentUser.TenantId;
            if (
                !isPlatformCaller
                && (!callerTenantId.HasValue || callerTenantId.Value != request.TenantId.Value)
            )
            {
                return Result.Failure<DsrDetailResponse>(Error.NotFound("DSR not found"));
            }

            if (dsr.TenantId != request.TenantId.Value)
                return Result.Failure<DsrDetailResponse>(Error.NotFound("DSR not found"));
        }
        else if (!isPlatformCaller)
        {
            return Result.Failure<DsrDetailResponse>(Error.NotFound("DSR not found"));
        }

        var totalDays = (dsr.Deadline - dsr.CreatedAt).TotalDays;
        var elapsedDays = (DateTime.UtcNow - dsr.CreatedAt).TotalDays;
        var slaPercent = totalDays <= 0 ? 100 : (int)Math.Min(100, elapsedDays / totalDays * 100);

        var response = new DsrDetailResponse(
            Id: enc.Encrypt(dsr.Id),
            SubjectEmail: dsr.SubjectEmail,
            SubjectType: dsr.SubjectType,
            RequestType: dsr.RequestType,
            Status: dsr.Status,
            RegulationCode: dsr.RegulationProfile?.Code ?? string.Empty,
            DsrDeadlineDays: dsr.RegulationProfile?.DsrDeadlineDays ?? 30,
            Deadline: dsr.Deadline,
            DaysRemaining: Math.Max(0, (int)(dsr.Deadline - DateTime.UtcNow).TotalDays),
            SlaPercent: slaPercent,
            AssignedToAdminId: dsr.AssignedToAdminId.HasValue
                ? enc.Encrypt(dsr.AssignedToAdminId.Value)
                : null,
            Resolution: dsr.Resolution,
            ExportFileUrl: dsr.ExportFileUrl,
            CompletedAt: dsr.CompletedAt,
            ErasureConfirmed: dsr.ErasureConfirmed,
            ErasureExecuteAfter: dsr.ErasureExecuteAfter,
            RequesterNotes: dsr.RequesterNotes,
            StatusHistory: dsr.StatusHistory.OrderBy(h => h.OccurredAt)
                .Select(h => new DsrStatusHistoryResponse(
                    h.FromStatus,
                    h.ToStatus,
                    h.ChangedByAdminId.HasValue ? enc.Encrypt(h.ChangedByAdminId.Value) : null,
                    h.Notes,
                    h.OccurredAt
                ))
                .ToList(),
            ModuleExecutions: dsr.ModuleExecutions.Select(m => new DsrModuleExecutionResponse(
                    m.ModuleName,
                    m.IsCompleted,
                    m.ProcessedCount,
                    m.ErrorMessage,
                    m.RetryCount,
                    m.CompletedAt
                ))
                .ToList()
        );

        return Result.Success<DsrDetailResponse>(response);
    }
}
