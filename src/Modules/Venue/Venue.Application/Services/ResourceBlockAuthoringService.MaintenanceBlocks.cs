using Core.Application.Common;
using Venue.Domain.Entities;

namespace Venue.Application.Services;

/// <summary>
/// Maintenance block authoring operations for <see cref="ResourceBlockAuthoringService"/>.
/// </summary>
public sealed partial class ResourceBlockAuthoringService
{
    /// <summary>
    /// Creates a new resource-scoped maintenance block after converting local timestamps to UTC.
    /// </summary>
    public async Task<Result<string>> CreateMaintenanceBlockAsync(
        string resourceId,
        string timeZoneId,
        DateTime startLocal,
        DateTime endLocal,
        bool hardBlock,
        string reason,
        CancellationToken ct
    )
    {
        var input = await ResolveCreateInputAsync(
            resourceId,
            timeZoneId,
            startLocal,
            endLocal,
            reason,
            ct
        );
        if (!input.IsSuccess)
            return input.Error;

        var entity = new MaintenanceBlock
        {
            Id = Guid.NewGuid(),
            TenantId = input.Value.TenantId,
            ResourceId = input.Value.ResourceId,
            StartUtc = input.Value.StartUtc,
            EndUtc = input.Value.EndUtc,
            TimeZoneId = input.Value.TimeZoneId,
            HardBlock = hardBlock,
            Reason = input.Value.Reason,
        };
        await _maintenance.AddAsync(entity, ct);
        await _unitOfWork.SaveChangesAsync(ct);
        Log(
            "created",
            "maintenance",
            entity.Id,
            entity.ResourceId,
            entity.HardBlock,
            entity.StartUtc,
            entity.EndUtc
        );
        return _ids.Encrypt(entity.Id);
    }

    /// <summary>
    /// Updates an existing maintenance block guarded by version-based optimistic concurrency.
    /// </summary>
    public Task<Result> UpdateMaintenanceBlockAsync(
        string id,
        string timeZoneId,
        DateTime startLocal,
        DateTime endLocal,
        bool hardBlock,
        string reason,
        long expectedVersion,
        CancellationToken ct
    ) =>
        UpdateMaintenanceBlockAsync(
            id,
            timeZoneId,
            startLocal,
            endLocal,
            hardBlock,
            reason,
            expectedVersion,
            null,
            ct
        );

    /// <summary>
    /// Updates an existing maintenance block guarded by both <paramref name="expectedVersion"/>
    /// and optional <paramref name="rowVersion"/> optimistic concurrency checks.
    /// </summary>
    public async Task<Result> UpdateMaintenanceBlockAsync(
        string id,
        string timeZoneId,
        DateTime startLocal,
        DateTime endLocal,
        bool hardBlock,
        string reason,
        long expectedVersion,
        byte[]? rowVersion,
        CancellationToken ct
    )
    {
        var decrypted = Decrypt(id, "maintenance");
        if (!decrypted.IsSuccess)
            return decrypted.Error;
        var snapshot = await _maintenance.GetSnapshotAsync(decrypted.Value, ct);
        if (snapshot is null)
            return NotFound("maintenance");
        var versionCheck = ValidateConcurrencyToken(
            snapshot.RowVersion,
            expectedVersion,
            rowVersion
        );
        if (!versionCheck.IsSuccess)
            return versionCheck.Error;
        var validated = await ResolveUpdateInputAsync(
            snapshot.ResourceId,
            timeZoneId,
            startLocal,
            endLocal,
            reason,
            expectedVersion,
            ct
        );
        if (!validated.IsSuccess)
            return validated.Error;

        return await AdvanceAndUpdateAsync(
            () => _maintenance.TryAdvanceVersionAsync(snapshot.Id, expectedVersion, ct),
            () => _maintenance.GetForUpdateAsync(snapshot.Id, ct),
            entity =>
            {
                entity.StartUtc = validated.Value.StartUtc;
                entity.EndUtc = validated.Value.EndUtc;
                entity.TimeZoneId = timeZoneId;
                entity.HardBlock = hardBlock;
                entity.Reason = validated.Value.Reason;
            },
            entity =>
                Log(
                    "updated",
                    "maintenance",
                    entity.Id,
                    entity.ResourceId,
                    entity.HardBlock,
                    entity.StartUtc,
                    entity.EndUtc
                ),
            "maintenance",
            ct
        );
    }

    /// <summary>
    /// Soft-deletes a maintenance block guarded by version-based optimistic concurrency.
    /// </summary>
    public Task<Result> DeleteMaintenanceBlockAsync(
        string id,
        long expectedVersion,
        CancellationToken ct
    ) => DeleteMaintenanceBlockAsync(id, expectedVersion, null, ct);

    /// <summary>
    /// Soft-deletes a maintenance block guarded by both <paramref name="expectedVersion"/>
    /// and optional <paramref name="rowVersion"/> optimistic concurrency checks.
    /// </summary>
    public Task<Result> DeleteMaintenanceBlockAsync(
        string id,
        long expectedVersion,
        byte[]? rowVersion,
        CancellationToken ct
    ) =>
        DeleteAsync(
            id,
            expectedVersion,
            rowVersion,
            "maintenance",
            _maintenance.GetSnapshotAsync,
            _maintenance.TryAdvanceVersionAsync,
            _maintenance.GetForUpdateAsync,
            _maintenance.Delete,
            entity => entity.ResourceId,
            entity => entity.RowVersion,
            ct
        );
}
