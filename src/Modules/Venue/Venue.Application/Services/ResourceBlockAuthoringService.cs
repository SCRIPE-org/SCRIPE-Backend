using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Application.Scheduling;
using Core.Domain.Abstractions;
using Core.Domain.Primitives;
using Microsoft.Extensions.Logging;
using Venue.Application.Abstractions;
using Venue.Application.Authorization;
using Venue.Domain.Entities;
using Venue.Domain.Interfaces;

namespace Venue.Application.Services;

/// <summary>
/// Shared application policy for the two distinct, existing resource-block aggregates. It shares
/// only mechanics (tenant/scope/timezone/CAS), never their domain identity or precedence source.
/// </summary>
public sealed class ResourceBlockAuthoringService
{
    private readonly ISchedulableResourceRepository _resources;
    private readonly IBlackoutRepository _blackouts;
    private readonly IMaintenanceBlockRepository _maintenance;
    private readonly IVenueUnitOfWork _unitOfWork;
    private readonly IIdEncryptionService _ids;
    private readonly ILocalizer _l;
    private readonly ICurrentUser _currentUser;
    private readonly VenueOperationalScopeGuard _scope;
    private readonly ILogger<ResourceBlockAuthoringService> _logger;

    public ResourceBlockAuthoringService(
        ISchedulableResourceRepository resources,
        IBlackoutRepository blackouts,
        IMaintenanceBlockRepository maintenance,
        IVenueUnitOfWork unitOfWork,
        IIdEncryptionService ids,
        ILocalizer localizer,
        ICurrentUser currentUser,
        VenueOperationalScopeGuard scope,
        ILogger<ResourceBlockAuthoringService> logger
    )
    {
        _resources = resources;
        _blackouts = blackouts;
        _maintenance = maintenance;
        _unitOfWork = unitOfWork;
        _ids = ids;
        _l = localizer;
        _currentUser = currentUser;
        _scope = scope;
        _logger = logger;
    }

    public async Task<Result<string>> CreateBlackoutAsync(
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

        var entity = new Blackout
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
        await _blackouts.AddAsync(entity, ct);
        await _unitOfWork.SaveChangesAsync(ct);
        Log(
            "created",
            "blackout",
            entity.Id,
            entity.ResourceId,
            entity.HardBlock,
            entity.StartUtc,
            entity.EndUtc
        );
        return _ids.Encrypt(entity.Id);
    }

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

