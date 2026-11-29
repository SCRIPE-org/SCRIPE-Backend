using Compliance.Application.DTOs;
using Compliance.Domain.Entities;
using Compliance.Domain.Interfaces;
using Core.Application.Abstractions;
using Core.Application.Common;

namespace Compliance.Application.Queries.Regulations;

/// <summary>
/// Executes read operations to resolve the <see cref="GetRegulationById"/> query.
/// Fetches target data views from the database repositories, mapping output fields to clean responses.
/// </summary>
public sealed class GetRegulationByIdQueryHandler(
    IRegulationProfileRepository regulationRepo,
    IConsentPurposeRepository purposeRepo,
    IIdEncryptionService enc
) : IRequestHandler<GetRegulationByIdQuery, Result<RegulationProfileResponse>>
{
    public async Task<Result<RegulationProfileResponse>> Handle(
        GetRegulationByIdQuery request,
        CancellationToken ct
    )
    {
        RegulationProfile? found = null;

        // Try decrypting first (preferred), then fall back to regulation code
        var decrypted = enc.TryDecrypt(request.Id);
        if (decrypted.HasValue)
            found = await regulationRepo.GetByIdAsync(decrypted.Value, ct);

        if (found is null)
            found = await regulationRepo.GetByCodeAsync(request.Id.ToUpperInvariant(), ct);

        if (found is null)
            return Result.Failure<RegulationProfileResponse>(
                Error.NotFound("Regulation not found")
            );

        var purposes = await purposeRepo.GetByRegulationAsync(found.Id, ct);
        var purposeResponses = purposes
            .Select(p => new ConsentPurposeResponse(
                enc.Encrypt(p.Id),
                p.Key,
                p.Name,
                p.NameAr,
                p.Description,
                p.LegalBasis,
                p.IsRequired,
                p.SortOrder
            ))
            .ToList();

        return Result.Success(
            new RegulationProfileResponse(
                enc.Encrypt(found.Id),
                found.Code,
                found.Name,
                found.Jurisdiction,
                found.DsrDeadlineDays,
                found.ReferenceUrl,
                found.IsActive,
                purposeResponses
            )
        );
    }
}
