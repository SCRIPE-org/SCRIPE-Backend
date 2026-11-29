using AstraFlow.Mapper;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using CustomFields.Application.Abstractions;
using CustomFields.Application.DTOs;
using CustomFields.Domain.Interfaces;

namespace CustomFields.Application.Queries;

/// <summary>
/// Handler for GetCustomFieldByIdQuery
/// </summary>
public sealed class GetCustomFieldByIdQueryHandler
    : IRequestHandler<GetCustomFieldByIdQuery, Result<CustomFieldResponse>>
{
    private readonly ICustomFieldRepository _repository;
    private readonly IFieldDefinitionRepository _fieldDefinitions;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IMapper _mapper;
    private readonly ILocalizer _l;
    private readonly ICustomFieldScopePolicy _scopePolicy;

    public GetCustomFieldByIdQueryHandler(
        ICustomFieldRepository repository,
        IFieldDefinitionRepository fieldDefinitions,
        IIdEncryptionService idEncryption,
        IMapper mapper,
        ILocalizer localizer,
        ICustomFieldScopePolicy scopePolicy
    )
    {
        _repository = repository;
        _fieldDefinitions = fieldDefinitions;
        _idEncryption = idEncryption;
        _mapper = mapper;
        _l = localizer;
        _scopePolicy = scopePolicy;
    }

    public async Task<Result<CustomFieldResponse>> Handle(
        GetCustomFieldByIdQuery request,
        CancellationToken ct
    )
    {
        var decrypted = _idEncryption.TryDecrypt(request.Id);
        if (decrypted is null || decrypted == Guid.Empty)
        {
            return Error.NotFound(
                ErrorCodes.InvalidId,
                _l["entity.invalidId", new { entity = _l.Entity("customField") }]
            );
        }
        var id = decrypted.Value;

        var entity = await _repository.GetByIdAsync(id, ct);
        if (entity == null || entity.IsDeleted)
        {
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("customField"));
        }

        var response = _mapper.Map<CustomFieldResponse>(entity);
        var scope = _scopePolicy.ResolveExistingScope(entity);
        response = response with
        {
            Scope = scope.Scope,
            IsGlobal = scope.IsGloballyAvailable,
            IsInherited = scope.IsInherited,
            CanManage = scope.CanManage,
        };

        // Wave 5 row 5.2: FieldGroupId lives on the FieldDefinition twin, not on
        // CustomField -- see CustomFieldResponse's own doc comment for why this
        // supplemental lookup (rather than a mapping-rule field) exists at all. Id is
        // the source CustomField.Id reused verbatim (D2), so this is a direct lookup,
        // no join. A field that predates any backfill (no twin yet) simply reports no
        // group, same silent-skip convention every other twin-absent path in this
        // module already uses.
        var twin = await _fieldDefinitions.GetByIdAsync(id, ct);
        if (twin is not null && twin.FieldGroupId is { } groupId)
        {
            response = response with { FieldGroupId = _idEncryption.Encrypt(groupId) };
        }

        return response;
    }
}
