using API.Controllers.DataTransfer;
using AstraFlow.Mediator;
using Core.Application;
using Core.Application.Common;
using Core.Application.DataExchange;
using Core.Application.DTOs;
using Core.Application.Idempotency;
using Core.Application.Localization;
using Core.Infrastructure.Architecture;
using Core.Infrastructure.Database;
using DataTransfer.Application.Abstractions;
using DataTransfer.Application.Commands;
using DataTransfer.Application.DTOs;
using DataTransfer.Application.Mapping;
using DataTransfer.Application.Queries;
using DataTransfer.Application.Validators;
using DataTransfer.Domain.Entities;
using DataTransfer.Domain.Enums;
using DataTransfer.Infrastructure;
using DataTransfer.Infrastructure.Persistence;
using DataTransfer.Infrastructure.Persistence.Seeding;
using DataTransfer.Infrastructure.Services;
using FluentValidation;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace DataTransfer.Application.Tests;

public sealed class DataTransferCqrsAndReviewRegressionTests
{
    [Fact]
    public void ValidateAndNormalizeRow_WhenDiagnosticColumnsAreExplicitlyMapped_IgnoresThemCleanlyOnReupload()
    {
        var columnsByKey = new Dictionary<string, DataExchangeColumnDescriptor>(
            StringComparer.OrdinalIgnoreCase
        )
        {
            ["Email"] = new(
                "Email",
                "Email",
                "البريد الإلكتروني",
                DataExchangeColumnType.Email,
                IsRequired: true,
                IsNaturalKey: true
            ),
            ["FullName"] = new(
                "FullName",
                "Full Name",
                "الاسم الكامل",
                DataExchangeColumnType.String,
                IsRequired: true
            ),
        };

        var rawCells = new Dictionary<string, string?>(StringComparer.OrdinalIgnoreCase)
        {
            ["Email"] = "corrected@club.test",
            ["FullName"] = "Corrected Athlete",
            ["_RowNumber"] = "14",
            ["_ErrorCode"] = "INVALID_EMAIL",
            ["_ErrorColumn"] = "Email",
            ["_ErrorMessage"] = "Previous run failed email check.",
            ["_CascadeParentRef"] = "crm.account:ACC-1",
        };

        DataExchangeColumnMapping[] mappings =
        [
            new("Email", "Email"),
            new("FullName", "FullName"),
            new("_RowNumber", "FullName"),
            new("_ErrorCode", "_ErrorCode"),
            new("_ErrorColumn", "_ErrorColumn"),
            new("_ErrorMessage", "_ErrorMessage"),
            new("_CascadeParentRef", "_CascadeParentRef"),
        ];

        var errors = DataExchangeMappingHelper.ValidateAndNormalizeRow(
            "Data",
            2,
            rawCells,
            mappings,
            columnsByKey,
            DataExchangeImportMode.Upsert,
            out var normalized
        );

        errors.Should().BeEmpty();
        normalized["Email"].Should().Be("corrected@club.test");
        normalized["FullName"].Should().Be("Corrected Athlete");
        normalized.Keys.Should().NotContain(k => k.StartsWith('_'));
    }

    [Theory]
    [InlineData("نعم", true)]
    [InlineData("صح", true)]
    [InlineData("١", true)]
    [InlineData("لا", false)]
    [InlineData("خطأ", false)]
    [InlineData("٠", false)]
    public void BilingualBooleanParsing_AcrossPartyAndIdentityHelpers_DelegatesToStrictNormalizer(
        string raw,
        bool expected
    )
    {
        SpreadsheetValueNormalizer.TryParseBooleanStrict(raw, out var parsed).Should().BeTrue();
        parsed.Should().Be(expected);
    }

