using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Domain.Abstractions;
using Identity.Application.Abstractions;
using Identity.Domain.Interfaces;

namespace Identity.Application.Commands.UserGroup;

// ═══════════════════════════════════════════════════════════════
// ADD MEMBERS
// ═══════════════════════════════════════════════════════════════

/// <summary>
/// Executes the business operations for processing the <see cref="AddMembersToGroupCommand"/> command.
/// Integrates with ID parameter decryption checks, and localized response localization codes to validate rules, update records, and persist changes.
/// </summary>
public sealed class AddMembersToGroupCommandHandler
    : IRequestHandler<AddMembersToGroupCommand, Result>
{
    private readonly IUserGroupRepository _repo;
    private readonly IAdminRepository _adminRepository;
    private readonly ICurrentUser _currentUser;
    private readonly IIdEncryptionService _idEncryption;
    private readonly ILocalizer _l;

    /// <summary>
    /// Initializes a new instance of the <see cref="AddMembersToGroupCommandHandler"/> class.
    /// </summary>
    public AddMembersToGroupCommandHandler(
        IUserGroupRepository repo,
        IAdminRepository adminRepository,
        ICurrentUser currentUser,
        IIdEncryptionService idEncryption,
        ILocalizer localizer
    )
    {
        _repo = repo;
        _adminRepository = adminRepository;
        _currentUser = currentUser;
        _idEncryption = idEncryption;
        _l = localizer;
    }

    /// <summary>
    /// Handles the add members to group operation.
    /// </summary>
    public async Task<Result> Handle(AddMembersToGroupCommand request, CancellationToken ct)
    {
        var groupIdDecrypted = _idEncryption.TryDecrypt(request.GroupId);
        if (groupIdDecrypted is null || groupIdDecrypted == Guid.Empty)
            return Error.Validation(
                ErrorCodes.InvalidId,
                _l["entity.invalidId", new { entity = _l.Entity("userGroup") }]
            );
        var groupId = groupIdDecrypted.Value;

        var group = await _repo.GetByIdAsync(groupId, ct);
        if (group == null)
            return Error.NotFound(
                ErrorCodes.NotFound,
                _l["entity.notFound", new { entity = _l.Entity("userGroup") }]
            );

        if (!_currentUser.HasPermissionForTenant("user_groups.update", group.TenantId))
        {
            return Error.NotFound(
                ErrorCodes.NotFound,
                _l["entity.notFound", new { entity = _l.Entity("userGroup") }]
            );
        }

        var adminIds = request
            .AdminIds.Select(id => _idEncryption.TryDecrypt(id))
            .Where(id => id.HasValue && id.Value != Guid.Empty)
            .Select(id => id!.Value)
            .ToList();

        var distinctAdminIds = adminIds.Distinct().ToList();
        if (distinctAdminIds.Count == 0)
            return Error.Validation(ErrorCodes.ValidationFailed, "No valid admin IDs provided");

        var existingAdminIds = await _adminRepository.GetExistingIdsIgnoreFiltersAsync(
            distinctAdminIds,
            group.TenantId,
            ct
        );
        if (existingAdminIds.Count != distinctAdminIds.Count)
        {
            return Error.NotFound(
                ErrorCodes.NotFound,
                _l["entity.notFound", new { entity = _l.Entity("admin") }]
            );
        }

        await _repo.AddMembersAsync(groupId, distinctAdminIds, ct);

        return Result.Success();
    }
}
