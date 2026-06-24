using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using AstraFlow.Mediator;
using Core.Domain.Abstractions;
using Identity.Application.Abstractions;
using Identity.Domain.Interfaces;

namespace Identity.Application.Commands.UserGroup;


// ═══════════════════════════════════════════════════════════════
// SET ROLES
// ═══════════════════════════════════════════════════════════════

/// <summary>
/// Executes the business operations for processing the <see cref="SetGroupRoles"/> command.
/// Integrates with ID parameter decryption checks, and localized response localization codes to validate rules, update records, and persist changes.
/// </summary>
public sealed class SetGroupRolesCommandHandler : IRequestHandler<SetGroupRolesCommand, Result>
{
    private readonly IUserGroupRepository _repo;
    private readonly IIdEncryptionService _idEncryption;
    private readonly ILocalizer _l;

    public SetGroupRolesCommandHandler(
        IUserGroupRepository repo,
        IIdEncryptionService idEncryption,
        ILocalizer localizer
    )
    {
        _repo = repo;
        _idEncryption = idEncryption;
        _l = localizer;
    }

    public async Task<Result> Handle(SetGroupRolesCommand request, CancellationToken ct)
    {
        var groupId = _idEncryption.Decrypt(request.GroupId);
        if (groupId == Guid.Empty)
            return Error.Validation(
                ErrorCodes.InvalidId,
                _l["entity.invalidId", new { entity = _l.Entity("userGroup") }]
            );

        var group = await _repo.GetByIdAsync(groupId, ct);
        if (group == null)
            return Error.NotFound(
                ErrorCodes.NotFound,
                _l["entity.notFound", new { entity = _l.Entity("userGroup") }]
            );

        var roleIds = request
            .RoleIds.Select(id => _idEncryption.Decrypt(id))
            .Where(id => id != Guid.Empty)
            .ToList();

        await _repo.SetRolesAsync(groupId, roleIds, ct);

        return Result.Success();
    }
}
