using AstraFlow.Mapper;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Contacts.Application.DTOs;
using Contacts.Application.Mapping;
using Contacts.Domain.Interfaces;

namespace Contacts.Application.Queries;

/// <summary>
/// Handler for GetMergeCandidateByIdQuery
/// </summary>
public sealed class GetMergeCandidateByIdQueryHandler
    : IRequestHandler<GetMergeCandidateByIdQuery, Result<MergeCandidateResponse>>
{
    private readonly IMergeCandidateRepository _repository;
    private readonly SecureIdMapper _ids;
    private readonly ILocalizer _l;

    public GetMergeCandidateByIdQueryHandler(
        IMergeCandidateRepository repository,
        SecureIdMapper ids,
        ILocalizer localizer
    )
    {
        _repository = repository;
        _ids = ids;
        _l = localizer;
    }

    public async Task<Result<MergeCandidateResponse>> Handle(
        GetMergeCandidateByIdQuery request,
        CancellationToken ct
    )
    {
        if (request.Id == Guid.Empty)
        {
            return Error.NotFound(
                ErrorCodes.InvalidId,
                _l["entity.invalidId", new { entity = _l.Entity("contactMergeCandidate") }]
            );
        }
        var id = request.Id;

        var entity = await _repository.GetByIdAsync(id, ct);
        if (entity == null || entity.IsDeleted)
        {
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("contactMergeCandidate"));
        }

        return entity.ToResponse(_ids);
    }
}
