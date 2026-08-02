using AstraFlow.Mapper;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using AstraFlow.Mediator;
using Identity.Application.DTOs.Admin;
using Identity.Domain.Interfaces;

namespace Identity.Application.Queries.Admin;

/// <summary>
/// Handler for GetAdminRolesQuery
/// </summary>
public sealed class GetAdminRolesQueryHandler
    : IRequestHandler<GetAdminRolesQuery, Result<List<AdminRoleResponse>>>
{
    private readonly IAdminRepository _adminRepository;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IMapper _mapper;
    private readonly ILocalizer _l;

    public GetAdminRolesQueryHandler(
        IAdminRepository adminRepository,
        IIdEncryptionService idEncryption,
        IMapper mapper,
        ILocalizer localizer
    )
    {
        _adminRepository = adminRepository;
        _idEncryption = idEncryption;
        _mapper = mapper;
        _l = localizer;
    }

    public async Task<Result<List<AdminRoleResponse>>> Handle(
        GetAdminRolesQuery request,
        CancellationToken ct
    )
    {
        var idDecrypted = _idEncryption.TryDecrypt(request.AdminId);
        if (idDecrypted is null || idDecrypted == Guid.Empty)
        {
            return Error.NotFound(
                ErrorCodes.InvalidId,
                _l["entity.invalidId", new { entity = _l.Entity("admin") }]
            );
        }
        var id = idDecrypted.Value;

        var admin = await _adminRepository.GetWithRolesAsync(id, ct);
        if (admin == null)
        {
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("admin"));
        }

        var activeRoles = admin.AdminRoles.Where(ar => !ar.IsDeleted).ToList();
        return _mapper.Map<List<AdminRoleResponse>>(activeRoles);
    }
}
