using AutoMapper;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Messaging;
using Identity.Application.DTOs.Permission;
using Identity.Domain.Interfaces;

namespace Identity.Application.Queries.Permission;

/// <summary>
/// Handler for GetPermissionByIdQuery
/// </summary>
public sealed class GetPermissionByIdQueryHandler
    : IQueryHandler<GetPermissionByIdQuery, PermissionResponse>
{
    private readonly IPermissionRepository _permissionRepository;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IMapper _mapper;

    public GetPermissionByIdQueryHandler(
        IPermissionRepository permissionRepository,
        IIdEncryptionService idEncryption,
        IMapper mapper
    )
    {
        _permissionRepository = permissionRepository;
        _idEncryption = idEncryption;
        _mapper = mapper;
    }

    public async Task<Result<PermissionResponse>> Handle(
        GetPermissionByIdQuery request,
        CancellationToken ct
    )
    {
        var id = _idEncryption.Decrypt(request.Id);
        if (id == Guid.Empty)
        {
            return Error.NotFound("Invalid permission ID");
        }

        var permission = await _permissionRepository.GetByIdAsync(id, ct);
        if (permission == null)
        {
            return Error.NotFound("Permission not found");
        }

        return _mapper.Map<PermissionResponse>(permission);
    }
}