    [Fact]
    public async Task ExecuteDataExchangeImportCommand_ImplementsSecretsMarkerAndDispatchesThroughOrchestrator()
    {
        var uploadId = Guid.NewGuid();
        var requestDto = new DataExchangeExecuteImportRequestDto(
            UploadId: uploadId,
            Format: "xlsx",
            OriginalFileName: "admins.xlsx",
            EntityKey: "identity.admin",
            IsMultiSheet: false,
            Mode: DataExchangeImportMode.Insert,
            OnboardingMode: DataExchangeIdentityOnboardingMode.OneTimeAutoPassword,
            AllowCreateMissingLookups: false,
            TimeZoneId: "UTC",
            Mappings: [new("Email", "Email")],
            SheetMappings: null
        );

        var command = new ExecuteDataExchangeImportCommand(requestDto, "idem-key-001");
        ((IIdempotentCommand)command).IsResponseCacheable.Should().BeFalse();

        var validator = new ExecuteDataExchangeImportCommandValidator();
        (await validator.ValidateAsync(command)).IsValid.Should().BeTrue();

        var expectedResponse = new DataExchangeExecuteImportResponseDto(
            JobId: Guid.NewGuid(),
            Status: DataTransferJobStatus.Completed,
            ExecutedSynchronously: true,
            TotalRows: 1,
            CommittedRows: 1,
            CreatedRows: 1,
            UpdatedRows: 0,
            RejectedRows: 0,
            CascadeDeferredRows: 0,
            HasRejectedWorkbook: false,
            RejectedDownloadPath: null,
            ErrorSummary: null
        );

        var orchestrator = Substitute.For<IDataExchangeOrchestrator>();
        orchestrator
            .ExecuteImportAsync(requestDto, Arg.Any<CancellationToken>())
            .Returns(Result.Success(expectedResponse));

        var handler = new ExecuteDataExchangeImportCommandHandler(orchestrator);
        var result = await handler.Handle(command, CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.Should().Be(expectedResponse);
    }

    [Fact]
    public async Task InspectAndDryRunValidators_RejectMissingRequiredProperties_AndAreAutoDiscoveredInDi()
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddCoreApplication(
            configuration: null,
            typeof(DataTransfer.Application.DependencyInjection)
        );
        using var sp = services.BuildServiceProvider();

        sp.GetServices<IValidator<InspectDataExchangeUploadCommand>>().Should().ContainSingle();
        sp.GetServices<IValidator<DryRunDataExchangeQuery>>().Should().ContainSingle();
        sp.GetServices<IValidator<ExecuteDataExchangeImportCommand>>().Should().ContainSingle();
        sp.GetServices<IValidator<ExecuteDataExchangeExportCommand>>().Should().ContainSingle();
        sp.GetServices<IValidator<SaveDataExchangePresetCommand>>().Should().ContainSingle();
        sp.GetServices<IValidator<DeleteDataExchangePresetCommand>>().Should().ContainSingle();

        var inspectValidator = sp.GetRequiredService<
            IValidator<InspectDataExchangeUploadCommand>
        >();
        var badInspect = new InspectDataExchangeUploadCommand("", Stream.Null, "");
        (await inspectValidator.ValidateAsync(badInspect)).IsValid.Should().BeFalse();

        var dryRunValidator = sp.GetRequiredService<IValidator<DryRunDataExchangeQuery>>();
        var badDryRun = new DryRunDataExchangeQuery(
            new DataExchangeDryRunRequestDto(
                UploadId: Guid.Empty,
                Format: "",
                EntityKey: "",
                IsMultiSheet: false,
                Mode: DataExchangeImportMode.Insert,
                OnboardingMode: DataExchangeIdentityOnboardingMode.StagedPendingInvite,
                AllowCreateMissingLookups: false,
                TimeZoneId: null,
                Mappings: null,
                SheetMappings: null
            )
        );
        (await dryRunValidator.ValidateAsync(badDryRun)).IsValid.Should().BeFalse();
    }

