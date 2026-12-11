using Core.Application.Abstractions;
using Core.Application.Abstractions.Seeding;
using Core.Application.Common;
using Core.Application.Documents;
using Core.Application.Localization;
using CustomFields.Application.Abstractions;
using CustomFields.Application.Queries;
using CustomFields.Application.ValueTypes;
using CustomFields.Domain.Enums;
using CustomFields.Domain.Interfaces;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using CoreDocumentFormat = Core.Application.Documents.DocumentFormat;

namespace CustomFields.Application.Tests.Queries;

using Entity = CustomFields.Domain.Entities.CustomField;
using EntityValueEntity = CustomFields.Domain.Entities.EntityFieldValue;
using ValueEntity = CustomFields.Domain.Entities.CustomFieldValue;

/// <summary>
/// The stored-value export handler — Wave 6 row 6.4's completion.
///
/// THE SECURITY-CRITICAL ASSERTION IN THIS FILE
/// ---------------------------------------------
/// <see cref="ARestrictedField_ShouldBeExcludedFromExport_AndItsValueMustNeverAppear"/>. Exactly as
/// the definitions export's own test file states: no file response in this product receives
/// field-level security from the response-projection middleware (it only rewrites JSON bodies), so if
/// this handler does not filter, the export becomes a read-around for every restriction an admin has
/// configured — worse here than for definitions, because the payload disclosed would be the actual
/// stored VALUE, not just the field's existence.
///
/// SCOPING TESTS mirror <c>GetBulkEntityCustomFieldValuesQueryHandlerTests</c>'s own fixture shape
/// (real <see cref="ValueTypeHandlerRegistry"/> with a handful of real handlers, not a mocked
/// projection) because this handler's whole point is producing the SAME scalar the read endpoints
/// already produce, just rendered to text instead of JSON.
/// </summary>
public sealed class ExportCustomFieldValuesQueryHandlerTests
{
    private readonly ICustomFieldRepository _definitions = Substitute.For<ICustomFieldRepository>();
    private readonly ICustomFieldValueRepository _values =
        Substitute.For<ICustomFieldValueRepository>();
    private readonly IEntityFieldValueRepository _entityFieldValues =
        Substitute.For<IEntityFieldValueRepository>();
    private readonly IEntityTypeRegistry _entityTypes = Substitute.For<IEntityTypeRegistry>();
    private readonly IEntityLookupRegistry _lookup = Substitute.For<IEntityLookupRegistry>();
    private readonly ICurrentUser _currentUser = Substitute.For<ICurrentUser>();
    private readonly IIdEncryptionService _idEncryption = Substitute.For<IIdEncryptionService>();
    private readonly ILocalizer _l = Substitute.For<ILocalizer>();
    private readonly IFeatureChecker _featureChecker = Substitute.For<IFeatureChecker>();

    // Real Options.Create(...) wrapping a mutable POCO -- same fixture idiom
    // GetBulkEntityCustomFieldValuesQueryHandlerTests uses, so a test can flip
    // _cutoverOptions.Enabled after construction and the handler observes it.
    private readonly CustomFieldsCutoverOptions _cutoverOptions = new();
    private readonly IModuleFeatureProvider _featureProvider =
        Substitute.For<IModuleFeatureProvider>();

    private readonly ICustomFieldRestrictionResolver _restrictions =
        Substitute.For<ICustomFieldRestrictionResolver>();
    private readonly IDocumentGenerationService _documentGeneration =
        Substitute.For<IDocumentGenerationService>();

    // Real registry + real handlers, not mocked -- this handler's whole point is producing the same
    // scalar the read endpoints already produce.
    private readonly IValueTypeHandlerRegistry _registry;

    private readonly ExportCustomFieldValuesQueryHandler _sut;

