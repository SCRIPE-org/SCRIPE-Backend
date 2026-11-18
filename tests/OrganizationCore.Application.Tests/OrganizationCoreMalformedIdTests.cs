using AstraFlow.Mapper;
using AstraFlow.Testing;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Infrastructure.Services;
using Microsoft.Extensions.Options;
using NSubstitute;
using OrganizationCore.Application.Abstractions;
using OrganizationCore.Application.Commands;
using OrganizationCore.Application.Queries;
using OrganizationCore.Domain.Interfaces;

namespace OrganizationCore.Application.Tests;

/// <summary>
/// Encrypted-id boundary regression coverage for OrganizationCore (recovery Batch 2).
/// Same defect class as Media/Identity: every id-taking handler calls the THROWING
/// <see cref="IIdEncryptionService.Decrypt"/>, so malformed/tampered/stale input produces
/// an uncontrolled HTTP 500 instead of the typed NotFound the handler already intends.
/// Uses the REAL <see cref="IdEncryptionService"/> -- a substitute configured to return
/// Guid.Empty only proves the substitute.
/// Contract: reports/system-recovery/SCRIPE_Encrypted_Id_Safe_Decode_Contract.md case A/C.
/// </summary>
public sealed class OrganizationCoreMalformedIdTests
{
    private readonly IIdEncryptionService _realIdEncryption = new IdEncryptionService(
        Options.Create(new IdEncryptionOptions())
    );

    public static TheoryData<string> BadIds() =>
        new() { "not-a-valid-encrypted-payload!!", "undefined", "", "AAAA" };

    private static ILocalizer Localizer()
    {
        var localizer = Substitute.For<ILocalizer>();
        localizer["entity.invalidId", Arg.Any<object>()].Returns("Invalid id");
        return localizer;
    }

    // ---- Branch ----

