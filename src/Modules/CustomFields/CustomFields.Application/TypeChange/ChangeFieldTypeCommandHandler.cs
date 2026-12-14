using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Application.RowLevelSecurity;
using Core.Domain.RowLevelSecurity;
using CustomFields.Application.Abstractions;
using CustomFields.Domain.Entities;
using CustomFields.Domain.Enums;
using CustomFields.Domain.Interfaces;
using Microsoft.Extensions.Logging;

namespace CustomFields.Application.TypeChange;

/// <summary>
/// Wave 6 row 6.2. Walks every stored value for a field, converts them, and changes the field's
/// declared type — or refuses and changes nothing.
///
/// <para>
/// <b>Dry run, then apply.</b> Phase one reads every value and asks
/// <see cref="ValueTypeConversion"/> what would happen, writing nothing. If any row would fail, the
/// whole command returns those rows and stops. Phase two runs only on a clean dry run: it captures a
/// P-9 snapshot of each value, converts it, and flips the declared type, all in one save.
/// </para>
///
/// <para>
/// The reason for two phases rather than convert-and-report is that a partially converted field is
/// corrupt in a way that hides itself. A Text-to-Number change leaving three unparseable rows holding
/// <c>ValueText</c> while the field declares Number means every read path looks in <c>ValueNumber</c>,
/// finds nothing, and renders those records as empty. The data is present and unreachable, which is
/// worse than either converting it or refusing to start.
/// </para>
/// </summary>
public sealed partial class ChangeFieldTypeCommandHandler
    : IRequestHandler<ChangeFieldTypeCommand, Result<ChangeFieldTypeResult>>
{
    /// <summary>
    /// Matches <c>BackfillEntityFieldValuesCommandHandler</c>'s batch size, the established shape for
    /// a long data walk in this module.
    /// </summary>
    private const int BatchSize = 500;

    /// <summary>
    /// How long a snapshot stays available for rollback. Short on purpose: the store holds plaintext
    /// prior values across every tenant, so it is a liability the moment it stops being a safety net.
    /// Seven days is long enough for a mistake to be noticed and reported through a support channel,
    /// and short enough that it is not a standing copy of the data.
    /// </summary>
    private static readonly TimeSpan RetentionWindow = TimeSpan.FromDays(7);

    private readonly ICustomFieldRepository _fields;
    private readonly IFieldDefinitionRepository _definitions;
    private readonly IFieldVersionRepository _versions;
    private readonly IEntityFieldValueRepository _values;
    private readonly IEntityFieldValueOptionRepository _valueOptions;
    private readonly IFieldValueSnapshotRepository _snapshots;
    private readonly ICustomFieldsUnitOfWork _uow;
    private readonly IIdEncryptionService _enc;
    private readonly ICurrentUser _currentUser;
    private readonly IDateTimeProvider _clock;
    private readonly ILogger<ChangeFieldTypeCommandHandler> _logger;
    private readonly ILocalizer _l;
    private readonly IRlsElevationScope? _rlsElevation;

    public ChangeFieldTypeCommandHandler(
        ICustomFieldRepository fields,
        IFieldDefinitionRepository definitions,
        IFieldVersionRepository versions,
        IEntityFieldValueRepository values,
        IEntityFieldValueOptionRepository valueOptions,
        IFieldValueSnapshotRepository snapshots,
        ICustomFieldsUnitOfWork uow,
        IIdEncryptionService enc,
        ICurrentUser currentUser,
        IDateTimeProvider clock,
        ILogger<ChangeFieldTypeCommandHandler> logger,
        ILocalizer localizer,
        IRlsElevationScope? rlsElevation = null
    )
    {
        _fields = fields;
        _definitions = definitions;
        _versions = versions;
        _values = values;
        _valueOptions = valueOptions;
        _snapshots = snapshots;
        _uow = uow;
        _enc = enc;
        _currentUser = currentUser;
        _clock = clock;
        _logger = logger;
        _l = localizer;
        _rlsElevation = rlsElevation;
    }

    public async Task<Result<ChangeFieldTypeResult>> Handle(
        ChangeFieldTypeCommand request,
        CancellationToken ct
    )
    {
        // Defence in depth. The endpoint is permission-gated, but a one-shot operation that rewrites
        // stored data across every tenant re-checks authority server-side, the same idiom the two
        // backfill handlers use.
        if (!_currentUser.IsSuperAdmin)
        {
            return Error.Forbidden(
                ErrorCodes.Forbidden,
                "Changing a field type requires a Super Admin."
            );
        }

        var fieldId = _enc.TryDecrypt(request.FieldId);
        if (fieldId is null || fieldId == Guid.Empty)
        {
            return Error.NotFound(ErrorCodes.InvalidId, _l.NotFound("custom field"));
        }

        var field = await _fields.GetByIdAsync(fieldId.Value, ct);
        if (field is null)
        {
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("custom field"));
        }

        var sourceType = field.ValueType;
        var kind = ValueTypeConversion.Classify(sourceType, request.TargetType);

        if (kind == ConversionKind.NoChange)
        {
            return Error.Validation(
                ErrorCodes.ValidationFailed,
                $"This field is already {sourceType}."
            );
        }

        if (kind == ConversionKind.Impossible)
        {
            // No force flag exists for this branch, deliberately. There is no defensible mapping, so
            // "are you sure" would only be asking whether the admin would like nonsense written.
            return Error.Validation(
                ErrorCodes.ValidationFailed,
                $"A {sourceType} field cannot be changed to {request.TargetType}. "
                    + "No conversion is defined between those types."
            );
        }

        if (kind == ConversionKind.Lossy && !request.ConfirmDataLoss)
        {
            return Error.Conflict(
                ErrorCodes.ValidationFailed,
                $"Changing {sourceType} to {request.TargetType} can lose data for some records. "
                    + "Re-send with confirmation to proceed."
            );
        }

        using var rlsScope =
            field.TenantId is null
            && !_currentUser.TenantId.HasValue
            && (
                _currentUser.IsSystemProtectedAdmin
                || (_currentUser.IsSuperAdmin && _currentUser.ClaimTenantId is null)
            )
                ? _rlsElevation?.Begin(
                    RlsElevationReason.PlatformCrossTenant,
                    "CustomFields.ChangeFieldType"
                )
                : null;

        var total = await _values.CountByDefinitionIgnoringTenantAsync(field.Id, ct);

        // ── Phase one: dry run. Nothing is written. ──────────────────────────────────────────
        var refusals = await DryRunAsync(field.Id, sourceType, request.TargetType, total, ct);
        if (refusals.Count > 0)
        {
            _logger.LogInformation(
                "Type change refused for field {FieldId} ({From} to {To}): {Count} of {Total} values "
                    + "cannot convert.",
                field.Id,
                sourceType,
                request.TargetType,
                refusals.Count,
                total
            );

            return Result.Success(
                new ChangeFieldTypeResult(
                    JobRunId: Guid.Empty,
                    Kind: kind,
                    Examined: total,
                    Converted: 0,
                    Refusals: refusals.Take(ChangeFieldTypeResult.MaxReportedRefusals).ToList(),
                    TotalRefusals: refusals.Count,
                    Applied: false
                )
            );
        }

        // ── Phase two: apply. ────────────────────────────────────────────────────────────────
        var jobRunId = Guid.NewGuid();
        var now = _clock.UtcNow;
        var expiresAt = now.Add(RetentionWindow);

        var (converted, applyError) = await ApplyConversionsAsync(
            field,
            sourceType,
            request.TargetType,
            total,
            jobRunId,
            now,
            expiresAt,
            ct
        );
        if (applyError is not null)
        {
            return applyError;
        }

        // The declared type lives in two places -- the definition twin's version, and the CustomField
        // the admin surface reads. Both move, or the field disagrees with itself.
        field.ValueType = request.TargetType;
        _fields.Update(field);

        await ApplyToTwinAsync(field, request.TargetType, ct);

        var txResult = await _uow.ExecuteInTransactionAsync<Result<ChangeFieldTypeResult>>(
            async token =>
            {
                try
                {
                    await _uow.SaveChangesAsync(token);
                }
                catch (Exception ex) when (_uow.IsConcurrencyConflict(ex))
                {
                    return Error.Conflict(
                        ErrorCodes.OperationConflict,
                        "The field definition was modified concurrently; retry your request."
                    );
                }

                // Supersede earlier rollback handles inside the same atomic transaction as the new
                // conversion so neither unkeyed passthrough commits without a JobRunId nor a failed
                // SaveChangesAsync prematurely expires prior runs.
                await _snapshots.ExpireRunsForFieldIgnoringTenantAsync(
                    field.Id,
                    jobRunId,
                    now,
                    token
                );

                return Result.Success(
                    new ChangeFieldTypeResult(
                        JobRunId: jobRunId,
                        Kind: kind,
                        Examined: total,
                        Converted: converted,
                        Refusals: [],
                        TotalRefusals: 0,
                        Applied: true
                    )
                );
            },
            ct
        );
        if (!txResult.IsSuccess)
        {
            return txResult;
        }

        _logger.LogWarning(
            "Field {FieldId} type changed from {From} to {To}. {Converted} values converted. "
                + "Rollback handle {JobRunId}, valid until {ExpiresAt:O}.",
            field.Id,
            sourceType,
            request.TargetType,
            converted,
            jobRunId,
            expiresAt
        );

        return txResult;
    }
}
