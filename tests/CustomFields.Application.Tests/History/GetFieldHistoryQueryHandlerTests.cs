using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Domain.Entities;
using CustomFields.Application.History;
using CustomFields.Application.Queries;
using CustomFields.Domain.Entities;
using CustomFields.Domain.Enums;
using CustomFields.Domain.Interfaces;
using Microsoft.Extensions.DependencyInjection;

namespace CustomFields.Application.Tests.History;

/// <summary>
/// Handler tests for Wave 6 row 6.6.
///
/// The classifier is covered exhaustively next door; what is asserted HERE is the three
/// authorization fences and the two ways this endpoint can lie. Both lies are silent:
/// <list type="bullet">
/// <item>an empty page where the audit store was never reachable reads as "nothing changed";</item>
/// <item>a value-bearing entity type slipping into the filter turns a definition-history page into a
/// plaintext value export.</item>
/// </list>
/// </summary>
public sealed class GetFieldHistoryQueryHandlerTests
{
    private static readonly Guid FieldId = Guid.Parse("11111111-1111-1111-1111-111111111111");
    private static readonly Guid TenantId = Guid.Parse("22222222-2222-2222-2222-222222222222");
    private static readonly Guid VersionId = Guid.Parse("33333333-3333-3333-3333-333333333333");
    private static readonly Guid OptionId = Guid.Parse("44444444-4444-4444-4444-444444444444");
    private static readonly Guid RuleId = Guid.Parse("55555555-5555-5555-5555-555555555555");

    private readonly ICustomFieldRepository _fields = Substitute.For<ICustomFieldRepository>();
    private readonly IFieldVersionRepository _versions = Substitute.For<IFieldVersionRepository>();
    private readonly IFieldOptionRepository _options = Substitute.For<IFieldOptionRepository>();
    private readonly IFieldVisibilityRuleRepository _rules =
        Substitute.For<IFieldVisibilityRuleRepository>();
    private readonly IIdEncryptionService _ids = Substitute.For<IIdEncryptionService>();
    private readonly ICurrentUser _user = Substitute.For<ICurrentUser>();
    private readonly IDataScopeService _scope = Substitute.For<IDataScopeService>();
    private readonly IAuditLogRepository _audit = Substitute.For<IAuditLogRepository>();
    private readonly ILocalizer _l = Substitute.For<ILocalizer>();

    /// <summary>
    /// Set false to model split deployment mode, where Identity — and therefore
    /// <see cref="IAuditLogRepository"/> — is absent from the container entirely.
    /// </summary>
    private bool _auditRegistered = true;

