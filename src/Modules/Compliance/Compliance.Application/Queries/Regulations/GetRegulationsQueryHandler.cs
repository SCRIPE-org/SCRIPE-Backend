using Compliance.Application.DTOs;
using Compliance.Domain.Interfaces;
using Core.Application.Abstractions;
using Core.Application.Common;

namespace Compliance.Application.Queries.Regulations;

/// <summary>
/// Executes read operations to resolve the <see cref="GetRegulations"/> query.
/// Fetches target data views from the database repositories, mapping output fields to clean responses.
/// </summary>
public sealed class GetRegulationsQueryHandler(
    IRegulationProfileRepository regulationRepo,
    IConsentPurposeRepository purposeRepo,
    IIdEncryptionService enc
) : IRequestHandler<GetRegulationsQuery, Result<List<RegulationProfileResponse>>>
{
    public async Task<Result<List<RegulationProfileResponse>>> Handle(
        GetRegulationsQuery request,
        CancellationToken ct
    )
    {
        var regulations = await regulationRepo.GetAllActiveAsync(ct);

        var responses = new List<RegulationProfileResponse>();
        foreach (var reg in regulations)
        {
            var purposes = await purposeRepo.GetByRegulationAsync(reg.Id, ct);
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

            responses.Add(
                new RegulationProfileResponse(
                    enc.Encrypt(reg.Id),
                    reg.Code,
                    reg.Name,
                    reg.Jurisdiction,
                    reg.DsrDeadlineDays,
                    reg.ReferenceUrl,
                    reg.IsActive,
                    purposeResponses
                )
            );
        }

        return Result.Success(responses);
    }
}
