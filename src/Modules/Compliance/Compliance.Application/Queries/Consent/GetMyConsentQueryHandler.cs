using Compliance.Application.DTOs;
using Compliance.Domain.Interfaces;
using Core.Application.Abstractions;

using Core.Application.Common;
namespace Compliance.Application.Queries.Consent;

/// <summary>
/// Handles the execution of the <see cref="GetMyConsent"/> query.
/// </summary>
public sealed class GetMyConsentQueryHandler(
    IConsentSnapshotRepository snapshotRepo,
    IIdEncryptionService enc
) : IRequestHandler<GetMyConsentQuery, Result<List<ConsentStatusResponse>>>
{
    public async Task<Result<List<ConsentStatusResponse>>> Handle(
        GetMyConsentQuery request, CancellationToken ct)
    {
        var snapshots = await snapshotRepo.GetBySubjectAsync(
            request.SubjectId, request.SubjectType, ct);

        var result = snapshots.Select(s => new ConsentStatusResponse(
            PurposeId: enc.Encrypt(s.PurposeId),
            PurposeKey: s.Purpose?.Key ?? string.Empty,
            PurposeName: s.Purpose?.Name ?? string.Empty,
            CurrentAction: s.CurrentAction,
            RequiresReConsent: s.RequiresReConsent,
            LastUpdatedAt: s.LastUpdatedAt
        )).ToList();

        return Result.Success<List<ConsentStatusResponse>>(result);
    }
}