    [Fact]
    public void DataTransferMaps_ToJobDto_MapsAllPropertiesAccuratelyViaCompileTimeGenerator()
    {
        var jobId = Guid.NewGuid();
        var createdAt = new DateTime(2026, 11, 13, 18, 0, 0, DateTimeKind.Utc);
        var startedAt = createdAt.AddSeconds(2);
        var completedAt = createdAt.AddSeconds(12);
        var expiresAt = createdAt.AddHours(24);

        var job = new DataTransferJob
        {
            Id = jobId,
            Kind = DataTransferJobKind.MultiSheetMigration,
            EntityKey = "crm.account",
            IsMultiSheet = true,
            ImportMode = "Upsert",
            OnboardingMode = "StagedPendingInvite",
            FileFormat = "xlsx",
            OriginalFileName = "commercial-migration.xlsx",
            Status = DataTransferJobStatus.CompletedWithErrors,
            TotalRows = 120,
            ValidRows = 118,
            CommittedRows = 115,
            CreatedRows = 90,
            UpdatedRows = 25,
            RejectedRows = 5,
            RejectedBlobKey = "rejected/tenant/job.xlsx",
            ExportBlobKey = null,
            ErrorSummary = "115 row(s) committed; 5 row(s) rejected.",
            CreatedAt = createdAt,
            StartedAtUtc = startedAt,
            CompletedAtUtc = completedAt,
            ExpiresAtUtc = expiresAt,
        };

        var dto = job.ToJobDto();

        dto.Id.Should().Be(jobId);
        dto.Kind.Should().Be(DataTransferJobKind.MultiSheetMigration);
        dto.EntityKey.Should().Be("crm.account");
        dto.IsMultiSheet.Should().BeTrue();
        dto.ImportMode.Should().Be("Upsert");
        dto.OnboardingMode.Should().Be("StagedPendingInvite");
        dto.FileFormat.Should().Be("xlsx");
        dto.OriginalFileName.Should().Be("commercial-migration.xlsx");
        dto.Status.Should().Be(DataTransferJobStatus.CompletedWithErrors);
        dto.TotalRows.Should().Be(120);
        dto.ValidRows.Should().Be(118);
        dto.CommittedRows.Should().Be(115);
        dto.CreatedRows.Should().Be(90);
        dto.UpdatedRows.Should().Be(25);
        dto.RejectedRows.Should().Be(5);
        dto.HasRejectedWorkbook.Should().BeTrue();
        dto.HasExportWorkbook.Should().BeFalse();
        dto.ErrorSummary.Should().Be("115 row(s) committed; 5 row(s) rejected.");
        dto.CreatedAt.Should().Be(createdAt);
        dto.StartedAtUtc.Should().Be(startedAt);
        dto.CompletedAtUtc.Should().Be(completedAt);
        dto.ExpiresAtUtc.Should().Be(expiresAt);

        DataTransferJob? nullJob = null;
        Action act = () => nullJob!.ToJobDto();
        act.Should().Throw<ArgumentNullException>();
    }

    [Fact]
    public void DataTransferMaps_ToPresetDto_MapsAllPropertiesAccuratelyViaCompileTimeGenerator()
    {
        var presetId = Guid.NewGuid();
        var createdAt = new DateTime(2026, 11, 13, 19, 30, 0, DateTimeKind.Utc);
        DataExchangeColumnMapping[] mappings =
        [
            new("Club Email", "Email", new DataExchangeTransformRule(Trim: true, Lowercase: true)),
            new("Legal Name", "LegalNameEn", new DataExchangeTransformRule(Trim: true)),
        ];

        var entity = new SavedMappingPreset
        {
            Id = presetId,
            EntityKey = "crm.lead",
            Name = "Standard Lead Intake",
            ImportMode = "Insert",
            MappingJson = "[]",
            IsDefault = true,
            CreatedAt = createdAt,
        };

        var dto = entity.ToPresetDto(mappings, DataExchangeImportMode.Insert);

        dto.Id.Should().Be(presetId);
        dto.EntityKey.Should().Be("crm.lead");
        dto.Name.Should().Be("Standard Lead Intake");
        dto.ImportMode.Should().Be(DataExchangeImportMode.Insert);
        dto.IsDefault.Should().BeTrue();
        dto.CreatedAt.Should().Be(createdAt);
        dto.Mappings.Should().Equal(mappings);
    }

