using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Documents;
using Core.Application.Localization;
using Core.Infrastructure.DataExchange;
using Core.Infrastructure.Documents;
using CustomFields.Application.Abstractions;
using CustomFields.Application.Queries;
using CustomFields.Infrastructure.Reporting;
using CoreDocumentFormat = Core.Application.Documents.DocumentFormat;

namespace CustomFields.Application.Tests.Reporting;

public sealed class CustomFieldsReportingProvidersTests
{
    [Fact]
    public void ExportQueries_ImplementRequireFeatureWithCustomFieldsEnabled()
    {
        IRequireFeature defQuery = new ExportCustomFieldDefinitionsQuery("crm.lead");
        IRequireFeature valQuery = new ExportCustomFieldValuesQuery("crm.lead");

        defQuery.RequiredFeatureName.Should().Be("CustomFields.Enabled");
        valQuery.RequiredFeatureName.Should().Be("CustomFields.Enabled");
    }

    [Fact]
    public async Task DefinitionsProvider_ExposesDescriptor_DelegatesToBuilder_AndRendersPdfXlsxCsv()
    {
        var builder = Substitute.For<ICustomFieldDefinitionsReportDatasetBuilder>();
        var sampleModel = new ReportDocumentModel(
            ReportKey: CustomFieldDefinitionsReportDatasetProvider.ReportKeyValue,
            ArtifactClass: DocumentArtifactClass.StructuredDataExport,
            Title: "Custom Field Definitions",
            GeneratedAtUtc: DateTime.UtcNow,
            Sections:
            [
                new ReportTableSection(
                    "Definitions",
                    [new ReportColumnSpec("Key", "Key", "المفتاح")],
                    [new Dictionary<string, string?> { ["Key"] = "jersey_size" }]
                ),
            ]
        );
        builder
            .BuildDefinitionsDatasetAsync(
                "crm.lead",
                "en",
                Arg.Any<CoreDocumentFormat>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(Result.Success(sampleModel));

        var sut = new CustomFieldDefinitionsReportDatasetProvider(builder);
        sut.Descriptor.ReportKey.Should().Be("custom-fields.definitions");
        sut.Descriptor.RequiredFeature.Should().Be("CustomFields.Enabled");
        sut.Descriptor.RequiredPermission.Should().Be("custom-fields.export");

        var renderer = new DocumentRenderEngine(
            new QuestPdfDocumentRenderer(),
            new SpreadsheetStreamEngine()
        );
        var brand = DocumentBrandContext.CreateScripeDefault();

        foreach (
            var fmt in new[]
            {
                CoreDocumentFormat.Xlsx,
                CoreDocumentFormat.Pdf,
                CoreDocumentFormat.Csv,
            }
        )
        {
            var res = await sut.BuildDatasetAsync(
                new ReportExecutionContext(
                    Guid.NewGuid(),
                    Guid.NewGuid(),
                    Filters: new Dictionary<string, string> { ["entityTypeKey"] = "crm.lead" },
                    RequestedFormat: fmt
                ),
                CancellationToken.None
            );
            res.IsSuccess.Should().BeTrue();
            var rendered = await renderer.RenderReportAsync(res.Value, brand, fmt);
            rendered.Content.Length.Should().BeGreaterThan(20);
        }
    }

    [Fact]
    public async Task ValuesProvider_RequiresEntityTypeKeyFilter_AndDelegatesWhenPresent()
    {
        var builder = Substitute.For<ICustomFieldValuesReportDatasetBuilder>();
        var l = Substitute.For<ILocalizer>();
        l[Arg.Any<string>()].Returns(c => c.Arg<string>());

        var sut = new CustomFieldValuesReportDatasetProvider(builder, l);
        sut.Descriptor.ReportKey.Should().Be("custom-fields.values");
        sut.Descriptor.RequiredFeature.Should().Be("CustomFields.Enabled");
        sut.Descriptor.RequiredPermission.Should().Be("custom-fields.view");

        var missingRes = await sut.BuildDatasetAsync(
            new ReportExecutionContext(Guid.NewGuid(), Guid.NewGuid()),
            CancellationToken.None
        );
        missingRes.IsFailure.Should().BeTrue();
        missingRes.Error.Type.Should().Be(ErrorType.Validation);

        builder
            .BuildValuesDatasetAsync(
                "hrms.staff-member",
                "ar",
                CoreDocumentFormat.Pdf,
                Arg.Any<CancellationToken>()
            )
            .Returns(
                Result.Success(
                    new ReportDocumentModel(
                        "custom-fields.values",
                        DocumentArtifactClass.StructuredDataExport,
                        "Values",
                        DateTime.UtcNow
                    )
                )
            );

        var okRes = await sut.BuildDatasetAsync(
            new ReportExecutionContext(
                Guid.NewGuid(),
                Guid.NewGuid(),
                Locale: "ar",
                Filters: new Dictionary<string, string> { ["entityTypeKey"] = "hrms.staff-member" },
                RequestedFormat: CoreDocumentFormat.Pdf
            ),
            CancellationToken.None
        );
        okRes.IsSuccess.Should().BeTrue();
    }
}
