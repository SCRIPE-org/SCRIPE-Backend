using Core.Application.Common;
using Core.Application.Localization;
using Core.Application.Scheduling;
using Core.Domain.Abstractions;
using Core.Domain.Primitives;
using Microsoft.Extensions.Logging;

namespace Venue.Application.Services;

/// <summary>
/// Shared concurrency, time conversion, and scoping helpers for <see cref="ResourceBlockAuthoringService"/>.
/// </summary>
public sealed partial class ResourceBlockAuthoringService
{
    private Result ValidateConcurrencyToken(
        byte[]? currentRowVersion,
        long expectedVersion,
        byte[]? requestedRowVersion
    )
    {
        if (requestedRowVersion is { Length: 0 })
        {
            return Error.Validation(
                ErrorCodes.ValidationFailed,
                _l["availability.blockVersionInvalid"]
            );
        }

        if (expectedVersion < 1)
            return Error.Validation(ErrorCodes.Range, _l["availability.blockVersionInvalid"]);

        if (
            requestedRowVersion is { Length: > 0 }
            && currentRowVersion is { Length: > 0 }
            && !currentRowVersion.SequenceEqual(requestedRowVersion)
        )
        {
            return Error.Conflict(ErrorCodes.ConcurrencyConflict, _l["availability.blockStale"]);
        }

        return Result.Success();
    }

    private async Task<Result> DeleteAsync<TEntity>(
        string id,
        long expectedVersion,
        byte[]? rowVersion,
        string kind,
        Func<Guid, CancellationToken, Task<TEntity?>> snapshot,
        Func<Guid, long, CancellationToken, Task<int>> advance,
        Func<Guid, CancellationToken, Task<TEntity?>> forUpdate,
        Action<TEntity> delete,
        Func<TEntity, Guid> resourceId,
        Func<TEntity, byte[]?> entityRowVersion,
        CancellationToken ct
    )
        where TEntity : AuditableEntity<Guid>, ITenantAwareEntity
    {
        var decrypted = Decrypt(id, kind);
        if (!decrypted.IsSuccess)
            return decrypted.Error;
        var original = await snapshot(decrypted.Value, ct);
        if (original is null)
            return NotFound(kind);
        var versionCheck = ValidateConcurrencyToken(
            entityRowVersion(original),
            expectedVersion,
            rowVersion
        );
        if (!versionCheck.IsSuccess)
            return versionCheck.Error;
        var scopeResult = await EnsureResourceScopeAsync(resourceId(original), ct);
        if (!scopeResult.IsSuccess)
            return scopeResult.Error;

        TEntity? deletedEntity = null;
        var txResult = await _unitOfWork.ExecuteInTransactionAsync<Result>(
            async token =>
            {
                deletedEntity = null;
                if (await advance(original.Id, expectedVersion, token) == 0)
                {
                    return Error.Conflict(
                        ErrorCodes.ConcurrencyConflict,
                        _l["availability.blockStale"]
                    );
                }
                var entity = await forUpdate(original.Id, token);
                if (entity is null)
                {
                    return NotFound(kind);
                }
                delete(entity);
                deletedEntity = entity;
                return Result.Success();
            },
            ct
        );

        if (txResult.IsSuccess && deletedEntity is not null)
        {
            _logger.LogInformation(
                "Venue resource block deleted. Kind={Kind} BlockId={BlockId} ResourceId={ResourceId}",
                kind,
                deletedEntity.Id,
                resourceId(deletedEntity)
            );
        }

        return txResult;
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
        TEntity? updatedEntity = null;
        var txResult = await _unitOfWork.ExecuteInTransactionAsync<Result>(
            async _ =>
            {
                updatedEntity = null;
                if (await advance() == 0)
                {
                    return Error.Conflict(
                        ErrorCodes.ConcurrencyConflict,
                        _l["availability.blockStale"]
                    );
                }
                var entity = await forUpdate();
                if (entity is null)
                {
                    return NotFound(kind);
                }
                apply(entity);
                updatedEntity = entity;
                return Result.Success();
            },
            ct
        );

        if (txResult.IsSuccess && updatedEntity is not null)
        {
            log(updatedEntity);
        }

        return txResult;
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