    [Fact]
    public async Task DataTransferController_InspectUpload_WhenFileNullOrEmpty_ReturnsStandardizedBadRequestErrorResponse()
    {
        var mediator = Substitute.For<ISender>();
        var controller = new DataTransferController(mediator)
        {
            ControllerContext = new ControllerContext { HttpContext = new DefaultHttpContext() },
        };

        var nullResult = await controller.InspectUpload("crm.lead", multiSheet: false, file: null);
        var badReqNull = nullResult.Should().BeOfTypeAndWhich<BadRequestObjectResult>().Subject;
        badReqNull.StatusCode.Should().Be(StatusCodes.Status400BadRequest);
        var errNull = badReqNull.Value.Should().BeOfTypeAndWhich<ErrorResponse>().Subject;
        errNull.StatusCode.Should().Be(StatusCodes.Status400BadRequest);
        errNull.ErrorCode.Should().Be(ErrorCodes.ValidationFailed);
        errNull.Message.Should().Be("A non-empty .xlsx, .csv, or .tsv file is required.");

        var emptyFile = new FormFile(Stream.Null, 0, 0, "file", "empty.xlsx");
        var emptyResult = await controller.InspectUpload(
            "crm.lead",
            multiSheet: false,
            file: emptyFile
        );
        var badReqEmpty = emptyResult.Should().BeOfTypeAndWhich<BadRequestObjectResult>().Subject;
        var errEmpty = badReqEmpty.Value.Should().BeOfTypeAndWhich<ErrorResponse>().Subject;
        errEmpty.StatusCode.Should().Be(StatusCodes.Status400BadRequest);
        errEmpty.ErrorCode.Should().Be(ErrorCodes.ValidationFailed);
        errEmpty.Message.Should().Be("A non-empty .xlsx, .csv, or .tsv file is required.");

        await mediator
            .DidNotReceiveWithAnyArgs()
            .Send(Arg.Any<InspectDataExchangeUploadCommand>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task DataTransferDevDataSeeder_SeedDevAsync_WhenExecutedTwice_IsIdempotentAndProducesZeroDuplicates()
    {
        var dbName = $"datatransfer-dev-seed-{Guid.NewGuid():N}";
        var services = new ServiceCollection();
        services.AddSingleton<ILoggerFactory>(NullLoggerFactory.Instance);
        services.AddScoped<DataTransferDbContext>(_ =>
        {
            var dbOpts = new DbContextOptionsBuilder<PostgreSqlDataTransferDbContext>()
                .UseInMemoryDatabase(dbName)
                .Options;
            return new PostgreSqlDataTransferDbContext(
                dbOpts,
                new DatabaseOptions { Mode = "Single", Provider = "PostgreSql" }
            );
        });
        services.AddScoped<IModuleDevDataSeeder, DataTransferDevDataSeeder>();

        await using var provider = services.BuildServiceProvider(validateScopes: true);
        using var checkScope = provider.CreateScope();
        var devSeeder = checkScope.ServiceProvider.GetRequiredService<IModuleDevDataSeeder>();

        devSeeder.ModuleName.Should().Be("DataTransfer");
        devSeeder.Order.Should().Be(155);

        await devSeeder.SeedDevAsync(provider);
        await devSeeder.SeedDevAsync(provider);

        using var verifyScope = provider.CreateScope();
        var db = verifyScope.ServiceProvider.GetRequiredService<DataTransferDbContext>();

        var presets = await db
            .MappingPresets.IgnoreQueryFilters()
            .OrderBy(p => p.TenantId)
            .ThenBy(p => p.EntityKey)
            .ToListAsync();
        presets.Should().HaveCount(3);
        presets
            .Where(p => p.TenantId == DevSeedConstants.AhlyTenantId)
            .Select(p => p.EntityKey)
            .Should()
            .Equal("crm.contact", "crm.lead");
        presets.Should().OnlyContain(p => p.IsDefault);
        presets
            .Should()
            .Contain(p =>
                p.TenantId == DevSeedConstants.ArabContractorsTenantId && p.EntityKey == "crm.lead"
            );
        presets
            .Single(p => p.EntityKey == "crm.contact")
            .MappingJson.Should()
            .Contain("FullNameEn");

        var jobs = await db.Jobs.IgnoreQueryFilters().ToListAsync();
        jobs.Should().ContainSingle();
        var job = jobs[0];
        job.TenantId.Should().Be(DevSeedConstants.AhlyTenantId);
        job.EntityKey.Should().Be("crm.lead");
        job.OriginalFileName.Should().Be("ahly-initial-leads-migration.xlsx");
        job.Status.Should().Be(DataTransferJobStatus.Completed);
        job.TotalRows.Should().Be(25);
        job.CommittedRows.Should().Be(25);
        job.CreatedRows.Should().Be(22);
        job.UpdatedRows.Should().Be(3);
        job.RejectedRows.Should().Be(0);

        var diServices = new ServiceCollection();
        var config = new ConfigurationBuilder()
            .AddInMemoryCollection(
                new Dictionary<string, string?>
                {
                    ["Database:Mode"] = "Single",
                    ["Database:Provider"] = "PostgreSql",
                    ["Database:ConnectionString"] =
                        "Host=localhost;Database=scripe_test;Username=postgres;Password=postgres",
                }
            )
            .Build();
        diServices.AddDataTransferModule(config);
        diServices
            .Should()
            .Contain(sd =>
                sd.ServiceType == typeof(IModuleDevDataSeeder)
                && sd.ImplementationType == typeof(DataTransferDevDataSeeder)
                && sd.Lifetime == ServiceLifetime.Scoped
            );
    }
}
