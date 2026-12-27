using System.Text.Json;
using AstraFlow.Assertions;
using Compliance.Application.Abstractions;
using Compliance.Application.Commands.DataInventory;
using Compliance.Application.DTOs;
using Compliance.Application.Tests.Idempotency;
using Compliance.Domain.Entities;
using Compliance.Domain.Interfaces;
using Compliance.Infrastructure.Persistence.Repositories;
using Core.Application.Abstractions;
using Core.Application.Behaviors;
using Core.Application.Common;
using Core.Application.Idempotency;
using Core.Application.Localization;
using Core.Application.Services;
using Core.Infrastructure.Database;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using NSubstitute;
using TestCommon.Helpers;
using Xunit;

namespace Compliance.Application.Tests;

/// <summary>
/// Exercises data inventory restrictions with the actual resolver and tenant-scoped handler.
/// </summary>
public sealed class UpdateDataInventoryFieldRestrictionTests
{
    private readonly IComplianceUnitOfWork _unitOfWork = Substitute.For<IComplianceUnitOfWork>();
    private readonly IDataInventoryRepository _repository =
        Substitute.For<IDataInventoryRepository>();
    private readonly ICurrentUser _currentUser = Substitute.For<ICurrentUser>();
    private readonly ILocalizer _l = Substitute.For<ILocalizer>();
    private readonly Dictionary<string, List<string>> _restrictions = new();

    private readonly UpdateDataInventoryCommandHandler _handler;
    private readonly FieldRestrictionEnforcementBehavior<
        UpdateDataInventoryCommand,
        Result
    > _behavior;
    private readonly DataInventoryItem _item;

    private static readonly Guid TenantId = Guid.NewGuid();
    private static readonly Guid ItemId = Guid.NewGuid();
    private const string OriginalDescription = "original description";

    public UpdateDataInventoryFieldRestrictionTests()
    {
        _l[Arg.Any<string>(), Arg.Any<object>()].Returns("Field is restricted for this resource");
        _currentUser.TenantId.Returns(TenantId);
        _currentUser.RestrictedFields.Returns(_restrictions);

        _item = new DataInventoryItem
        {
            Id = ItemId,
            TenantId = TenantId,
            ModuleName = "Identity",
            EntityName = "User",
            FieldName = "Email",
            Description = OriginalDescription,
        };
        _repository.GetByIdAsync(ItemId, Arg.Any<CancellationToken>()).Returns(_item);

        _handler = new UpdateDataInventoryCommandHandler(_unitOfWork, _repository, _currentUser);

        _behavior = new FieldRestrictionEnforcementBehavior<UpdateDataInventoryCommand, Result>(
            new RestrictedFieldsResolver(_currentUser),
            _l
        );
    }

    private Task<Result> RunThroughBehavior(UpdateDataInventoryCommand command) =>
        _behavior.Handle(
            command,
            () => _handler.Handle(command, CancellationToken.None),
            CancellationToken.None
        );

    private static UpdateDataInventoryCommand Command(string? description) =>
        new(ItemId, "Identity", "User", "Email", "PII", description, true, true, "Consent");