    /// <summary>Projected rows handed to DataTransfer — the thing most tests assert on.</summary>
    private IReadOnlyList<CustomFieldValueExportRow> Exported
    {
        get
        {
            var req = (ReportDocumentRequest)
                _documentGeneration
                    .ReceivedCalls()
                    .Last(c =>
                        c.GetMethodInfo().Name
                        == nameof(IDocumentGenerationService.GenerateReportDocumentAsync)
                    )
                    .GetArguments()[0]!;
            return req
                .Model.Sections![0]
                .Rows.Select(r => new CustomFieldValueExportRow(
                    r["Entity type"] ?? string.Empty,
                    r["Record"] ?? string.Empty,
                    r["Record ID"] ?? string.Empty,
                    r["Field key"] ?? string.Empty,
                    r["Field ID"] ?? string.Empty,
                    r["Label (EN)"] ?? string.Empty,
                    r["Label (AR)"],
                    r["Value type"] ?? string.Empty,
                    r["Sensitivity"] ?? string.Empty,
                    r["Value"] ?? string.Empty
                ))
                .ToList();
        }
    }

    public ExportCustomFieldValuesQueryHandlerTests()
    {
        _registry = new ValueTypeHandlerRegistry(
            new IValueTypeHandler[]
            {
                new TextValueTypeHandler(_l, NullLogger<TextValueTypeHandler>.Instance),
                new NumberValueTypeHandler(_l),
                new BooleanValueTypeHandler(_l),
                new DateValueTypeHandler(_l),
                new SelectValueTypeHandler(_l),
            }
        );

        _entityTypes.Get("hrms.staff-member").Returns(StaffType());
        _currentUser.HasPermission("staff-resource.view").Returns(true);
        _featureProvider.GetFeatures().Returns(new List<FeatureDefinition>());
        _restrictions
            .GetRestrictedKeys(Arg.Any<string>())
            .Returns(new HashSet<string>(StringComparer.OrdinalIgnoreCase));
        _idEncryption.Encrypt(Arg.Any<Guid>()).Returns(c => "enc-" + c.Arg<Guid>());
        _l[Arg.Any<string>()].Returns(c => c.Arg<string>());
        _l[Arg.Any<string>(), Arg.Any<object>()].Returns(c => c.Arg<string>());
        _documentGeneration
            .GenerateReportDocumentAsync(
                Arg.Any<ReportDocumentRequest>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(ci =>
            {
                var req = ci.Arg<ReportDocumentRequest>();
                return Result.Success(
                    new GeneratedDocumentFile(
                        [1, 2, 3],
                        "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
                        req.FileNameOverride ?? "custom-field-values.xlsx"
                    )
                );
            });

        _sut = new ExportCustomFieldValuesQueryHandler(
            _definitions,
            _values,
            _entityFieldValues,
            _entityTypes,
            _lookup,
            _currentUser,
            _idEncryption,
            _l,
            _featureChecker,
            Options.Create(_cutoverOptions),
            new[] { _featureProvider },
            _registry,
            _restrictions,
            _documentGeneration
        );
    }

    private static EntityTypeItem StaffType() =>
        new("hrms.staff-member", "Hrms", "Staff", "طاقم", "staff-resource");

    private static Entity Field(
        string key,
        int sortOrder = 0,
        CustomFieldValueType type = CustomFieldValueType.Text
    ) =>
        new()
        {
            Id = Guid.NewGuid(),
            EntityTypeKey = "hrms.staff-member",
            Key = key,
            LabelEn = key,
            ValueType = type,
            SortOrder = sortOrder,
            IsActive = true,
        };

    private void ReturnsDefinitions(params Entity[] fields) =>
        _definitions
            .GetActiveByEntityTypeAsync("hrms.staff-member", Arg.Any<CancellationToken>())
            .Returns((IReadOnlyList<Entity>)fields);

    private static EntityLookupItem Owner(Guid id, string name = "Ahmed Hassan") =>
        new(id, name, null, true);

    /// <summary>Every SearchAsync call returns this single page, regardless of requested page number.</summary>
    private void ReturnsOwnerPage(params EntityLookupItem[] items) =>
        _lookup
            .SearchAsync(Arg.Any<EntityLookupRequest>(), Arg.Any<CancellationToken>())
            .Returns(
                Result.Success(new PagedResult<EntityLookupItem>(items, items.Length, 1, 100))
            );

    private void ReturnsOwnerPageFailure(Error error) =>
        _lookup
            .SearchAsync(Arg.Any<EntityLookupRequest>(), Arg.Any<CancellationToken>())
            .Returns(Result.Failure<PagedResult<EntityLookupItem>>(error));

    // ── Registered type / permission gates ─────────────────────────────────────────────────────

    [Fact]
    public async Task Handle_ShouldReturnValidation_WhenEntityTypeNotRegistered()
    {
        _entityTypes.Get("bogus.type").Returns((EntityTypeItem?)null);

        var result = await _sut.Handle(new ExportCustomFieldValuesQuery("bogus.type"), default);

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be(ErrorCodes.InvalidFormat);
    }

    [Fact]
    public async Task Handle_ShouldReturnForbidden_WhenCallerLacksOwnerResourcePermission()
    {
        _currentUser.HasPermission("staff-resource.view").Returns(false);

        var result = await _sut.Handle(
            new ExportCustomFieldValuesQuery("hrms.staff-member"),
            default
        );

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be(ErrorCodes.Forbidden);
        _lookup
            .ReceivedCalls()
            .Should()
            .BeEmpty(
                "the permission gate must fail before the (more expensive) owner enumeration ever runs"
            );
    }

    // ── Field-level security: THE security test ────────────────────────────────────────────────

    [Fact]
    public async Task ARestrictedField_ShouldBeExcludedFromExport_AndItsValueMustNeverAppear()
    {
        // THE SECURITY TEST. Without the restriction filter, the export is a read-around: a field
        // hidden from this caller everywhere else in the product would still leak its stored value
        // here.
        var ownerId = Guid.NewGuid();
        ReturnsDefinitions(Field("salary"), Field("jersey_size"));
        _restrictions
            .GetRestrictedKeys("staff-resource")
            .Returns(new HashSet<string>(["salary"], StringComparer.OrdinalIgnoreCase));
        ReturnsOwnerPage(Owner(ownerId));
        _values
            .GetByOwnersAsync(
                "hrms.staff-member",
                Arg.Any<IReadOnlyCollection<Guid>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(new List<ValueEntity>());

        var result = await _sut.Handle(
            new ExportCustomFieldValuesQuery("hrms.staff-member"),
            default
        );

        result.IsFailure.Should().BeFalse();
        Exported.Select(r => r.FieldKey).Should().BeEquivalentTo(["jersey_size"]);
        Exported.Should().NotContain(r => r.FieldKey == "salary");
    }

    [Fact]
    public async Task RestrictionMatching_ShouldBeCaseInsensitive()
    {
        ReturnsDefinitions(Field("Salary"));
        _restrictions
            .GetRestrictedKeys("staff-resource")
            .Returns(new HashSet<string>(["salary"], StringComparer.OrdinalIgnoreCase));
        ReturnsOwnerPage(Owner(Guid.NewGuid()));
        _values
            .GetByOwnersAsync(
                Arg.Any<string>(),
                Arg.Any<IReadOnlyCollection<Guid>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(new List<ValueEntity>());

        var result = await _sut.Handle(
            new ExportCustomFieldValuesQuery("hrms.staff-member"),
            default
        );

        result.IsFailure.Should().BeFalse();
        Exported.Should().BeEmpty();
    }

    // ── No visible fields: short-circuit ───────────────────────────────────────────────────────

    [Fact]
    public async Task Handle_ShouldReturnAnEmptyWorkbook_WhenNoVisibleFieldsExist_WithoutEnumeratingOwners()
    {
        ReturnsDefinitions();

        var result = await _sut.Handle(
            new ExportCustomFieldValuesQuery("hrms.staff-member"),
            default
        );

        result.IsFailure.Should().BeFalse();
        _lookup
            .ReceivedCalls()
            .Should()
            .BeEmpty(
                "nothing any owner record could show, so the lookup round trip should never happen"
            );
        await _documentGeneration
            .Received(1)
            .GenerateReportDocumentAsync(
                Arg.Is<ReportDocumentRequest>(r => r.Model.Sections![0].Rows.Count == 0),
                Arg.Any<CancellationToken>()
            );
    }

    [Fact]
    public async Task AllFieldsRestricted_ShouldShortCircuit_TheSameAsNoDefinitionsAtAll()
    {
        // SOME fields exist, but they are all restricted for this caller -- so once restrictions are
        // resolved, the VISIBLE set is empty and the handler takes the identical "nothing to show"
        // short-circuit as the no-definitions case: no owner enumeration, empty workbook.
        ReturnsDefinitions(Field("salary"));
        _restrictions
            .GetRestrictedKeys("staff-resource")
            .Returns(new HashSet<string>(["salary"], StringComparer.OrdinalIgnoreCase));

        var result = await _sut.Handle(
            new ExportCustomFieldValuesQuery("hrms.staff-member"),
            default
        );

        result.IsFailure.Should().BeFalse();
        Exported.Should().BeEmpty();
        _lookup.ReceivedCalls().Should().BeEmpty();
    }

    // ── Scoping: IEntityLookupRegistry failures propagate ──────────────────────────────────────

    [Fact]
    public async Task Handle_ShouldPropagateTheLookupRegistrysFailure_WhenScopeCannotBeExpressed()
    {
        ReturnsDefinitions(Field("jersey_size"));
        var scopeFailure = Error.Forbidden(ErrorCodes.Forbidden, "own scope cannot be applied");
        ReturnsOwnerPageFailure(scopeFailure);

        var result = await _sut.Handle(
            new ExportCustomFieldValuesQuery("hrms.staff-member"),
            default
        );

        result.IsFailure.Should().BeTrue();
        result.Error.Should().Be(scopeFailure);
        await _documentGeneration.DidNotReceiveWithAnyArgs().GenerateReportDocumentAsync(default!);
    }

    [Fact]
    public async Task Handle_ShouldPropagateTheLookupRegistrysFailure_WhenNoProviderIsComposed()
    {
        ReturnsDefinitions(Field("jersey_size"));
        var depFailure = Error.Problem(ErrorCodes.ModuleDependencyUnavailable, "no provider");
        ReturnsOwnerPageFailure(depFailure);

        var result = await _sut.Handle(
            new ExportCustomFieldValuesQuery("hrms.staff-member"),
            default
        );

        result.IsFailure.Should().BeTrue();
        result.Error.Should().Be(depFailure);
    }

    // ── Owner enumeration: no owners accessible ────────────────────────────────────────────────

    [Fact]
    public async Task Handle_ShouldProduceAnEmptyWorkbook_WhenNoOwnersAreAccessible()
    {
        ReturnsDefinitions(Field("jersey_size"));
        ReturnsOwnerPage(); // zero items

        var result = await _sut.Handle(
            new ExportCustomFieldValuesQuery("hrms.staff-member"),
            default
        );

        result.IsFailure.Should().BeFalse();
        Exported.Should().BeEmpty();
        await _values.DidNotReceiveWithAnyArgs().GetByOwnersAsync(default!, default!, default);
    }

    // ── Owner enumeration: pagination ──────────────────────────────────────────────────────────

    [Fact]
    public async Task Handle_ShouldPageThroughEveryAccessibleOwner()
    {
        ReturnsDefinitions(Field("jersey_size"));
        var ids = Enumerable.Range(0, 3).Select(_ => Guid.NewGuid()).ToArray();

        _lookup
            .SearchAsync(
                Arg.Is<EntityLookupRequest>(r => r.Page == 1),
                Arg.Any<CancellationToken>()
            )
            .Returns(
                Result.Success(
                    new PagedResult<EntityLookupItem>(
                        [Owner(ids[0]), Owner(ids[1])],
                        totalCount: 3,
                        pageNumber: 1,
                        pageSize: 2
                    )
                )
            );
        _lookup
            .SearchAsync(
                Arg.Is<EntityLookupRequest>(r => r.Page == 2),
                Arg.Any<CancellationToken>()
            )
            .Returns(
                Result.Success(
                    new PagedResult<EntityLookupItem>(
                        [Owner(ids[2])],
                        totalCount: 3,
                        pageNumber: 2,
                        pageSize: 2
                    )
                )
            );
        _values
            .GetByOwnersAsync(
                Arg.Any<string>(),
                Arg.Any<IReadOnlyCollection<Guid>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(new List<ValueEntity>());

        var result = await _sut.Handle(
            new ExportCustomFieldValuesQuery("hrms.staff-member"),
            default
        );

        result.IsFailure.Should().BeFalse();
        Exported.Select(r => r.RecordId).Distinct().Should().HaveCount(3);
        await _lookup
            .Received(1)
            .SearchAsync(
                Arg.Is<EntityLookupRequest>(r => r.Page == 1),
                Arg.Any<CancellationToken>()
            );
        await _lookup
            .Received(1)
            .SearchAsync(
                Arg.Is<EntityLookupRequest>(r => r.Page == 2),
                Arg.Any<CancellationToken>()
            );
    }

    // ── Row cap ─────────────────────────────────────────────────────────────────────────────────

    [Fact]
    public async Task AnOverSizedExport_ShouldBeRefused_NotSilentlyTruncated()
    {
        var tooMany = Enumerable.Range(0, 10_001).Select(i => Field($"f{i}")).ToArray();
        ReturnsDefinitions(tooMany);
        ReturnsOwnerPage(Owner(Guid.NewGuid()));

        var result = await _sut.Handle(
            new ExportCustomFieldValuesQuery("hrms.staff-member"),
            default
        );

        result.IsFailure.Should().BeTrue();
        result.Error.Type.Should().Be(ErrorType.Validation);
        await _documentGeneration.DidNotReceiveWithAnyArgs().GenerateReportDocumentAsync(default!);
    }

    [Fact]
    public async Task ExactlyTheCap_ShouldBeAllowed()
    {
        var exactly = Enumerable.Range(0, 10_000).Select(i => Field($"f{i}")).ToArray();
        ReturnsDefinitions(exactly);
        ReturnsOwnerPage(Owner(Guid.NewGuid()));
        _values
            .GetByOwnersAsync(
                Arg.Any<string>(),
                Arg.Any<IReadOnlyCollection<Guid>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(new List<ValueEntity>());

        var result = await _sut.Handle(
            new ExportCustomFieldValuesQuery("hrms.staff-member"),
            default
        );

        result.IsFailure.Should().BeFalse();
    }

    // ── Row content ─────────────────────────────────────────────────────────────────────────────

    [Fact]
    public async Task EachRow_ShouldCarryTheOwnersDisplayNameAndEncryptedIds()
    {
        var ownerId = Guid.NewGuid();
        var field = Field("jersey_size");
        ReturnsDefinitions(field);
        ReturnsOwnerPage(Owner(ownerId, "Sara Ali"));
        _values
            .GetByOwnersAsync(
                "hrms.staff-member",
                Arg.Any<IReadOnlyCollection<Guid>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(
                new List<ValueEntity>
                {
                    new()
                    {
                        CustomFieldId = field.Id,
                        OwnerEntityId = ownerId,
                        ValueText = "Large",
                    },
                }
            );

        await _sut.Handle(new ExportCustomFieldValuesQuery("hrms.staff-member"), default);

        var row = Exported.Single();
        row.EntityTypeKey.Should().Be("hrms.staff-member");
        row.RecordLabel.Should().Be("Sara Ali");
        row.RecordId.Should().Be($"enc-{ownerId}");
        row.FieldKey.Should().Be("jersey_size");
        row.FieldId.Should().Be($"enc-{field.Id}");
        row.Value.Should().Be("Large");
    }

    [Fact]
    public async Task AnUnsetValue_ShouldExportAsAnEmptyString_NotBeOmitted()
    {
        // Long format is one row per (owner, field) -- including a field the owner has no stored
        // value for, so a completeness audit can see which fields are unset.
        var ownerId = Guid.NewGuid();
        ReturnsDefinitions(Field("jersey_size"));
        ReturnsOwnerPage(Owner(ownerId));
        _values
            .GetByOwnersAsync(
                Arg.Any<string>(),
                Arg.Any<IReadOnlyCollection<Guid>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(new List<ValueEntity>());

        await _sut.Handle(new ExportCustomFieldValuesQuery("hrms.staff-member"), default);

        var row = Exported.Single();
        row.Value.Should().BeEmpty();
    }

    [Fact]
    public async Task OneRowShouldBeProduced_PerOwner_PerField()
    {
        var owners = Enumerable.Range(0, 2).Select(_ => Guid.NewGuid()).ToArray();
        ReturnsDefinitions(Field("a"), Field("b"));
        ReturnsOwnerPage(owners.Select(id => Owner(id)).ToArray());
        _values
            .GetByOwnersAsync(
                Arg.Any<string>(),
                Arg.Any<IReadOnlyCollection<Guid>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(new List<ValueEntity>());

        await _sut.Handle(new ExportCustomFieldValuesQuery("hrms.staff-member"), default);

        Exported.Should().HaveCount(4); // 2 owners x 2 fields
    }

    [Fact]
    public async Task BooleanScalar_ShouldRenderAsYesNo()
    {
        var ownerId = Guid.NewGuid();
        var field = Field("is_active", type: CustomFieldValueType.Boolean);
        ReturnsDefinitions(field);
        ReturnsOwnerPage(Owner(ownerId));
        _values
            .GetByOwnersAsync(
                Arg.Any<string>(),
                Arg.Any<IReadOnlyCollection<Guid>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(
                new List<ValueEntity>
                {
                    new()
                    {
                        CustomFieldId = field.Id,
                        OwnerEntityId = ownerId,
                        ValueBoolean = true,
                    },
                }
            );

        await _sut.Handle(new ExportCustomFieldValuesQuery("hrms.staff-member"), default);

        Exported.Single().Value.Should().Be("Yes");
    }

    // ── Dual-write cutover ──────────────────────────────────────────────────────────────────────

    [Fact]
    public async Task Handle_ShouldReadFromEntityFieldValue_WhenTheTenantHasCutOver()
    {
        var ownerId = Guid.NewGuid();
        var tenantId = Guid.NewGuid();
        var field = Field("jersey_size");
        ReturnsDefinitions(field);
        ReturnsOwnerPage(Owner(ownerId));

        _cutoverOptions.Enabled = true;
        _featureProvider
            .GetFeatures()
            .Returns(
                new List<FeatureDefinition>
                {
                    new(
                        CustomFieldsCutoverFlags.FlagNameFor("hrms.staff-member"),
                        "Cutover",
                        "تحويل",
                        ValueType: "Boolean",
                        DefaultValue: "false"
                    ),
                }
            );
        _currentUser.TenantId.Returns(tenantId);
        _featureChecker
            .IsEnabledAsync(
                tenantId,
                CustomFieldsCutoverFlags.FlagNameFor("hrms.staff-member"),
                Arg.Any<CancellationToken>()
            )
            .Returns(true);
        _entityFieldValues
            .GetByOwnersAsync(
                "hrms.staff-member",
                Arg.Any<IReadOnlyCollection<Guid>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(
                new List<EntityValueEntity>
                {
                    new()
                    {
                        FieldDefinitionId = field.Id,
                        OwnerEntityId = ownerId,
                        ValueText = "Medium",
                    },
                }
            );

        await _sut.Handle(new ExportCustomFieldValuesQuery("hrms.staff-member"), default);

        Exported.Single().Value.Should().Be("Medium");
        await _values.DidNotReceiveWithAnyArgs().GetByOwnersAsync(default!, default!, default);
    }

    // ── Output shape ────────────────────────────────────────────────────────────────────────────

    [Fact]
    public async Task TheResult_ShouldCarryTheXlsxContentTypeAndAnXlsxFileName()
    {
        ReturnsDefinitions(Field("a"));
        ReturnsOwnerPage(Owner(Guid.NewGuid()));
        _values
            .GetByOwnersAsync(
                Arg.Any<string>(),
                Arg.Any<IReadOnlyCollection<Guid>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(new List<ValueEntity>());

        var result = await _sut.Handle(
            new ExportCustomFieldValuesQuery("hrms.staff-member"),
            default
        );

        result
            .Value.ContentType.Should()
            .Be("application/vnd.openxmlformats-officedocument.spreadsheetml.sheet");
        result.Value.FileName.Should().EndWith(".xlsx");
        result.Value.FileName.Should().Contain("hrms.staff-member".Replace(".", "."));
    }

    [Fact]
    public async Task RowOrder_ShouldFollowFieldSortOrderThenKey()
    {
        var ownerId = Guid.NewGuid();
        ReturnsDefinitions(
            Field("zebra", sortOrder: 2),
            Field("alpha", sortOrder: 1),
            Field("apple", sortOrder: 1)
        );
        ReturnsOwnerPage(Owner(ownerId));
        _values
            .GetByOwnersAsync(
                Arg.Any<string>(),
                Arg.Any<IReadOnlyCollection<Guid>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(new List<ValueEntity>());

        await _sut.Handle(new ExportCustomFieldValuesQuery("hrms.staff-member"), default);

        Exported.Select(r => r.FieldKey).Should().ContainInOrder("alpha", "apple", "zebra");
    }
}