    public async Task<Result> UpdateBlackoutAsync(
        string id,
        string timeZoneId,
        DateTime startLocal,
        DateTime endLocal,
        bool hardBlock,
        string reason,
        long expectedVersion,
        CancellationToken ct
    )
    {
        var decrypted = Decrypt(id, "blackout");
        if (!decrypted.IsSuccess)
            return decrypted.Error;
        var snapshot = await _blackouts.GetSnapshotAsync(decrypted.Value, ct);
        if (snapshot is null)
            return NotFound("blackout");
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
            () => _blackouts.TryAdvanceVersionAsync(snapshot.Id, expectedVersion, ct),
            () => _blackouts.GetForUpdateAsync(snapshot.Id, ct),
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
                    "blackout",
                    entity.Id,
                    entity.ResourceId,
                    entity.HardBlock,
                    entity.StartUtc,
                    entity.EndUtc
                ),
            "blackout",
            ct
        );
    }

    public async Task<Result> UpdateMaintenanceBlockAsync(
        string id,
        string timeZoneId,
        DateTime startLocal,
        DateTime endLocal,
        bool hardBlock,
        string reason,
        long expectedVersion,
        CancellationToken ct
    )
    {
        var decrypted = Decrypt(id, "maintenance");
        if (!decrypted.IsSuccess)
            return decrypted.Error;
        var snapshot = await _maintenance.GetSnapshotAsync(decrypted.Value, ct);
        if (snapshot is null)
            return NotFound("maintenance");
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

    public async Task<Result> DeleteBlackoutAsync(
        string id,
        long expectedVersion,
        CancellationToken ct
    ) =>
        await DeleteAsync(
            id,
            expectedVersion,
            "blackout",
            _blackouts.GetSnapshotAsync,
            _blackouts.TryAdvanceVersionAsync,
            _blackouts.GetForUpdateAsync,
            _blackouts.Delete,
            entity => entity.ResourceId,
            ct
        );

    public async Task<Result> DeleteMaintenanceBlockAsync(
        string id,
        long expectedVersion,
        CancellationToken ct
    ) =>
        await DeleteAsync(
            id,
            expectedVersion,
            "maintenance",
            _maintenance.GetSnapshotAsync,
            _maintenance.TryAdvanceVersionAsync,
            _maintenance.GetForUpdateAsync,
            _maintenance.Delete,
            entity => entity.ResourceId,
            ct
        );

    private async Task<Result> DeleteAsync<TEntity>(
        string id,
        long expectedVersion,
        string kind,
        Func<Guid, CancellationToken, Task<TEntity?>> snapshot,
        Func<Guid, long, CancellationToken, Task<int>> advance,
        Func<Guid, CancellationToken, Task<TEntity?>> forUpdate,
        Action<TEntity> delete,
        Func<TEntity, Guid> resourceId,
        CancellationToken ct
    )
        where TEntity : AuditableEntity<Guid>, ITenantAwareEntity
    {
        var decrypted = Decrypt(id, kind);
        if (!decrypted.IsSuccess)
            return decrypted.Error;
        if (expectedVersion < 1)
            return Error.Validation(ErrorCodes.Range, _l["availability.blockVersionInvalid"]);
        var original = await snapshot(decrypted.Value, ct);
        if (original is null)
            return NotFound(kind);
        var scopeResult = await EnsureResourceScopeAsync(resourceId(original), ct);
        if (!scopeResult.IsSuccess)
            return scopeResult.Error;

        await _unitOfWork.BeginTransactionAsync(ct);
        try
        {
            if (await advance(original.Id, expectedVersion, ct) == 0)
            {
                await _unitOfWork.RollbackTransactionAsync(ct);
                return Error.Conflict(
                    ErrorCodes.ConcurrencyConflict,
                    _l["availability.blockStale"]
                );
            }
            var entity = await forUpdate(original.Id, ct);
            if (entity is null)
            {
                await _unitOfWork.RollbackTransactionAsync(ct);
                return NotFound(kind);
            }
            delete(entity);
            await _unitOfWork.CommitTransactionAsync(ct);
            _logger.LogInformation(
                "Venue resource block deleted. Kind={Kind} BlockId={BlockId} ResourceId={ResourceId}",
                kind,
                entity.Id,
                resourceId(entity)
            );
            return Result.Success();
        }
        catch
        {
            await _unitOfWork.RollbackTransactionAsync(ct);
            throw;
        }
    }

    private async Task<Result> AdvanceAndUpdateAsync<TEntity>(
        Func<Task<int>> advance,
        Func<Task<TEntity?>> forUpdate,
        Action<TEntity> apply,
        Action<TEntity> log,
        string kind,
        CancellationToken ct
    )
        where TEntity : AuditableEntity<Guid>
    {
        await _unitOfWork.BeginTransactionAsync(ct);
        try
        {
            if (await advance() == 0)
            {
                await _unitOfWork.RollbackTransactionAsync(ct);
                return Error.Conflict(
                    ErrorCodes.ConcurrencyConflict,
                    _l["availability.blockStale"]
                );
            }
            var entity = await forUpdate();
            if (entity is null)
            {
                await _unitOfWork.RollbackTransactionAsync(ct);
                return NotFound(kind);
            }
            apply(entity);
            await _unitOfWork.CommitTransactionAsync(ct);
            log(entity);
            return Result.Success();
        }
        catch
        {
            await _unitOfWork.RollbackTransactionAsync(ct);
            throw;
        }
    }

    private async Task<Result<BlockInput>> ResolveCreateInputAsync(
        string resourceId,
        string timeZoneId,
        DateTime startLocal,
        DateTime endLocal,
        string reason,
        CancellationToken ct
    )
    {
        var tenantId = _currentUser.EffectiveTenantId;
        if (!tenantId.HasValue)
            return Error.Unauthorized(ErrorCodes.NotAuthenticated, "A tenant context is required.");
        var decrypted = _ids.TryDecrypt(resourceId);
        if (!decrypted.HasValue || decrypted == Guid.Empty)
            return Error.Validation(
                ErrorCodes.InvalidFormat,
                _l["entity.invalidId", new { entity = _l.Entity("schedulableResource") }]
            );
        var resource = await _resources.GetByIdAsync(decrypted.Value, ct);
        if (resource is null || resource.IsDeleted)
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("schedulableResource"));
        var scopeResult = await _scope.EnsureCanAccessAsync(resource, ct);
        if (!scopeResult.IsSuccess)
            return scopeResult.Error;
        var interval = ValidateInterval(timeZoneId, startLocal, endLocal, reason);
        return interval.IsSuccess
            ? new BlockInput(
                tenantId.Value,
                resource.Id,
                interval.Value.StartUtc,
                interval.Value.EndUtc,
                timeZoneId,
                interval.Value.Reason
            )
            : interval.Error;
    }

    private async Task<Result<IntervalInput>> ResolveUpdateInputAsync(
        Guid resourceId,
        string timeZoneId,
        DateTime startLocal,
        DateTime endLocal,
        string reason,
        long expectedVersion,
        CancellationToken ct
    )
    {
        if (expectedVersion < 1)
            return Error.Validation(ErrorCodes.Range, _l["availability.blockVersionInvalid"]);
        var scopeResult = await EnsureResourceScopeAsync(resourceId, ct);
        if (!scopeResult.IsSuccess)
            return scopeResult.Error;
        return ValidateInterval(timeZoneId, startLocal, endLocal, reason);
    }

    private async Task<Result> EnsureResourceScopeAsync(Guid resourceId, CancellationToken ct)
    {
        var resource = await _resources.GetByIdAsync(resourceId, ct);
        if (resource is null || resource.IsDeleted)
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("schedulableResource"));
        return await _scope.EnsureCanAccessAsync(resource, ct);
    }

    private Result<IntervalInput> ValidateInterval(
        string timeZoneId,
        DateTime startLocal,
        DateTime endLocal,
        string reason
    )
    {
        var normalizedReason = reason?.Trim();
        if (string.IsNullOrWhiteSpace(normalizedReason) || normalizedReason.Length > 500)
            return Error.Validation(ErrorCodes.Required, _l.Required("reason"));
        var tzResult = TimeZoneContext.Create(timeZoneId);
        if (!tzResult.IsSuccess)
            return tzResult.Error;
        var start = tzResult.Value.ToUtc(startLocal);
        if (!start.IsSuccess)
            return start.Error;
        var end = tzResult.Value.ToUtc(endLocal);
        if (!end.IsSuccess)
            return end.Error;
        if (end.Value <= start.Value)
            return Error.Validation(ErrorCodes.Range, _l["availability.blockIntervalInvalid"]);
        return new IntervalInput(start.Value, end.Value, normalizedReason);
    }

    private Result<Guid> Decrypt(string id, string kind)
    {
        var decrypted = _ids.TryDecrypt(id);
        return decrypted.HasValue && decrypted != Guid.Empty ? decrypted.Value : NotFound(kind);
    }

    private Error NotFound(string kind) =>
        Error.NotFound(ErrorCodes.NotFound, _l[$"availability.{kind}NotFound"]);

    private void Log(
        string operation,
        string kind,
        Guid id,
        Guid resourceId,
        bool hardBlock,
        DateTime startUtc,
        DateTime endUtc
    ) =>
        _logger.LogInformation(
            "Venue resource block {Operation}. Kind={Kind} BlockId={BlockId} ResourceId={ResourceId} HardBlock={HardBlock} StartUtc={StartUtc} EndUtc={EndUtc}",
            operation,
            kind,
            id,
            resourceId,
            hardBlock,
            startUtc,
            endUtc
        );

    private sealed record BlockInput(
        Guid TenantId,
        Guid ResourceId,
        DateTime StartUtc,
        DateTime EndUtc,
        string TimeZoneId,
        string Reason
    );

    private sealed record IntervalInput(DateTime StartUtc, DateTime EndUtc, string Reason);
}
