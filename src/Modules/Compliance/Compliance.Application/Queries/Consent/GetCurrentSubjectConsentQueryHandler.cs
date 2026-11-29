using Compliance.Application.DTOs;
using Compliance.Domain.Interfaces;
using Core.Application.Abstractions;
using Core.Application.Common;

namespace Compliance.Application.Queries.Consent;

/// <summary>
/// Executes read operations to resolve the <see cref="GetCurrentSubjectConsentQuery"/> query.
/// Fetches target data views from the database repositories, mapping output fields to clean responses.
/// </summary>
public sealed class GetCurrentSubjectConsentQueryHandler(
    IConsentSnapshotRepository snapshotRepo,
    IIdEncryptionService enc
) : IRequestHandler<GetCurrentSubjectConsentQuery, Result<List<ConsentStatusResponse>>>
{
    public async Task<Result<List<ConsentStatusResponse>>> Handle(
        GetCurrentSubjectConsentQuery request,
        CancellationToken ct
    )
    {
        var snapshots = await snapshotRepo.GetBySubjectAsync(
            request.SubjectId,
            request.SubjectType,
            ct
        );

        var result = snapshots
            .Select(s => new ConsentStatusResponse(
                PurposeId: enc.Encrypt(s.PurposeId),
                PurposeKey: s.Purpose?.Key ?? string.Empty,
                PurposeName: s.Purpose?.Name ?? string.Empty,
                CurrentAction: s.CurrentAction,
                RequiresReConsent: s.RequiresReConsent,
                LastUpdatedAt: s.LastUpdatedAt
            ))
            .ToList();

        return Result.Success<List<ConsentStatusResponse>>(result);
    }
}