    [Theory]
    [MemberData(nameof(BadIds))]
    public async Task GetBranchById_ReturnsInvalidId_NotThrow(string badId)
    {
        var handler = new GetBranchByIdQueryHandler(
            Substitute.For<IBranchRepository>(),
            _realIdEncryption,
            new SecureIdMapper(new TestSecureIdCodec()),
            Localizer()
        );

        var act = async () =>
            await handler.Handle(new GetBranchByIdQuery(badId), CancellationToken.None);
        await act.Should().NotThrowAsync();
        var result = await handler.Handle(new GetBranchByIdQuery(badId), CancellationToken.None);
        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.InvalidId);
    }

    [Theory]
    [MemberData(nameof(BadIds))]
    public async Task UpdateBranch_ReturnsInvalidId_AndDoesNotMutate(string badId)
    {
        var unitOfWork = Substitute.For<IOrganizationCoreUnitOfWork>();
        var handler = new UpdateBranchCommandHandler(
            Substitute.For<IBranchRepository>(),
            Substitute.For<IBusinessUnitRepository>(),
            _realIdEncryption,
            unitOfWork,
            Localizer(),
            Substitute.For<ICurrentUser>()
        );
        var command = new UpdateBranchCommand(badId, "Name", "encrypted-business-unit-id", null);

        var act = async () => await handler.Handle(command, CancellationToken.None);
        await act.Should().NotThrowAsync();
        var result = await handler.Handle(command, CancellationToken.None);
        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.InvalidId);
        await unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Theory]
    [MemberData(nameof(BadIds))]
    public async Task DeleteBranch_ReturnsInvalidId_AndDoesNotMutate(string badId)
    {
        var repository = Substitute.For<IBranchRepository>();
        var unitOfWork = Substitute.For<IOrganizationCoreUnitOfWork>();
        var handler = new DeleteBranchCommandHandler(
            repository,
            _realIdEncryption,
            unitOfWork,
            Localizer(),
            Substitute.For<ICurrentUser>()
        );

        var act = async () =>
            await handler.Handle(new DeleteBranchCommand(badId), CancellationToken.None);
        await act.Should().NotThrowAsync();
        var result = await handler.Handle(new DeleteBranchCommand(badId), CancellationToken.None);
        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.InvalidId);
        await unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    // ---- BusinessUnit ----

    [Theory]
    [MemberData(nameof(BadIds))]
    public async Task GetBusinessUnitById_ReturnsInvalidId_NotThrow(string badId)
    {
        var handler = new GetBusinessUnitByIdQueryHandler(
            Substitute.For<IBusinessUnitRepository>(),
            _realIdEncryption,
            new SecureIdMapper(new TestSecureIdCodec()),
            Localizer()
        );

        var act = async () =>
            await handler.Handle(new GetBusinessUnitByIdQuery(badId), CancellationToken.None);
        await act.Should().NotThrowAsync();
        var result = await handler.Handle(
            new GetBusinessUnitByIdQuery(badId),
            CancellationToken.None
        );
        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.InvalidId);
    }

    [Theory]
    [MemberData(nameof(BadIds))]
    public async Task UpdateBusinessUnit_ReturnsInvalidId_AndDoesNotMutate(string badId)
    {
        var unitOfWork = Substitute.For<IOrganizationCoreUnitOfWork>();
        var handler = new UpdateBusinessUnitCommandHandler(
            Substitute.For<IBusinessUnitRepository>(),
            Substitute.For<ILegalEntityRepository>(),
            _realIdEncryption,
            unitOfWork,
            Localizer(),
            Substitute.For<ICurrentUser>()
        );
        var command = new UpdateBusinessUnitCommand(
            badId,
            "Name",
            "encrypted-legal-entity-id",
            null
        );

        var act = async () => await handler.Handle(command, CancellationToken.None);
        await act.Should().NotThrowAsync();
        var result = await handler.Handle(command, CancellationToken.None);
        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.InvalidId);
        await unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Theory]
    [MemberData(nameof(BadIds))]
    public async Task DeleteBusinessUnit_ReturnsInvalidId_AndDoesNotMutate(string badId)
    {
        var unitOfWork = Substitute.For<IOrganizationCoreUnitOfWork>();
        var handler = new DeleteBusinessUnitCommandHandler(
            Substitute.For<IBusinessUnitRepository>(),
            _realIdEncryption,
            unitOfWork,
            Localizer(),
            Substitute.For<ICurrentUser>()
        );

        var act = async () =>
            await handler.Handle(new DeleteBusinessUnitCommand(badId), CancellationToken.None);
        await act.Should().NotThrowAsync();
        var result = await handler.Handle(
            new DeleteBusinessUnitCommand(badId),
            CancellationToken.None
        );
        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.InvalidId);
        await unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    // ---- Department ----

    [Theory]
    [MemberData(nameof(BadIds))]
    public async Task GetDepartmentById_ReturnsInvalidId_NotThrow(string badId)
    {
        var handler = new GetDepartmentByIdQueryHandler(
            Substitute.For<IDepartmentRepository>(),
            _realIdEncryption,
            new SecureIdMapper(new TestSecureIdCodec()),
            Localizer()
        );

        var act = async () =>
            await handler.Handle(new GetDepartmentByIdQuery(badId), CancellationToken.None);
        await act.Should().NotThrowAsync();
        var result = await handler.Handle(
            new GetDepartmentByIdQuery(badId),
            CancellationToken.None
        );
        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.InvalidId);
    }

    [Theory]
    [MemberData(nameof(BadIds))]
    public async Task UpdateDepartment_ReturnsInvalidId_AndDoesNotMutate(string badId)
    {
        var unitOfWork = Substitute.For<IOrganizationCoreUnitOfWork>();
        var handler = new UpdateDepartmentCommandHandler(
            Substitute.For<IDepartmentRepository>(),
            Substitute.For<IBranchRepository>(),
            _realIdEncryption,
            unitOfWork,
            Localizer(),
            Substitute.For<ICurrentUser>()
        );
        var command = new UpdateDepartmentCommand(badId, "Name", "encrypted-branch-id", null);

        var act = async () => await handler.Handle(command, CancellationToken.None);
        await act.Should().NotThrowAsync();
        var result = await handler.Handle(command, CancellationToken.None);
        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.InvalidId);
        await unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Theory]
    [MemberData(nameof(BadIds))]
    public async Task DeleteDepartment_ReturnsInvalidId_AndDoesNotMutate(string badId)
    {
        var unitOfWork = Substitute.For<IOrganizationCoreUnitOfWork>();
        var handler = new DeleteDepartmentCommandHandler(
            Substitute.For<IDepartmentRepository>(),
            _realIdEncryption,
            unitOfWork,
            Localizer(),
            Substitute.For<ICurrentUser>()
        );

        var act = async () =>
            await handler.Handle(new DeleteDepartmentCommand(badId), CancellationToken.None);
        await act.Should().NotThrowAsync();
        var result = await handler.Handle(
            new DeleteDepartmentCommand(badId),
            CancellationToken.None
        );
        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.InvalidId);
        await unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    // ---- LegalEntity ----

    [Theory]
    [MemberData(nameof(BadIds))]
    public async Task GetLegalEntityById_ReturnsInvalidId_NotThrow(string badId)
    {
        var handler = new GetLegalEntityByIdQueryHandler(
            Substitute.For<ILegalEntityRepository>(),
            _realIdEncryption,
            new SecureIdMapper(new TestSecureIdCodec()),
            Localizer()
        );

        var act = async () =>
            await handler.Handle(new GetLegalEntityByIdQuery(badId), CancellationToken.None);
        await act.Should().NotThrowAsync();
        var result = await handler.Handle(
            new GetLegalEntityByIdQuery(badId),
            CancellationToken.None
        );
        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.InvalidId);
    }

    [Theory]
    [MemberData(nameof(BadIds))]
    public async Task UpdateLegalEntity_ReturnsInvalidId_AndDoesNotMutate(string badId)
    {
        var unitOfWork = Substitute.For<IOrganizationCoreUnitOfWork>();
        var handler = new UpdateLegalEntityCommandHandler(
            Substitute.For<ILegalEntityRepository>(),
            _realIdEncryption,
            unitOfWork,
            Localizer(),
            Substitute.For<ICurrentUser>()
        );
        var command = new UpdateLegalEntityCommand(badId, "Name", null, "US", null);

        var act = async () => await handler.Handle(command, CancellationToken.None);
        await act.Should().NotThrowAsync();
        var result = await handler.Handle(command, CancellationToken.None);
        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.InvalidId);
        await unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Theory]
    [MemberData(nameof(BadIds))]
    public async Task DeleteLegalEntity_ReturnsInvalidId_AndDoesNotMutate(string badId)
    {
        var unitOfWork = Substitute.For<IOrganizationCoreUnitOfWork>();
        var handler = new DeleteLegalEntityCommandHandler(
            Substitute.For<ILegalEntityRepository>(),
            _realIdEncryption,
            unitOfWork,
            Localizer(),
            Substitute.For<ICurrentUser>()
        );

        var act = async () =>
            await handler.Handle(new DeleteLegalEntityCommand(badId), CancellationToken.None);
        await act.Should().NotThrowAsync();
        var result = await handler.Handle(
            new DeleteLegalEntityCommand(badId),
            CancellationToken.None
        );
        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.InvalidId);
        await unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    // ---- Site ----

    [Theory]
    [MemberData(nameof(BadIds))]
    public async Task GetSiteById_ReturnsInvalidId_NotThrow(string badId)
    {
        var handler = new GetSiteByIdQueryHandler(
            Substitute.For<ISiteRepository>(),
            _realIdEncryption,
            new SecureIdMapper(new TestSecureIdCodec()),
            Localizer()
        );

        var act = async () =>
            await handler.Handle(new GetSiteByIdQuery(badId), CancellationToken.None);
        await act.Should().NotThrowAsync();
        var result = await handler.Handle(new GetSiteByIdQuery(badId), CancellationToken.None);
        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.InvalidId);
    }

    [Theory]
    [MemberData(nameof(BadIds))]
    public async Task UpdateSite_ReturnsInvalidId_AndDoesNotMutate(string badId)
    {
        var unitOfWork = Substitute.For<IOrganizationCoreUnitOfWork>();
        var handler = new UpdateSiteCommandHandler(
            Substitute.For<ISiteRepository>(),
            Substitute.For<IBranchRepository>(),
            _realIdEncryption,
            unitOfWork,
            Localizer(),
            Substitute.For<ICurrentUser>()
        );
        var command = new UpdateSiteCommand(badId, "Name", "encrypted-branch-id", null, null);

        var act = async () => await handler.Handle(command, CancellationToken.None);
        await act.Should().NotThrowAsync();
        var result = await handler.Handle(command, CancellationToken.None);
        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.InvalidId);
        await unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Theory]
    [MemberData(nameof(BadIds))]
    public async Task DeleteSite_ReturnsInvalidId_AndDoesNotMutate(string badId)
    {
        var unitOfWork = Substitute.For<IOrganizationCoreUnitOfWork>();
        var handler = new DeleteSiteCommandHandler(
            Substitute.For<ISiteRepository>(),
            _realIdEncryption,
            unitOfWork,
            Localizer(),
            Substitute.For<ICurrentUser>()
        );

        var act = async () =>
            await handler.Handle(new DeleteSiteCommand(badId), CancellationToken.None);
        await act.Should().NotThrowAsync();
        var result = await handler.Handle(new DeleteSiteCommand(badId), CancellationToken.None);
        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.InvalidId);
        await unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    // ---- Team ----

    [Theory]
    [MemberData(nameof(BadIds))]
    public async Task GetTeamById_ReturnsInvalidId_NotThrow(string badId)
    {
        var handler = new GetTeamByIdQueryHandler(
            Substitute.For<ITeamRepository>(),
            _realIdEncryption,
            new SecureIdMapper(new TestSecureIdCodec()),
            Localizer()
        );

        var act = async () =>
            await handler.Handle(new GetTeamByIdQuery(badId), CancellationToken.None);
        await act.Should().NotThrowAsync();
        var result = await handler.Handle(new GetTeamByIdQuery(badId), CancellationToken.None);
        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.InvalidId);
    }

    [Theory]
    [MemberData(nameof(BadIds))]
    public async Task UpdateTeam_ReturnsInvalidId_AndDoesNotMutate(string badId)
    {
        var unitOfWork = Substitute.For<IOrganizationCoreUnitOfWork>();
        var handler = new UpdateTeamCommandHandler(
            Substitute.For<ITeamRepository>(),
            Substitute.For<IDepartmentRepository>(),
            _realIdEncryption,
            unitOfWork,
            Localizer(),
            Substitute.For<ICurrentUser>()
        );
        var command = new UpdateTeamCommand(badId, "Name", "encrypted-department-id");

        var act = async () => await handler.Handle(command, CancellationToken.None);
        await act.Should().NotThrowAsync();
        var result = await handler.Handle(command, CancellationToken.None);
        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.InvalidId);
        await unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Theory]
    [MemberData(nameof(BadIds))]
    public async Task DeleteTeam_ReturnsInvalidId_AndDoesNotMutate(string badId)
    {
        var unitOfWork = Substitute.For<IOrganizationCoreUnitOfWork>();
        var handler = new DeleteTeamCommandHandler(
            Substitute.For<ITeamRepository>(),
            _realIdEncryption,
            unitOfWork,
            Localizer(),
            Substitute.For<ICurrentUser>()
        );

        var act = async () =>
            await handler.Handle(new DeleteTeamCommand(badId), CancellationToken.None);
        await act.Should().NotThrowAsync();
        var result = await handler.Handle(new DeleteTeamCommand(badId), CancellationToken.None);
        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.InvalidId);
        await unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }
}
