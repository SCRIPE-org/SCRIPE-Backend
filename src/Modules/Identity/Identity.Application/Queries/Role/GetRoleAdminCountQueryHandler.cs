using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using AstraFlow.Mediator;
using Identity.Domain.Interfaces;

namespace Identity.Application.Queries.Role;

/// <summary>
/// Handler for GetRoleAdminCountQuery
/// </summary>
public sealed class GetRoleAdminCountQueryHandler
    : IRequestHandler<GetRoleAdminCountQuery, Result<int>>
{
    private readonly IRoleRepository _roleRepository;
    private readonly IIdEncryptionService _idEncryption;
    private readonly ILocalizer _l;

    public GetRoleAdminCountQueryHandler(
        IRoleRepository roleRepository,
        IIdEncryptionService idEncryption,
        ILocalizer localizer
    )
    {
        _roleRepository = roleRepository;
        _idEncryption = idEncryption;
        _l = localizer;
    }

    public async Task<Result<int>> Handle(
        GetRoleAdminCountQuery request,
        CancellationToken ct
    )
    {
        var decryptedId = _idEncryption.Decrypt(request.Id);
        if (decryptedId == Guid.Empty)
        {
            return Error.NotFound(
                ErrorCodes.InvalidId,
                _l["entity.invalidId", new { entity = _l.Entity("role") }]
            );
        }

        var count = await _roleRepository.CountAdminsWithRoleAsync(
            decryptedId,
            ct
        );
        return Result<int>.Success(count);
    }
}
