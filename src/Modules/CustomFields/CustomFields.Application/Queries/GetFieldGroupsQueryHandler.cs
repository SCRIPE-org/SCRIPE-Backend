using Core.Application.Common;
using AstraFlow.Mapper;
using AstraFlow.Mediator;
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

    public GetFieldGroupsQueryHandler(IFieldGroupRepository repository, IMapper mapper)
    {
        _repository = repository;
        _mapper = mapper;
    }

    public async Task<Result<IReadOnlyList<FieldGroupResponse>>> Handle(
        GetFieldGroupsQuery request, CancellationToken ct)
    {
        var items = await _repository.GetByEntityTypeAsync(request.EntityTypeKey, ct);
        IReadOnlyList<FieldGroupResponse> dtos = _mapper.Map<List<FieldGroupResponse>>(items);
        // Explicit Success<T>(...) call, not the bare-return implicit-operator idiom
        // GetCustomFieldsQueryHandler uses -- same reason GetEntityTypesQueryHandler
        // already avoids it: TValue = IReadOnlyList<T> (an interface) makes the
        // implicit Result<TValue>(TValue) conversion ambiguous for the compiler here.
        return Result<IReadOnlyList<FieldGroupResponse>>.Success(dtos);
    }
}