    [Theory]
    [InlineData("compliance_data_inventory", "Description")]
    [InlineData("ComplianceDataInventory", "Description")]
    [InlineData("compliance_data_inventory", "DataCategory")]
    [InlineData("compliance_data_inventory", "Category")]
    public async Task RestrictedInventory_RefusesTextBeforeMutation(string key, string field)
    {
        _restrictions[key] = [field];

        var result = await RunThroughBehavior(Command(description: "attacker description"));

        var error = result.ShouldBeFailure(ErrorCodes.FieldRestricted);
        error.Type.Should().Be(ErrorType.Forbidden);
        error.Message.Should().NotContain("attacker description");
        error.Message.Should().NotContain("Description");
        _item.Description.Should().Be(OriginalDescription);
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    // (b) Description NOT restricted, real value sent -> unchanged behavior, update succeeds.
    [Fact]
    public async Task Handle_DescriptionNotRestricted_RealValueSent_UpdatesDescription()
    {
        var result = await RunThroughBehavior(Command(description: "new description"));

        result.ShouldBeSuccess();
        _item.Description.Should().Be("new description");
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    // (c) Restriction configured on a DIFFERENT resource key -> unaffected passthrough.
    [Fact]
    public async Task Handle_RestrictionOnDifferentResourceKey_DoesNotAffectDataInventoryWrite()
    {
        _restrictions["someOtherResource"] = ["Description"];

        var result = await RunThroughBehavior(Command(description: "new description"));

        result.ShouldBeSuccess();
        _item.Description.Should().Be("new description");
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Theory]
    [InlineData("compliance_data_inventory")]
    [InlineData("compliancedatainventory")]
    public async Task RestrictedDescription_OmissionKeepsExistingText(string resource)
    {
        _restrictions[resource] = ["Description"];
        (await RunThroughBehavior(Command(null))).ShouldBeSuccess();
        _item.Description.Should().Be(OriginalDescription);
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task UnrestrictedDescription_NullStillClearsText()
    {
        (await RunThroughBehavior(Command(null))).ShouldBeSuccess();
        _item.Description.Should().BeNull();
    }

    [Theory]
    [InlineData("IsIncludedInExport", true)]
    [InlineData("IsExportable", false)]
    [InlineData("IsAnonymizedOnErasure", true)]
    [InlineData("IsErasable", false)]
    public async Task RestrictedFlags_RejectChangesInBothDirections(string field, bool initial)
    {
        _restrictions["compliance_data_inventory"] = [field];
        _item.IsIncludedInExport = initial;
        _item.IsAnonymizedOnErasure = initial;
        var command = Command("changed") with { IsErasable = !initial, IsExportable = !initial };

        (await RunThroughBehavior(command)).ShouldBeFailure(ErrorCodes.FieldRestricted);

        _item.Description.Should().Be(OriginalDescription);
        _item.IsIncludedInExport.Should().Be(initial);
        _item.IsAnonymizedOnErasure.Should().Be(initial);
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task DirectEdit_OmittedRestrictedTextCannotClearStoredValues()
    {
        _restrictions["compliance_data_inventory"] =
        [
            "ModuleName",
            "EntityName",
            "FieldName",
            "DataCategory",
            "LegalBasis",
        ];
        var command = Command("visible edit") with
        {
            ModuleName = null!,
            EntityName = null!,
            FieldName = null!,
            Category = null!,
            LegalBasis = null!,
        };

        (await _handler.Handle(command, default)).ShouldBeSuccess();

        _item.ModuleName.Should().Be("Identity");
        _item.EntityName.Should().Be("User");
        _item.FieldName.Should().Be("Email");
        _item.DataCategory.Should().Be("Profile");
        _item.LegalBasis.Should().Be("Contract");
        _item.Description.Should().Be("visible edit");
    }

    [Theory]
    [InlineData(true, false)]
    [InlineData(false, false)]
    [InlineData(true, true)]
    [InlineData(false, true)]
    public async Task RestrictedWrite_PreservesConcurrentChangesToProtectedFields(
        bool initial,
        bool delete
    )
    {
        var actor = Guid.NewGuid();
        _currentUser.Id.Returns(actor);
        _restrictions["compliance_data_inventory"] =
        [
            "IsErasable",
            "IsIncludedInExport",
            "Description",
        ];
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        var options = new DbContextOptionsBuilder<TestComplianceDbContext>()
            .UseSqlite(connection)
            .Options;
        TestComplianceDbContext Open() =>
            new(options, new DatabaseOptions { Provider = "Sqlite" }, _currentUser);
        await using var writer = Open();
        await writer.Database.EnsureCreatedAsync();
        _item.IsAnonymizedOnErasure = initial;
        _item.IsIncludedInExport = initial;
        writer.Add(_item);
        await writer.SaveChangesAsync();

        await using var restricted = Open();
        var repository = new DataInventoryRepository(restricted);
        // Commit another writer's changes after authorization, before the restricted save.
        _unitOfWork
            .SaveChangesAsync(Arg.Any<CancellationToken>())
            .Returns(async call =>
            {
                var ct = call.Arg<CancellationToken>();
                _item.IsAnonymizedOnErasure = !initial;
                _item.IsIncludedInExport = !initial;
                _item.Description = "concurrent change";
                await writer.SaveChangesAsync(ct);
                return await restricted.SaveChangesAsync(ct);
            });

        var command = Command(null) with { IsErasable = initial, IsExportable = initial };
        var result = delete
            ? await new DeleteDataInventoryCommandHandler(
                _unitOfWork,
                repository,
                _currentUser
            ).Handle(new DeleteDataInventoryCommand(ItemId), default)
            : await new UpdateDataInventoryCommandHandler(
                _unitOfWork,
                repository,
                _currentUser
            ).Handle(command, default);
        result.ShouldBeSuccess();

        await using var reader = Open();
        var saved = await reader.DataInventoryItems.AsNoTracking().SingleAsync(x => x.Id == ItemId);
        saved.IsAnonymizedOnErasure.Should().Be(!initial);
        saved.IsIncludedInExport.Should().Be(!initial);
        saved.Description.Should().Be("concurrent change");
        saved.IsDeleted.Should().Be(delete);
        if (delete)
        {
            saved.DeletedAt.HasValue.Should().BeTrue();
            saved.DeletedBy.Should().Be(actor);
            saved.LegalBasis.Should().Be("Contract");
        }
        else
        {
            saved.LegalBasis.Should().Be(command.LegalBasis);
        }
    }

    [Theory]
    [InlineData(true, true)]
    [InlineData(true, false)]
    [InlineData(false, true)]
    [InlineData(false, false)]
    public async Task UpdateRequest_OmittedFlagsPreserveStoredValues(bool restricted, bool initial)
    {
        if (restricted)
            _restrictions["compliance_data_inventory"] = ["IsErasable", "IsIncludedInExport"];
        _item.IsAnonymizedOnErasure = initial;
        _item.IsIncludedInExport = !initial;

        var request = JsonSerializer.Deserialize<UpdateDataInventoryRequest>(
            """
            {"moduleName":"Identity","entityName":"User","fieldName":"Email",
             "dataCategory":"PII","description":"edited","legalBasis":"Consent"}
            """,
            JsonSerializerOptions.Web
        )!;
        var command = Command(request.Description) with
        {
            IsErasable = request.IsErasable,
            IsExportable = request.IsExportable,
        };

        (await RunThroughBehavior(command)).ShouldBeSuccess();
        _item.Description.Should().Be("edited");
        _item.IsAnonymizedOnErasure.Should().Be(initial);
        _item.IsIncludedInExport.Should().Be(!initial);
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task OmittedDescriptionAndExportFlagSurviveAnExplicitErasureChange()
    {
        _item.IsAnonymizedOnErasure = true;
        _item.IsIncludedInExport = true;
        var command = Command(null) with
        {
            DescriptionOmitted = true,
            IsErasable = false,
            IsExportable = null,
        };

        (await RunThroughBehavior(command)).ShouldBeSuccess();

        _item.Description.Should().Be(OriginalDescription);
        _item.IsAnonymizedOnErasure.Should().BeFalse();
        _item.IsIncludedInExport.Should().BeTrue();
    }

    [Fact]
    public void CompleteUpdateKeepsTheLegacyReceiptWhileOmissionIsDistinct()
    {
        var command = Command(null);
        var legacy = new
        {
            command.Id,
            command.ModuleName,
            command.EntityName,
            command.FieldName,
            command.Category,
            command.Description,
            IsErasable = true,
            IsExportable = true,
            command.LegalBasis,
            command.CachePrefixesToInvalidate,
            command.RequiredFeatureName,
            command.RestrictableResource,
        };
        var previous = IdempotencyFingerprint.ComputeFromJson(legacy);
        IdempotencyFingerprint.ComputeFromJson(command).Should().Be(previous);
        IdempotencyFingerprint
            .ComputeFromJson(command with { DescriptionOmitted = true })
            .Should()
            .NotBe(previous);
        IdempotencyFingerprint
            .ComputeFromJson(command with { IsErasable = null })
            .Should()
            .NotBe(previous);
    }

    [Fact]
    public async Task RestrictedFlags_AllowUnchangedValuesWhileEditingAnotherField()
    {
        _restrictions["compliancedatainventory"] = ["IsErasable", "IsIncludedInExport"];
        _item.IsIncludedInExport = true;
        _item.IsAnonymizedOnErasure = true;

        (await RunThroughBehavior(Command("new"))).ShouldBeSuccess();
        _item.Description.Should().Be("new");
    }

    [Theory]
    [InlineData("DataCategory", true)]
    [InlineData("IsIncludedInExport", false)]
    [InlineData("IsErasable", true)]
    [InlineData("Description", true)]
    public async Task RestrictedInventory_CreationRefusesProtectedInputs(string field, bool flag)
    {
        _restrictions["compliance_data_inventory"] = [field];
        var handler = new CreateDataInventoryCommandHandler(_unitOfWork, _repository, _currentUser);
        var behavior = new FieldRestrictionEnforcementBehavior<
            CreateDataInventoryCommand,
            Result<Guid>
        >(new RestrictedFieldsResolver(_currentUser), _l);
        var command = new CreateDataInventoryCommand(
            TenantId,
            "Identity",
            "User",
            "Email",
            "PII",
            "text",
            flag,
            flag,
            "Consent"
        );

        var result = await behavior.Handle(
            command,
            () => handler.Handle(command, default),
            default
        );

        result.ShouldBeFailure(ErrorCodes.FieldRestricted);
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Theory]
    [InlineData("DataCategory")]
    [InlineData("LegalBasis")]
    [InlineData("Description")]
    public async Task DirectHandlers_CheckRestrictedFieldsBeforeMutatingRows(string field)
    {
        _restrictions["compliance_data_inventory"] = [field];
        var create = new CreateDataInventoryCommandHandler(_unitOfWork, _repository, _currentUser);
        var command = new CreateDataInventoryCommand(
            TenantId,
            "Identity",
            "User",
            "Email",
            "PII",
            "changed",
            false,
            false,
            "Consent"
        );

        (await create.Handle(command, default)).ShouldBeFailure(ErrorCodes.FieldRestricted);
        (await _handler.Handle(Command("changed"), default)).ShouldBeFailure(
            ErrorCodes.FieldRestricted
        );
        _item.Description.Should().Be(OriginalDescription);
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }
}
