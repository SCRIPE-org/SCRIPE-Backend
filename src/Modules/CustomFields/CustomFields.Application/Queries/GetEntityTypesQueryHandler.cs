using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using CustomFields.Application.DTOs;

namespace CustomFields.Application.Queries;

/// <summary>
/// Handler for <see cref="GetEntityTypesQuery"/>. Retrieves all registered entity types from <see cref="IEntityTypeRegistry"/>.
/// </summary>
public sealed class GetEntityTypesQueryHandler
    : IRequestHandler<GetEntityTypesQuery, Result<IReadOnlyList<EntityTypeResponse>>>
{
    private readonly IEntityTypeRegistry _registry;

    public GetEntityTypesQueryHandler(IEntityTypeRegistry registry)
    {
        _registry = registry;
    }

    public Task<Result<IReadOnlyList<EntityTypeResponse>>> Handle(
        GetEntityTypesQuery request,
        CancellationToken ct
    )
    {
        IReadOnlyList<EntityTypeResponse> items = _registry
            .GetAll()
            .Select(t => new EntityTypeResponse(
                t.Key,
                t.OwningModule,
                t.DisplayNameEn,
                t.DisplayNameAr,
                t.HasFrontendScreen,
                // The registry has carried this since it was introduced; this projection
                // simply dropped it, which is what left the frontend with no way to map a
                // permission resource to its entity types. See the DTO's own remarks.
                t.PermissionResource
            ))
            .ToList();

        return Task.FromResult(Result<IReadOnlyList<EntityTypeResponse>>.Success(items));
    }
}
