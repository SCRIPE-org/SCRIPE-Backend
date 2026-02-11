using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Messaging;
using Identity.Application.Abstractions;
using Identity.Domain.Interfaces;

namespace Identity.Application.Commands.RecycleBin;

/// <summary>
/// Command to restore a soft-deleted item from the recycle bin
/// </summary>
public sealed record RestoreDeletedItemCommand(string EntityType, string Id) : ICommand;

/// <summary>
/// Handler for RestoreDeletedItemCommand.
/// Restores a single soft-deleted entity by setting IsDeleted=false.
/// </summary>
public sealed class RestoreDeletedItemCommandHandler : ICommandHandler<RestoreDeletedItemCommand>
{
    private readonly IRecycleBinRepository _recycleBinRepository;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IAdminPermissionCache _permissionCache;

    public RestoreDeletedItemCommandHandler(
        IRecycleBinRepository recycleBinRepository,
        IIdEncryptionService idEncryption,
        IAdminPermissionCache permissionCache
    )
    {
        _recycleBinRepository = recycleBinRepository;
        _idEncryption = idEncryption;
        _permissionCache = permissionCache;
    }

    public async Task<Result> Handle(RestoreDeletedItemCommand request, CancellationToken ct)
    {
        var id = _idEncryption.Decrypt(request.Id);
        if (id == Guid.Empty)
        {
            return Error.Validation("Invalid ID");
        }

        var entityType = request.EntityType.ToLowerInvariant();

        return entityType switch
        {
            "tenant" => await RestoreTenantAsync(id, ct),
            "admin" => await RestoreAdminAsync(id, ct),
            "user" => await RestoreUserAsync(id, ct),
            "role" => await RestoreRoleAsync(id, ct),
            _ => Error.Validation($"Unknown entity type: {request.EntityType}"),
        };
    }

    private async Task<Result> RestoreTenantAsync(Guid id, CancellationToken ct)
    {
        var entity = await _recycleBinRepository.RestoreTenantAsync(id, ct);
        if (entity == null)
            return Error.NotFound("Deleted tenant not found");

        // Cascade-restore all child entities (admins, roles, users) and re-apply guardian flags
        await _recycleBinRepository.CascadeRestoreTenantChildrenAsync(id, ct);

        // Cascade restore affects multiple admins and roles — invalidate all
        _permissionCache.InvalidateAll();

        return Result.Success();
    }

    private async Task<Result> RestoreAdminAsync(Guid id, CancellationToken ct)
    {
        var entity = await _recycleBinRepository.RestoreAdminAsync(id, ct);
        if (entity == null)
            return Error.NotFound("Deleted admin not found");

        // Clear the empty-permission cache entry so next request loads real permissions
        _permissionCache.InvalidateAdmin(id);
        return Result.Success();
    }

    private async Task<Result> RestoreUserAsync(Guid id, CancellationToken ct)
    {
        var entity = await _recycleBinRepository.RestoreUserAsync(id, ct);
        return entity != null ? Result.Success() : Error.NotFound("Deleted user not found");
    }

    private async Task<Result> RestoreRoleAsync(Guid id, CancellationToken ct)
    {
        var entity = await _recycleBinRepository.RestoreRoleAsync(id, ct);
        if (entity == null)
            return Error.NotFound("Deleted role not found");

        // Admins with this role need their cached permissions updated
        _permissionCache.InvalidateAll();
        return Result.Success();
    }
}
