using AstraFlow.Mapper;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using CustomFields.Application.DTOs;
using CustomFields.Domain.Interfaces;

namespace CustomFields.Application.Queries;

/// <summary>
/// Handler for <see cref="GetFieldGroupsQuery"/>.
/// </summary>
public sealed class GetFieldGroupsQueryHandler
    : IRequestHandler<GetFieldGroupsQuery, Result<IReadOnlyList<FieldGroupResponse>>>
{
    private readonly IFieldGroupRepository _repository;
    private readonly IMapper _mapper;
    private readonly IEntityTypeRegistry _entityTypes;
    private readonly ILocalizer _l;

    public GetFieldGroupsQueryHandler(
        IFieldGroupRepository repository,
        IMapper mapper,
        IEntityTypeRegistry entityTypes,
        ILocalizer localizer
    )
    {
        _repository = repository;
        _mapper = mapper;
        _entityTypes = entityTypes;
        _l = localizer;
    }

    public async Task<Result<IReadOnlyList<FieldGroupResponse>>> Handle(
        GetFieldGroupsQuery request,
        CancellationToken ct
    )
    {
        // Fix round 1 (M-6): same registry check CreateFieldGroupCommandHandler runs, so an
        // omitted or bogus entityTypeKey returns a clear Validation error instead of a
        // silently empty 200 -- an unregistered key naturally never matches any stored row's
        // EntityTypeKey, which is exactly why this previously returned an empty list rather
        // than any kind of failure.
        if (!_entityTypes.IsRegistered(request.EntityTypeKey))
        {
            return Error.Validation(
                ErrorCodes.InvalidFormat,
                _l["customFields.unknownEntityType", new { key = request.EntityTypeKey }]
            );
        }

        var items = await _repository.GetByEntityTypeAsync(request.EntityTypeKey, ct);
        IReadOnlyList<FieldGroupResponse> dtos = _mapper.Map<List<FieldGroupResponse>>(items);
        // Explicit Success<T>(...) call, not the bare-return implicit-operator idiom
        // GetCustomFieldsQueryHandler uses -- same reason GetEntityTypesQueryHandler
        // already avoids it: TValue = IReadOnlyList<T> (an interface) makes the
        // implicit Result<TValue>(TValue) conversion ambiguous for the compiler here.
        return Result<IReadOnlyList<FieldGroupResponse>>.Success(dtos);
    }
}
