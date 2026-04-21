using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Application.Messaging;
using Core.Domain.Abstractions;
using Identity.Application.Abstractions;
using Identity.Domain.Interfaces;

namespace Identity.Application.Commands.UserGroup;


// â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•
// REMOVE MEMBER
// â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•

public sealed class RemoveMemberFromGroupCommandHandler
    : ICommandHandler<RemoveMemberFromGroupCommand>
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
        var groupId = _idEncryption.Decrypt(request.GroupId);
        var adminId = _idEncryption.Decrypt(request.AdminId);

        if (groupId == Guid.Empty || adminId == Guid.Empty)
            return Error.Validation(ErrorCodes.InvalidId, "Invalid group or admin ID");

        var removed = await _repo.RemoveMemberAsync(groupId, adminId, ct);
        if (!removed)
            return Error.NotFound(ErrorCodes.NotFound, "Member not found in this group");

        return Result.Success();
    }
}