    public GetFieldHistoryQueryHandlerTests()
    {
        _ids.TryDecrypt("enc-field").Returns(FieldId);
        _ids.Encrypt(Arg.Any<Guid>()).Returns(call => "enc-" + call.Arg<Guid>());
        _user.IsSuperAdmin.Returns(false);
        _scope
            .GetAccessibleTenantIdsAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(new[] { TenantId });
        _versions
            .GetIdsByDefinitionIdIncludingDeletedAsync(FieldId, Arg.Any<CancellationToken>())
            .Returns(new[] { VersionId });
        _options
            .GetIdsByVersionIdsIncludingDeletedAsync(
                Arg.Any<IReadOnlyCollection<Guid>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(new[] { OptionId });
        _rules
            .GetIdsByVersionIdsIncludingDeletedAsync(
                Arg.Any<IReadOnlyCollection<Guid>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(new[] { RuleId });
        _audit
            .GetPagedAsync(
                Arg.Any<AuditLogFilter>(),
                Arg.Any<int>(),
                Arg.Any<int>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(new PagedResult<AuditLog>(Array.Empty<AuditLog>(), 0, 1, 25));
        _l[Arg.Any<string>()].Returns(call => call.Arg<string>());
    }

    private GetFieldHistoryQueryHandler Sut()
    {
        var services = new ServiceCollection();
        if (_auditRegistered)
        {
            services.AddSingleton(_audit);
        }

        return new GetFieldHistoryQueryHandler(
            _fields,
            _versions,
            _options,
            _rules,
            _ids,
            _user,
            _scope,
            services.BuildServiceProvider(),
            _l
        );
    }

    private void FieldExists(Guid? tenantId, bool isDeleted = false) =>
        _fields
            .GetByIdIncludingDeletedAsync(FieldId, Arg.Any<CancellationToken>())
            .Returns(
                new CustomField
                {
                    Id = FieldId,
                    TenantId = tenantId,
                    EntityTypeKey = "staff",
                    Key = "jersey_size",
                    ValueType = CustomFieldValueType.Text,
                    IsDeleted = isDeleted,
                }
            );

    private static AuditLog Log(
        string entityType,
        string eventType = "Update",
        string? newValues = null
    ) =>
        new()
        {
            Id = Guid.NewGuid(),
            EventType = eventType,
            EntityType = entityType,
            EntityId = FieldId.ToString("D"),
            NewValues = newValues,
            ChangedProperties = "LabelEn, SortOrder",
            Username = "someone",
            UserId = Guid.NewGuid(),
            CorrelationId = "corr-1",
            Timestamp = new DateTime(2026, 8, 20, 10, 0, 0, DateTimeKind.Utc),
        };

    // ── Fence 1: which field may be named ───────────────────────────────────────────────────────

    [Fact]
    public async Task Handle_ShouldNotFound_ForAnUndecryptableId()
    {
        _ids.TryDecrypt("garbage").Returns((Guid?)null);

        var result = await Sut().Handle(new GetFieldHistoryQuery("garbage"), default);

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be(ErrorCodes.InvalidId);
        await _audit
            .DidNotReceive()
            .GetPagedAsync(
                Arg.Any<AuditLogFilter>(),
                Arg.Any<int>(),
                Arg.Any<int>(),
                Arg.Any<CancellationToken>()
            );
    }

    [Fact]
    public async Task Handle_ShouldNotFound_WhenTheTenantFilterHidesTheField()
    {
        // Another tenant's id resolves to nothing through the tenant-filtered repository. This is the
        // only fence stopping a caller from naming an arbitrary field id and reading its history.
        _fields
            .GetByIdIncludingDeletedAsync(FieldId, Arg.Any<CancellationToken>())
            .Returns((CustomField?)null);

        var result = await Sut().Handle(new GetFieldHistoryQuery("enc-field"), default);

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be(ErrorCodes.NotFound);
    }

    [Fact]
    public async Task Handle_ShouldAnswerForASoftDeletedField()
    {
        // The single most important case in the row. Every base-repository read filters !IsDeleted,
        // so if the handler used GetByIdAsync here, "who deleted this field?" would 404 -- the exact
        // question this endpoint exists to answer.
        FieldExists(TenantId, isDeleted: true);

        var result = await Sut().Handle(new GetFieldHistoryQuery("enc-field"), default);

        result.IsFailure.Should().BeFalse();
        await _fields
            .Received(1)
            .GetByIdIncludingDeletedAsync(FieldId, Arg.Any<CancellationToken>());
    }

    // ── Fence 2: platform-owned fields ──────────────────────────────────────────────────────────

    [Fact]
    public async Task Handle_ShouldForbidAPlatformOwnedFieldForATenantAdmin()
    {
        // A platform-owned field is VISIBLE to every tenant, but its history is a record of platform
        // activity -- which platform operator changed what, and when. Serving that to a tenant admin
        // discloses internal staff activity across the tenant boundary.
        FieldExists(tenantId: null);

        var result = await Sut().Handle(new GetFieldHistoryQuery("enc-field"), default);

        result.IsFailure.Should().BeTrue();
        result.Error.Type.Should().Be(ErrorType.Forbidden);
        await _audit
            .DidNotReceive()
            .GetPagedAsync(
                Arg.Any<AuditLogFilter>(),
                Arg.Any<int>(),
                Arg.Any<int>(),
                Arg.Any<CancellationToken>()
            );
    }

    [Fact]
    public async Task Handle_ShouldAllowAPlatformOwnedFieldForASuperAdmin()
    {
        FieldExists(tenantId: null);
        _user.IsSuperAdmin.Returns(true);

        var result = await Sut().Handle(new GetFieldHistoryQuery("enc-field"), default);

        result.IsFailure.Should().BeFalse();
    }

    // ── Fence 3: whose rows, and which types ────────────────────────────────────────────────────

    [Fact]
    public async Task Handle_ShouldScopeTheAuditQueryToTheAccessibleTenants()
    {
        FieldExists(TenantId);

        await Sut().Handle(new GetFieldHistoryQuery("enc-field"), default);

        await _audit
            .Received(1)
            .GetPagedAsync(
                Arg.Is<AuditLogFilter>(f => f.TenantIds != null && f.TenantIds.Contains(TenantId)),
                1,
                25,
                Arg.Any<CancellationToken>()
            );
    }

    [Fact]
    public async Task Handle_ShouldResolveScopeFromTheHistoryPermission_NotTheViewPermission()
    {
        // The scope that decides whose audit rows are visible must be the history permission's own.
        // Reading it from "custom-fields.view" would let a broad list-view grant widen the history
        // surface, which is a different and more sensitive read.
        FieldExists(TenantId);

        await Sut().Handle(new GetFieldHistoryQuery("enc-field"), default);

        await _scope
            .Received(1)
            .GetAccessibleTenantIdsAsync(
                "custom-fields.view-history",
                Arg.Any<CancellationToken>()
            );
    }

    [Fact]
    public async Task Handle_ShouldPassANullTenantScopeStraightThrough_ForASuperAdmin()
    {
        // null means "all tenants" to AuditLogRepository. It must survive as null rather than being
        // coerced to an empty list, which the repository treats as "match nothing".
        FieldExists(TenantId);
        _user.IsSuperAdmin.Returns(true);
        _scope
            .GetAccessibleTenantIdsAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns((IReadOnlyList<Guid>?)null);

        await Sut().Handle(new GetFieldHistoryQuery("enc-field"), default);

        await _audit
            .Received(1)
            .GetPagedAsync(
                Arg.Is<AuditLogFilter>(f => f.TenantIds == null),
                Arg.Any<int>(),
                Arg.Any<int>(),
                Arg.Any<CancellationToken>()
            );
    }

    [Fact]
    public async Task Handle_ShouldRestrictTheQueryToDefinitionSideEntityTypes()
    {
        // THE VALUE-LEAK FENCE, asserted at the query boundary rather than only on the allowlist
        // constant -- so that wiring the filter to the wrong set is caught too.
        FieldExists(TenantId);

        await Sut().Handle(new GetFieldHistoryQuery("enc-field"), default);

        await _audit
            .Received(1)
            .GetPagedAsync(
                Arg.Is<AuditLogFilter>(f =>
                    f.EntityTypes != null
                    && !f.EntityTypes.Contains("EntityFieldValue")
                    && !f.EntityTypes.Contains("EntityFieldValueOption")
                    && !f.EntityTypes.Contains("CustomFieldValue")
                    && f.EntityTypes.Contains("CustomField")
                ),
                Arg.Any<int>(),
                Arg.Any<int>(),
                Arg.Any<CancellationToken>()
            );
    }

    [Fact]
    public async Task Handle_ShouldQueryEveryDescendantIdInPlainGuidForm()
    {
        // AuditLog.EntityId is a plain Guid.ToString() -- NOT encrypted, despite the column's own
        // doc comment. Encrypting these would return an empty history rather than an error, which is
        // indistinguishable from "this field was never changed".
        FieldExists(TenantId);

        await Sut().Handle(new GetFieldHistoryQuery("enc-field"), default);

        await _audit
            .Received(1)
            .GetPagedAsync(
                Arg.Is<AuditLogFilter>(f =>
                    f.EntityIds != null
                    && f.EntityIds.Contains(FieldId.ToString("D"))
                    && f.EntityIds.Contains(VersionId.ToString("D"))
                    && f.EntityIds.Contains(OptionId.ToString("D"))
                    && f.EntityIds.Contains(RuleId.ToString("D"))
                ),
                Arg.Any<int>(),
                Arg.Any<int>(),
                Arg.Any<CancellationToken>()
            );
    }

    [Fact]
    public async Task Handle_ShouldSkipTheDescendantLookupsWhenAFieldHasNoVersions()
    {
        // A field whose twin was never backfilled has no versions, so there is nothing for options
        // or rules to hang off. Querying anyway would send an empty IN () list to two more tables.
        FieldExists(TenantId);
        _versions
            .GetIdsByDefinitionIdIncludingDeletedAsync(FieldId, Arg.Any<CancellationToken>())
            .Returns(Array.Empty<Guid>());

        var result = await Sut().Handle(new GetFieldHistoryQuery("enc-field"), default);

        result.IsFailure.Should().BeFalse();
        await _options
            .DidNotReceive()
            .GetIdsByVersionIdsIncludingDeletedAsync(
                Arg.Any<IReadOnlyCollection<Guid>>(),
                Arg.Any<CancellationToken>()
            );
        await _rules
            .DidNotReceive()
            .GetIdsByVersionIdsIncludingDeletedAsync(
                Arg.Any<IReadOnlyCollection<Guid>>(),
                Arg.Any<CancellationToken>()
            );
    }

    // ── The deployment lie ──────────────────────────────────────────────────────────────────────

    [Fact]
    public async Task Handle_ShouldFail_RatherThanReturnAnEmptyPage_WhenNoAuditStoreIsRegistered()
    {
        // In split mode Identity is absent, so IAuditLogRepository is unregistered -- AND
        // AuditService.WriteLogAsync silently skips every write for want of an IAuditDbContext. So
        // there is genuinely nothing recorded. A 200 with zero entries would answer "nothing
        // changed" to a question whose true answer is "nothing was recorded", and those are
        // opposites to anyone asking an audit question.
        FieldExists(TenantId);
        _auditRegistered = false;

        var result = await Sut().Handle(new GetFieldHistoryQuery("enc-field"), default);

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be(ErrorCodes.ModuleDependencyUnavailable);
    }

    // ── Projection ──────────────────────────────────────────────────────────────────────────────

    [Fact]
    public async Task Handle_ShouldProjectEntriesWithDerivedKindAndPart()
    {
        FieldExists(TenantId);
        var softDelete = Log("CustomField", "Update", "{\"IsDeleted\":true}");
        var optionAdded = Log("FieldOption", "Create", "{\"Key\":\"large\"}");
        _audit
            .GetPagedAsync(
                Arg.Any<AuditLogFilter>(),
                Arg.Any<int>(),
                Arg.Any<int>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(new PagedResult<AuditLog>(new[] { softDelete, optionAdded }, 2, 1, 25));

        var result = await Sut().Handle(new GetFieldHistoryQuery("enc-field"), default);

        result.IsFailure.Should().BeFalse();
        result.Value.TotalCount.Should().Be(2);
        result.Value.Items[0].ChangeKind.Should().Be(nameof(FieldHistoryChangeKind.Deleted));
        result.Value.Items[0].Part.Should().Be("Field");
        result
            .Value.Items[0]
            .ChangedProperties.Should()
            .BeEquivalentTo(new[] { "LabelEn", "SortOrder" });
        result.Value.Items[1].ChangeKind.Should().Be(nameof(FieldHistoryChangeKind.Created));
        result.Value.Items[1].Part.Should().Be("Option");
    }

    [Fact]
    public async Task Handle_ShouldEncryptBothIdsItReturns()
    {
        FieldExists(TenantId);
        var entry = Log("CustomField");
        _audit
            .GetPagedAsync(
                Arg.Any<AuditLogFilter>(),
                Arg.Any<int>(),
                Arg.Any<int>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(new PagedResult<AuditLog>(new[] { entry }, 1, 1, 25));

        var result = await Sut().Handle(new GetFieldHistoryQuery("enc-field"), default);

        result.Value.Items[0].Id.Should().Be("enc-" + entry.Id);
        result.Value.Items[0].PerformedById.Should().Be("enc-" + entry.UserId);
    }

    [Fact]
    public async Task Handle_ShouldLeaveASystemActorsIdNull_NotEncryptGuidEmpty()
    {
        // Encrypting a missing actor would produce ciphertext that reads as a real admin id on the
        // wire, and a client would render it as a linkable actor that does not exist.
        FieldExists(TenantId);
        var entry = Log("CustomField");
        entry.UserId = null;
        entry.Username = null;
        _audit
            .GetPagedAsync(
                Arg.Any<AuditLogFilter>(),
                Arg.Any<int>(),
                Arg.Any<int>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(new PagedResult<AuditLog>(new[] { entry }, 1, 1, 25));

        var result = await Sut().Handle(new GetFieldHistoryQuery("enc-field"), default);

        result.Value.Items[0].PerformedById.Should().BeNull();
        result.Value.Items[0].PerformedBy.Should().BeNull();
    }

    [Theory]
    [InlineData(0, 1)]
    [InlineData(-5, 1)]
    [InlineData(3, 3)]
    public async Task Handle_ShouldClampThePageNumberToAtLeastOne(int requested, int expected)
    {
        FieldExists(TenantId);

        await Sut().Handle(new GetFieldHistoryQuery("enc-field", requested), default);

        await _audit
            .Received(1)
            .GetPagedAsync(
                Arg.Any<AuditLogFilter>(),
                expected,
                Arg.Any<int>(),
                Arg.Any<CancellationToken>()
            );
    }

    [Theory]
    [InlineData(0, 1)]
    [InlineData(25, 25)]
    [InlineData(5000, 100)]
    public async Task Handle_ShouldClampThePageSize(int requested, int expected)
    {
        // Unbounded page size on an audit read is a cheap way to pull an entire tenant's audit
        // history in one request.
        FieldExists(TenantId);

        await Sut().Handle(new GetFieldHistoryQuery("enc-field", 1, requested), default);

        await _audit
            .Received(1)
            .GetPagedAsync(
                Arg.Any<AuditLogFilter>(),
                Arg.Any<int>(),
                expected,
                Arg.Any<CancellationToken>()
            );
    }

    [Fact]
    public async Task Handle_ShouldEchoTheClampedPagingBack_NotTheRequestedValues()
    {
        // Echoing the raw request would tell a client it is on page 0 of size 5000 while it is
        // actually looking at page 1 of size 100 -- and its "next page" arithmetic would then skip
        // real entries.
        FieldExists(TenantId);

        var result = await Sut().Handle(new GetFieldHistoryQuery("enc-field", 0, 5000), default);

        result.Value.Page.Should().Be(1);
        result.Value.PageSize.Should().Be(100);
    }
}
