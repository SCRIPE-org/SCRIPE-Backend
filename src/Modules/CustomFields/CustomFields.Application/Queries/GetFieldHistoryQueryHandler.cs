using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using CustomFields.Application.DTOs;
using CustomFields.Application.History;
using CustomFields.Domain.Interfaces;
using Microsoft.Extensions.DependencyInjection;

namespace CustomFields.Application.Queries;

/// <summary>
/// Handler for <see cref="GetFieldHistoryQuery"/> — Wave 6 row 6.6.
///
/// WHAT THIS ROW ACTUALLY BUILDS
/// -----------------------------
/// Nothing is stored. Definition-level auditing has been running since Wave 1:
/// <c>AuditableEntityInterceptor</c> is wired to every module context, and every CustomFields entity
/// derives from <c>AuditableEntity&lt;Guid&gt;</c>. So the entire deliverable is a SCOPED READ over
/// rows that already exist, with zero migration cost.
///
/// The trap worth naming, because the design spec invites it: <c>CustomFieldsDbContext</c> carries a
/// comment saying it "does not implement <c>IAuditDbContext</c>", which reads as "audit is not wired
/// up here". It is not an opt-in to being audited — it marks the context that HOSTS the AuditLogs
/// table, and exactly one class product-wide implements it. Implementing it here would create a
/// SECOND audit table, not enable auditing.
///
/// HOW THE ROWS ARE FOUND
/// ----------------------
/// <c>AuditLog.EntityId</c> is a plain <c>Guid.ToString()</c>. Its column comment claims an
/// "encrypted format"; that comment is wrong (see <c>AuditableEntityInterceptor.GetEntityId</c>),
/// and believing it would rule out this whole approach. So a field's history is: resolve the field,
/// walk down to its versions, options and visibility rules, and fetch the audit rows whose
/// <c>EntityId</c> is any of those ids.
///
/// AUTHORIZATION: THREE SEPARATE FENCES, NOT ONE
/// ---------------------------------------------
/// <list type="number">
/// <item>
/// <b>Which field may be named.</b> The field is resolved through the tenant-filtered repository, so
/// another tenant's id resolves to nothing. Every descendant id is then reached by strict FK descent
/// from that authorized root — no caller-supplied id ever reaches a query that ignores filters.
/// </item>
/// <item>
/// <b>Whose audit rows come back.</b> Scoped through <c>IDataScopeService</c>, the same
/// permission-code-driven, resolved-once, applied-in-SQL shape <c>GetAdminsQueryHandler</c> uses. Not
/// a per-result check, and not N+1.
/// </item>
/// <item>
/// <b>Which entity types may appear.</b> An explicit allowlist of definition-level types. This is
/// the fence that keeps a definition-history page from becoming a plaintext value-history export —
/// see <see cref="FieldHistoryClassifier.AllowedEntityTypes"/>.
/// </item>
/// </list>
///
/// PLATFORM-OWNED FIELDS ARE SUPER-ADMIN ONLY
/// ------------------------------------------
/// A platform-owned field (<c>TenantId == null</c>) is inherited by, and visible to, every tenant —
/// but its history is a record of PLATFORM activity. Serving it to a tenant admin would disclose
/// which platform operators changed what and when, across the tenant boundary, for a field that
/// tenant does not own. Refused deny-by-default. Note this is a different question from whether the
/// field itself is visible: counting or reading something cross-tenant and DISPLAYING it are
/// separate decisions.
/// </summary>
public sealed class GetFieldHistoryQueryHandler
    : IRequestHandler<GetFieldHistoryQuery, Result<FieldHistoryResponse>>
{
    /// <summary>
    /// The permission code whose scope decides which tenants' audit rows this caller may see.
    /// Passed to <c>IDataScopeService</c> rather than hardcoding a tenant, so a scope override or an
    /// ad-hoc grant on this permission is honoured without this handler knowing about either.
    /// </summary>
    private const string ScopePermission = "custom-fields.view-history";

    private readonly ICustomFieldRepository _customFields;
    private readonly IFieldVersionRepository _versions;
    private readonly IFieldOptionRepository _options;
    private readonly IFieldVisibilityRuleRepository _rules;
    private readonly IIdEncryptionService _idEncryption;
    private readonly ICurrentUser _currentUser;
    private readonly IDataScopeService _dataScope;
    private readonly IServiceProvider _services;
    private readonly ILocalizer _l;

    public GetFieldHistoryQueryHandler(
        ICustomFieldRepository customFields,
        IFieldVersionRepository versions,
        IFieldOptionRepository options,
        IFieldVisibilityRuleRepository rules,
        IIdEncryptionService idEncryption,
        ICurrentUser currentUser,
        IDataScopeService dataScope,
        IServiceProvider services,
        ILocalizer localizer
    )
    {
        _customFields = customFields;
        _versions = versions;
        _options = options;
        _rules = rules;
        _idEncryption = idEncryption;
        _currentUser = currentUser;
        _dataScope = dataScope;
        _services = services;
        _l = localizer;
    }

    public async Task<Result<FieldHistoryResponse>> Handle(
        GetFieldHistoryQuery request,
        CancellationToken ct
    )
    {
        var decrypted = _idEncryption.TryDecrypt(request.Id);
        if (decrypted is null || decrypted == Guid.Empty)
        {
            return Error.NotFound(
                ErrorCodes.InvalidId,
                _l["entity.invalidId", new { entity = _l.Entity("customField") }]
            );
        }

        // Including soft-deleted, on purpose: "who deleted this field?" is the question a history
        // page most needs to answer, and every base-repository read filters that row out.
        var field = await _customFields.GetByIdIncludingDeletedAsync(decrypted.Value, ct);
        if (field is null)
        {
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("customField"));
        }

        if (field.TenantId is null && !_currentUser.IsSuperAdmin)
        {
            return Error.Forbidden(
                ErrorCodes.Forbidden,
                _l["customFields.history.platformFieldSuperAdminOnly"]
            );
        }

        // Resolved through the service provider because IAuditLogRepository is registered by
        // Identity, not Core -- so in split deployment mode (MODULE_NAME=CustomFields) it is simply
        // absent from this container. Same GetService-and-check idiom the billing webhook handlers
        // use for their own optional cross-module repository.
        var auditLogs = _services.GetService<IAuditLogRepository>();
        if (auditLogs is null)
        {
            // Reported as a failure rather than an empty page. In this deployment the audit rows do
            // not merely fail to READ -- AuditService.WriteLogAsync skips the write entirely when no
            // IAuditDbContext is registered, so nothing was ever captured. An empty 200 would tell a
            // caller "nothing has changed" when the truth is "nothing was recorded", and those two
            // answers are opposites to anyone asking an audit question.
            return Error.Problem(
                ErrorCodes.ModuleDependencyUnavailable,
                _l["customFields.history.auditUnavailable"]
            );
        }

        var entityIds = await CollectAuditableIdsAsync(field.Id, ct);

        // Resolved once, then applied in SQL. null means all tenants (super admin).
        var accessibleTenantIds = await _dataScope.GetAccessibleTenantIdsAsync(ScopePermission, ct);

        var page = Math.Max(1, request.Page);
        var pageSize = Math.Clamp(request.PageSize, 1, PagedResult<object>.MaxPageSize);

        var filter = new AuditLogFilter
        {
            TenantIds = accessibleTenantIds,
            EntityIds = entityIds,
            EntityTypes = FieldHistoryClassifier.AllowedEntityTypes.ToArray(),
        };

        var result = await auditLogs.GetPagedAsync(filter, page, pageSize, ct);

        var items = result
            .Items.Select(log => new FieldHistoryEntryResponse(
                Id: _idEncryption.Encrypt(log.Id),
                Timestamp: log.Timestamp,
                ChangeKind: FieldHistoryClassifier
                    .Classify(log.EventType, log.OldValues, log.NewValues)
                    .ToString(),
                Part: FieldHistoryClassifier.PartFor(log.EntityType),
                ChangedProperties: FieldHistoryClassifier.ParseChangedProperties(
                    log.ChangedProperties
                ),
                PerformedBy: log.Username,
                // Encrypted, like every other id crossing the API boundary. Null stays null rather
                // than becoming ciphertext of Guid.Empty, which would read as a real actor.
                PerformedById: log.UserId.HasValue ? _idEncryption.Encrypt(log.UserId.Value) : null,
                CorrelationId: log.CorrelationId
            ))
            .ToList();

        return Result<FieldHistoryResponse>.Success(
            new FieldHistoryResponse(items, result.TotalCount, page, pageSize)
        );
    }

    /// <summary>
    /// Every id whose audit rows belong to this field's history, as strings.
    ///
    /// <para>
    /// The definition twin is deliberately not looked up: <c>FieldDefinition.Id</c> IS
    /// <c>CustomField.Id</c> verbatim, by Wave 1's dual-write ruling, so the one id covers both
    /// tables. Versions, options and rules do carry fresh ids and are walked.
    /// </para>
    ///
    /// <para>
    /// Every hop is a strict FK descent from the already-authorized field. That is what makes it
    /// safe for the descendant reads to include soft-deleted rows — none of these ids came from the
    /// caller.
    /// </para>
    /// </summary>
    private async Task<IReadOnlyList<string>> CollectAuditableIdsAsync(
        Guid fieldId,
        CancellationToken ct
    )
    {
        var ids = new List<Guid> { fieldId };

        var versionIds = await _versions.GetIdsByDefinitionIdIncludingDeletedAsync(fieldId, ct);
        if (versionIds.Count > 0)
        {
            ids.AddRange(versionIds);
            ids.AddRange(await _options.GetIdsByVersionIdsIncludingDeletedAsync(versionIds, ct));
            ids.AddRange(await _rules.GetIdsByVersionIdsIncludingDeletedAsync(versionIds, ct));
        }

        // "D" format: no braces, no hyphens omitted -- the same form Guid.ToString() produces with
        // no argument, which is exactly what the interceptor stored. Getting this wrong would return
        // an empty history rather than an error, so it is pinned by a test.
        return ids.Select(id => id.ToString("D")).ToArray();
    }
}
