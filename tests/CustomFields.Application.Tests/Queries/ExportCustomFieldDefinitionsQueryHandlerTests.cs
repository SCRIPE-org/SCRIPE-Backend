using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Documents;
using Core.Application.Localization;
using CustomFields.Application.Abstractions;
using CustomFields.Application.Queries;
using CustomFields.Domain.Entities;
using CustomFields.Domain.Enums;
using CustomFields.Domain.Interfaces;
using CoreDocumentFormat = Core.Application.Documents.DocumentFormat;

namespace CustomFields.Application.Tests.Queries;

/// <summary>
/// The definition-export handler — Wave 6 row 6.4.
///
/// THE SECURITY-CRITICAL ASSERTION IN THIS FILE
/// --------------------------------------------
/// <b>Restricted fields must be omitted from the workbook.</b>
/// <c>FieldProjectionMiddleware</c> enforces field-level security by rewriting a JSON body, and it
/// gates on <c>Content-Type: application/json</c> — so no file response in this product receives FLS
/// from it, and it cannot: you do not delete a column from a spreadsheet by editing text (finding
/// F-4). If this handler does not filter, the export becomes a read-around for every field
/// restriction an admin has configured: hidden in the UI, present in the spreadsheet.
///
/// Restrictions resolve PER ENTITY TYPE, because the resolver keys on the OWNER entity type's
/// permission resource. Resolving once for the whole export would apply one entity type's
/// restrictions to all of them — which would both leak and over-hide, in the same run.
/// </summary>
public sealed class ExportCustomFieldDefinitionsQueryHandlerTests
{
    private readonly ICustomFieldRepository _fields = Substitute.For<ICustomFieldRepository>();
    private readonly IEntityTypeRegistry _entityTypes = Substitute.For<IEntityTypeRegistry>();
    private readonly ICustomFieldRestrictionResolver _restrictions =
        Substitute.For<ICustomFieldRestrictionResolver>();
    private readonly IDocumentGenerationService _documentGeneration =
        Substitute.For<IDocumentGenerationService>();
    private readonly ILocalizer _l = Substitute.For<ILocalizer>();

    private readonly ExportCustomFieldDefinitionsQueryHandler _sut;

