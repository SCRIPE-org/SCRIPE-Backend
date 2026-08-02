using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using AstraFlow.Mediator;
using Core.Domain.Abstractions;
using Identity.Application.Abstractions;
using Identity.Domain.Interfaces;

namespace Identity.Application.Commands.UserGroup;


// ═══════════════════════════════════════════════════════════════
// REMOVE MEMBER
// ═══════════════════════════════════════════════════════════════

/// <summary>
/// Executes the business operations for processing the <see cref="RemoveMemberFromGroup"/> command.
/// Integrates with ID parameter decryption checks to validate rules, update records, and persist changes.
/// </summary>
public sealed class RemoveMemberFromGroupCommandHandler
    : IRequestHandler<RemoveMemberFromGroupCommand, Result>
{
    private readonly IUserGroupRepository _repo;
    private readonly IIdEncryptionService _idEncryption;

    public RemoveMemberFromGroupCommandHandler(
        IUserGroupRepository repo,
        IIdEncryptionService idEncryption
    )
    {
        _repo = repo;
        _idEncryption = idEncryption;
    }

    public async Task<Result> Handle(RemoveMemberFromGroupCommand request, CancellationToken ct)
    {
        var groupIdDecrypted = _idEncryption.TryDecrypt(request.GroupId);
        var adminIdDecrypted = _idEncryption.TryDecrypt(request.AdminId);

        if (groupIdDecrypted is null || groupIdDecrypted == Guid.Empty
            || adminIdDecrypted is null || adminIdDecrypted == Guid.Empty)
            return Error.Validation(ErrorCodes.InvalidId, "Invalid group or admin ID");
        var groupId = groupIdDecrypted.Value;
        var adminId = adminIdDecrypted.Value;

        var removed = await _repo.RemoveMemberAsync(groupId, adminId, ct);
        if (!removed)
            return Error.NotFound(ErrorCodes.NotFound, "Member not found in this group");

        return Result.Success();
    }
}
