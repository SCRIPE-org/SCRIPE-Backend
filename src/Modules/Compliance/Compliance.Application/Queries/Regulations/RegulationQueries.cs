using Compliance.Application.DTOs;
using Compliance.Domain.Entities;
using Compliance.Domain.Interfaces;

namespace Compliance.Application.Queries.Regulations;

// ── Get All Regulations ────────────────────────────────────────────────────────

public record GetRegulationsQuery : IQuery<List<RegulationProfileResponse>>;

public class GetRegulationsQueryHandler(
    IRegulationProfileRepository regulationRepo,
    IConsentPurposeRepository purposeRepo
) : IQueryHandler<GetRegulationsQuery, List<RegulationProfileResponse>>
{
    public async Task<Result<List<RegulationProfileResponse>>> Handle(
        GetRegulationsQuery request, CancellationToken ct)
    {
        var regulations = await regulationRepo.GetAllActiveAsync(ct);

        var responses = new List<RegulationProfileResponse>();
        foreach (var reg in regulations)
        {
            var purposes = await purposeRepo.GetByRegulationAsync(reg.Id, ct);
            var purposeResponses = purposes.Select(p => new ConsentPurposeResponse(
                p.Id.ToString(), p.Key, p.Name, p.NameAr, p.Description,
                p.LegalBasis, p.IsRequired, p.SortOrder
            )).ToList();

            responses.Add(new RegulationProfileResponse(
                reg.Id.ToString(), reg.Code, reg.Name, reg.Jurisdiction,
                reg.DsrDeadlineDays, reg.ReferenceUrl, reg.IsActive, purposeResponses
            ));
        }

        return Result.Success(responses);
    }
}

// ── Get Regulation By ID ───────────────────────────────────────────────────────

public record GetRegulationByIdQuery(string Id) : IQuery<RegulationProfileResponse>;

public class GetRegulationByIdQueryHandler(
    IRegulationProfileRepository regulationRepo,
    IConsentPurposeRepository purposeRepo
) : IQueryHandler<GetRegulationByIdQuery, RegulationProfileResponse>
{
    public async Task<Result<RegulationProfileResponse>> Handle(
        GetRegulationByIdQuery request, CancellationToken ct)
    {
        RegulationProfile? found = null;
        if (Guid.TryParse(request.Id, out var guid))
            found = await regulationRepo.GetByIdAsync(guid, ct);
        if (found is null)
            found = await regulationRepo.GetByCodeAsync(request.Id.ToUpperInvariant(), ct);
        if (found is null)
            return Result.Failure<RegulationProfileResponse>(Error.NotFound("Regulation not found"));

        var purposes = await purposeRepo.GetByRegulationAsync(found.Id, ct);
        var purposeResponses = purposes.Select(p => new ConsentPurposeResponse(
            p.Id.ToString(), p.Key, p.Name, p.NameAr, p.Description,
            p.LegalBasis, p.IsRequired, p.SortOrder
        )).ToList();

        return Result.Success(new RegulationProfileResponse(
            found.Id.ToString(), found.Code, found.Name, found.Jurisdiction,
            found.DsrDeadlineDays, found.ReferenceUrl, found.IsActive, purposeResponses
        ));
    }
}