    /// <summary>Projected definition rows handed to DataTransfer — the thing under test.</summary>
    private IReadOnlyList<(string EntityTypeKey, string Key)> Exported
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
                .Rows.Select(r => (r["Entity type"] ?? string.Empty, r["Key"] ?? string.Empty))
                .ToList();
        }
    }

    public ExportCustomFieldDefinitionsQueryHandlerTests()
    {
        _entityTypes.IsRegistered(Arg.Any<string>()).Returns(true);
        _entityTypes
            .Get(Arg.Any<string>())
            .Returns(call => new EntityTypeItem(
                call.Arg<string>(),
                "TestModule",
                "Display",
                "Display",
                permissionResource: call.Arg<string>() + "-resource"
            ));
        _restrictions
            .GetRestrictedKeys(Arg.Any<string>())
            .Returns(new HashSet<string>(StringComparer.OrdinalIgnoreCase));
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
                        req.FileNameOverride ?? "custom-field-definitions.xlsx"
                    )
                );
            });
        _l[Arg.Any<string>()].Returns(c => c.Arg<string>());
        _l[Arg.Any<string>(), Arg.Any<object>()].Returns(c => c.Arg<string>());

        _sut = new ExportCustomFieldDefinitionsQueryHandler(
            _fields,
            _entityTypes,
            _restrictions,
            _documentGeneration,
            _l
        );
    }

    private static CustomField Field(string entityTypeKey, string key, int sortOrder = 0) =>
        new()
        {
            Id = Guid.NewGuid(),
            EntityTypeKey = entityTypeKey,
            Key = key,
            LabelEn = key,
            ValueType = CustomFieldValueType.Text,
            SortOrder = sortOrder,
        };

    private void Returns(params CustomField[] definitions) =>
        _fields
            .GetPagedAsync(
                Arg.Any<int>(),
                Arg.Any<int>(),
                Arg.Any<string?>(),
                Arg.Any<string?>(),
                Arg.Any<CancellationToken>()
            )
            .Returns((definitions, definitions.Length));

    // ── Field-level security ────────────────────────────────────────────────────────────────────

    [Fact]
    public async Task ARestrictedField_ShouldBeOmittedFromTheWorkbook()
    {
        // THE SECURITY TEST. Without this, the export is a read-around for every configured
        // restriction.
        Returns(Field("staff", "salary"), Field("staff", "jersey_size"));
        _restrictions
            .GetRestrictedKeys("staff-resource")
            .Returns(new HashSet<string>(["salary"], StringComparer.OrdinalIgnoreCase));

        var result = await _sut.Handle(new ExportCustomFieldDefinitionsQuery(), default);

        result.IsFailure.Should().BeFalse();
        Exported.Select(d => d.Key).Should().BeEquivalentTo(["jersey_size"]);
    }

    [Fact]
    public async Task RestrictionMatching_ShouldBeCaseInsensitive()
    {
        // Restricted names are hand-typed by an admin in a free-text tag input, and the shipped
        // middleware compares them OrdinalIgnoreCase. Diverging here would mean a field the UI hides
        // and the spreadsheet shows, decided by capitalisation.
        Returns(Field("staff", "Salary"));
        _restrictions
            .GetRestrictedKeys("staff-resource")
            .Returns(new HashSet<string>(["salary"], StringComparer.OrdinalIgnoreCase));

        await _sut.Handle(new ExportCustomFieldDefinitionsQuery(), default);

        Exported.Should().BeEmpty();
    }

    [Fact]
    public async Task RestrictionsShouldBeResolvedPerEntityType_NotOncePerExport()
    {
        // A restriction on staff must not hide the same-named field on players, and vice versa.
        // Resolving once would do both wrongly in a single run.
        Returns(Field("staff", "notes"), Field("player", "notes"));
        _restrictions
            .GetRestrictedKeys("staff-resource")
            .Returns(new HashSet<string>(["notes"], StringComparer.OrdinalIgnoreCase));
        _restrictions
            .GetRestrictedKeys("player-resource")
            .Returns(new HashSet<string>(StringComparer.OrdinalIgnoreCase));

        await _sut.Handle(new ExportCustomFieldDefinitionsQuery(), default);

        Exported.Should().HaveCount(1);
        Exported[0].EntityTypeKey.Should().Be("player");
    }

    [Fact]
    public async Task AnUnregisteredEntityType_ShouldHaveItsDefinitionsOmitted()
    {
        // Deny-by-default. Without a registered entity type there is no permission resource to
        // resolve restrictions against, so there is no way to know whether its fields are restricted
        // -- and the export would be the only place in the product that showed them.
        Returns(Field("ghost", "orphan"), Field("staff", "jersey_size"));
        _entityTypes.Get("ghost").Returns((EntityTypeItem?)null);

        await _sut.Handle(new ExportCustomFieldDefinitionsQuery(), default);

        Exported.Select(d => d.Key).Should().BeEquivalentTo(["jersey_size"]);
    }

    [Fact]
    public async Task AnEntityTypeWithNoPermissionResource_ShouldHaveItsDefinitionsOmitted()
    {
        // Same reasoning. An empty resource cannot be resolved against, so it is not trusted.
        Returns(Field("staff", "jersey_size"));
        _entityTypes
            .Get("staff")
            .Returns(new EntityTypeItem("staff", "M", "D", "D", permissionResource: ""));

        await _sut.Handle(new ExportCustomFieldDefinitionsQuery(), default);

        Exported.Should().BeEmpty();
    }

    // ── Row cap ─────────────────────────────────────────────────────────────────────────────────

    [Fact]
    public async Task AnOverSizedExport_ShouldBeRefused_NotSilentlyTruncated()
    {
        // A spreadsheet that stops at row 10,000 reads as a complete answer, and an admin auditing
        // their field configuration would have no way to tell. Refusing names the cap and tells them
        // to narrow by entity type.
        var tooMany = Enumerable.Range(0, 10_001).Select(i => Field("staff", $"f{i}")).ToArray();
        Returns(tooMany);

        var result = await _sut.Handle(new ExportCustomFieldDefinitionsQuery(), default);

        result.IsFailure.Should().BeTrue();
        result.Error.Type.Should().Be(ErrorType.Validation);
        await _documentGeneration
            .DidNotReceive()
            .GenerateReportDocumentAsync(
                Arg.Any<ReportDocumentRequest>(),
                Arg.Any<CancellationToken>()
            );
    }

    [Fact]
    public async Task ExactlyTheCap_ShouldBeAllowed()
    {
        // Off-by-one in the safe direction would refuse a legitimate export at the boundary.
        Returns(Enumerable.Range(0, 10_000).Select(i => Field("staff", $"f{i}")).ToArray());

        var result = await _sut.Handle(new ExportCustomFieldDefinitionsQuery(), default);

        result.IsFailure.Should().BeFalse();
    }

    [Fact]
    public async Task TheRepositoryShouldBeAskedForOneMoreThanTheCap()
    {
        // Otherwise an export of exactly the cap is indistinguishable from one that was truncated to
        // it, and the refusal above could never fire.
        Returns(Field("staff", "a"));

        await _sut.Handle(new ExportCustomFieldDefinitionsQuery(), default);

        await _fields
            .Received(1)
            .GetPagedAsync(1, 10_001, null, null, Arg.Any<CancellationToken>());
    }

    // ── Entity-type filter ──────────────────────────────────────────────────────────────────────

    [Fact]
    public async Task AnUnknownEntityTypeKey_ShouldFail_NotReturnAnEmptyWorkbook()
    {
        // An unregistered key naturally matches no row, so without validation a typo produces a
        // plausible "this entity type has no custom fields".
        _entityTypes.IsRegistered("typo").Returns(false);

        var result = await _sut.Handle(new ExportCustomFieldDefinitionsQuery("typo"), default);

        result.IsFailure.Should().BeTrue();
        result.Error.Type.Should().Be(ErrorType.Validation);
        await _documentGeneration
            .DidNotReceive()
            .GenerateReportDocumentAsync(
                Arg.Any<ReportDocumentRequest>(),
                Arg.Any<CancellationToken>()
            );
    }

    [Fact]
    public async Task AKnownEntityTypeKey_ShouldBePassedToTheRepository()
    {
        Returns(Field("staff", "a"));

        await _sut.Handle(new ExportCustomFieldDefinitionsQuery("staff"), default);

        await _fields
            .Received(1)
            .GetPagedAsync(
                Arg.Any<int>(),
                Arg.Any<int>(),
                null,
                "staff",
                Arg.Any<CancellationToken>()
            );
    }

    [Fact]
    public async Task AnEmptyEntityTypeKey_ShouldBeTreatedAsNoFilter()
    {
        // "" arrives from a query string that was present but blank. Passing it through would filter
        // on an entity type named "", which matches nothing.
        Returns(Field("staff", "a"));

        await _sut.Handle(new ExportCustomFieldDefinitionsQuery(string.Empty), default);

        await _fields
            .Received(1)
            .GetPagedAsync(
                Arg.Any<int>(),
                Arg.Any<int>(),
                null,
                null,
                Arg.Any<CancellationToken>()
            );
    }

    // ── Output shape ────────────────────────────────────────────────────────────────────────────

    [Fact]
    public async Task TheResult_ShouldCarryTheXlsxContentTypeAndAnXlsxFileName()
    {
        Returns(Field("staff", "a"));

        var result = await _sut.Handle(new ExportCustomFieldDefinitionsQuery(), default);

        result
            .Value.ContentType.Should()
            .Be("application/vnd.openxmlformats-officedocument.spreadsheetml.sheet");
        result.Value.FileName.Should().EndWith(".xlsx");
        result.Value.Data.Should().NotBeEmpty();
    }

    [Fact]
    public async Task TheFileName_ShouldNameTheEntityTypeWhenFiltered()
    {
        Returns(Field("staff", "a"));

        var result = await _sut.Handle(new ExportCustomFieldDefinitionsQuery("staff"), default);

        result.Value.FileName.Should().Contain("staff");
    }

    [Fact]
    public async Task RowOrder_ShouldBeStable_NotDependentOnRepositoryOrder()
    {
        // An admin diffing two exports must not see spurious churn. Grouping by entity type reorders
        // by first appearance, so the result is re-sorted deterministically afterwards.
        Returns(
            Field("staff", "zebra", sortOrder: 2),
            Field("player", "alpha", sortOrder: 1),
            Field("staff", "apple", sortOrder: 1)
        );

        await _sut.Handle(new ExportCustomFieldDefinitionsQuery(), default);

        Exported
            .Select(d => $"{d.EntityTypeKey}/{d.Key}")
            .Should()
            .ContainInOrder("player/alpha", "staff/apple", "staff/zebra");
    }

    [Fact]
    public async Task AnEmptyResult_ShouldStillProduceAWorkbook()
    {
        // An entity type with no fields gets a readable empty sheet, not a failure.
        Returns();

        var result = await _sut.Handle(new ExportCustomFieldDefinitionsQuery(), default);

        result.IsFailure.Should().BeFalse();
        await _documentGeneration
            .Received(1)
            .GenerateReportDocumentAsync(
                Arg.Is<ReportDocumentRequest>(r => r.Model.Sections![0].Rows.Count == 0),
                Arg.Any<CancellationToken>()
            );
    }
}
