using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Infrastructure.Services;
using AstraFlow.Mapper;
using Microsoft.Extensions.Options;
using PartyKernel.Application.Abstractions;
using PartyKernel.Application.Commands;
using PartyKernel.Application.Queries;
using PartyKernel.Domain.Entities;
using PartyKernel.Domain.Enums;
using PartyKernel.Domain.Interfaces;

namespace PartyKernel.Application.Tests;

/// <summary>
/// Encrypted-id boundary regression coverage for PartyKernel (recovery Batch 2).
/// Same defect class as Media/Identity/OrganizationCore: every id-taking handler calls
/// the THROWING <see cref="IIdEncryptionService.Decrypt"/>, so malformed/tampered/stale
/// input produces an uncontrolled HTTP 500 instead of the typed NotFound the handler
/// already intends. Uses the REAL <see cref="IdEncryptionService"/>.
/// Contract: reports/system-recovery/SCRIPE_Encrypted_Id_Safe_Decode_Contract.md case A/C.
/// </summary>
public sealed class PartyKernelMalformedIdTests
{
    private readonly IIdEncryptionService _realIdEncryption = new IdEncryptionService(
        Options.Create(new IdEncryptionOptions()));

    public static TheoryData<string> BadIds() =>
        new()
        {
            "not-a-valid-encrypted-payload!!",
            "undefined",
            "",
            "AAAA",
        };

    private static ILocalizer Localizer()
    {
        var localizer = Substitute.For<ILocalizer>();
        localizer["entity.invalidId", Arg.Any<object>()].Returns("Invalid id");
        return localizer;
    }

    // ---- Party ----

    [Theory]
    [MemberData(nameof(BadIds))]
    public async Task GetPartyById_ReturnsInvalidId_NotThrow(string badId)
    {
        var handler = new GetPartyByIdQueryHandler(
            Substitute.For<IPartyRepository>(), _realIdEncryption, Substitute.For<IMapper>(), Localizer());

        var act = async () => await handler.Handle(new GetPartyByIdQuery(badId), CancellationToken.None);
        await act.Should().NotThrowAsync();
        var result = await handler.Handle(new GetPartyByIdQuery(badId), CancellationToken.None);
        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.InvalidId);
    }

    [Theory]
    [MemberData(nameof(BadIds))]
    public async Task UpdateParty_ReturnsInvalidId_AndDoesNotMutate(string badId)
    {
        var unitOfWork = Substitute.For<IPartyKernelUnitOfWork>();
        var handler = new UpdatePartyCommandHandler(
            Substitute.For<IPartyRepository>(), _realIdEncryption, unitOfWork,
            Substitute.For<IAdminReader>(), Substitute.For<IUserReader>(), Localizer());
        var command = new UpdatePartyCommand(badId, PartyType.Person, "Name", null, null);

        var act = async () => await handler.Handle(command, CancellationToken.None);
        await act.Should().NotThrowAsync();
        var result = await handler.Handle(command, CancellationToken.None);
        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.InvalidId);
        await unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Theory]
    [MemberData(nameof(BadIds))]
    public async Task DeleteParty_ReturnsInvalidId_AndDoesNotMutate(string badId)
    {
        var unitOfWork = Substitute.For<IPartyKernelUnitOfWork>();
        var handler = new DeletePartyCommandHandler(
            Substitute.For<IPartyRepository>(), _realIdEncryption, unitOfWork, Localizer());

        var act = async () => await handler.Handle(new DeletePartyCommand(badId), CancellationToken.None);
        await act.Should().NotThrowAsync();
        var result = await handler.Handle(new DeletePartyCommand(badId), CancellationToken.None);
        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.InvalidId);
        await unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    // ---- PartyPerson ----

    [Theory]
    [MemberData(nameof(BadIds))]
    public async Task GetPartyPersonById_ReturnsInvalidId_NotThrow(string badId)
    {
        var handler = new GetPartyPersonByIdQueryHandler(
            Substitute.For<IPartyPersonRepository>(), _realIdEncryption, Substitute.For<IMapper>(), Localizer());

        var act = async () => await handler.Handle(new GetPartyPersonByIdQuery(badId), CancellationToken.None);
        await act.Should().NotThrowAsync();
        var result = await handler.Handle(new GetPartyPersonByIdQuery(badId), CancellationToken.None);
        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.InvalidId);
    }

    [Theory]
    [MemberData(nameof(BadIds))]
    public async Task UpdatePartyPerson_ReturnsInvalidId_AndDoesNotMutate(string badId)
    {
        var unitOfWork = Substitute.For<IPartyKernelUnitOfWork>();
        var handler = new UpdatePartyPersonCommandHandler(
            Substitute.For<IPartyPersonRepository>(), Substitute.For<IPartyRepository>(),
            _realIdEncryption, unitOfWork, Localizer());
        var command = new UpdatePartyPersonCommand(badId, Guid.NewGuid(), "First", "Last", null, false);

        var act = async () => await handler.Handle(command, CancellationToken.None);
        await act.Should().NotThrowAsync();
        var result = await handler.Handle(command, CancellationToken.None);
        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.InvalidId);
        await unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Theory]
    [MemberData(nameof(BadIds))]
    public async Task DeletePartyPerson_ReturnsInvalidId_AndDoesNotMutate(string badId)
    {
        var unitOfWork = Substitute.For<IPartyKernelUnitOfWork>();
        var handler = new DeletePartyPersonCommandHandler(
            Substitute.For<IPartyPersonRepository>(), _realIdEncryption, unitOfWork, Localizer());

        var act = async () => await handler.Handle(new DeletePartyPersonCommand(badId), CancellationToken.None);
        await act.Should().NotThrowAsync();
        var result = await handler.Handle(new DeletePartyPersonCommand(badId), CancellationToken.None);
        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.InvalidId);
        await unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    // ---- PartyOrganization ----

    [Theory]
    [MemberData(nameof(BadIds))]
    public async Task GetPartyOrganizationById_ReturnsInvalidId_NotThrow(string badId)
    {
        var handler = new GetPartyOrganizationByIdQueryHandler(
            Substitute.For<IPartyOrganizationRepository>(), _realIdEncryption, Substitute.For<IMapper>(), Localizer());

        var act = async () => await handler.Handle(new GetPartyOrganizationByIdQuery(badId), CancellationToken.None);
        await act.Should().NotThrowAsync();
        var result = await handler.Handle(new GetPartyOrganizationByIdQuery(badId), CancellationToken.None);
        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.InvalidId);
    }

    [Theory]
    [MemberData(nameof(BadIds))]
    public async Task UpdatePartyOrganization_ReturnsInvalidId_AndDoesNotMutate(string badId)
    {
        var unitOfWork = Substitute.For<IPartyKernelUnitOfWork>();
        var handler = new UpdatePartyOrganizationCommandHandler(
            Substitute.For<IPartyOrganizationRepository>(), Substitute.For<IPartyRepository>(),
            _realIdEncryption, unitOfWork, Localizer());
        var command = new UpdatePartyOrganizationCommand(badId, Guid.NewGuid(), "LegalName", null);

        var act = async () => await handler.Handle(command, CancellationToken.None);
        await act.Should().NotThrowAsync();
        var result = await handler.Handle(command, CancellationToken.None);
        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.InvalidId);
        await unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Theory]
    [MemberData(nameof(BadIds))]
    public async Task DeletePartyOrganization_ReturnsInvalidId_AndDoesNotMutate(string badId)
    {
        var unitOfWork = Substitute.For<IPartyKernelUnitOfWork>();
        var handler = new DeletePartyOrganizationCommandHandler(
            Substitute.For<IPartyOrganizationRepository>(), _realIdEncryption, unitOfWork, Localizer());

        var act = async () => await handler.Handle(new DeletePartyOrganizationCommand(badId), CancellationToken.None);
        await act.Should().NotThrowAsync();
        var result = await handler.Handle(new DeletePartyOrganizationCommand(badId), CancellationToken.None);
        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.InvalidId);
        await unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    // ---- PartyRole ----

    [Theory]
    [MemberData(nameof(BadIds))]
    public async Task GetPartyRoleById_ReturnsInvalidId_NotThrow(string badId)
    {
        var handler = new GetPartyRoleByIdQueryHandler(
            Substitute.For<IPartyRoleRepository>(), _realIdEncryption, Substitute.For<IMapper>(), Localizer());

        var act = async () => await handler.Handle(new GetPartyRoleByIdQuery(badId), CancellationToken.None);
        await act.Should().NotThrowAsync();
        var result = await handler.Handle(new GetPartyRoleByIdQuery(badId), CancellationToken.None);
        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.InvalidId);
    }

    [Theory]
    [MemberData(nameof(BadIds))]
    public async Task UpdatePartyRole_ReturnsInvalidId_AndDoesNotMutate(string badId)
    {
        var unitOfWork = Substitute.For<IPartyKernelUnitOfWork>();
        var handler = new UpdatePartyRoleCommandHandler(
            Substitute.For<IPartyRoleRepository>(), Substitute.For<IPartyRepository>(),
            _realIdEncryption, unitOfWork, Localizer());
        var command = new UpdatePartyRoleCommand(badId, Guid.NewGuid(), PartyRoleType.Customer, DateTime.UtcNow, null);

        var act = async () => await handler.Handle(command, CancellationToken.None);
        await act.Should().NotThrowAsync();
        var result = await handler.Handle(command, CancellationToken.None);
        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.InvalidId);
        await unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Theory]
    [MemberData(nameof(BadIds))]
    public async Task DeletePartyRole_ReturnsInvalidId_AndDoesNotMutate(string badId)
    {
        var unitOfWork = Substitute.For<IPartyKernelUnitOfWork>();
        var handler = new DeletePartyRoleCommandHandler(
            Substitute.For<IPartyRoleRepository>(), _realIdEncryption, unitOfWork, Localizer());

        var act = async () => await handler.Handle(new DeletePartyRoleCommand(badId), CancellationToken.None);
        await act.Should().NotThrowAsync();
        var result = await handler.Handle(new DeletePartyRoleCommand(badId), CancellationToken.None);
        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.InvalidId);
        await unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    // ---- PartyRelationship ----

    [Theory]
    [MemberData(nameof(BadIds))]
    public async Task GetPartyRelationshipById_ReturnsInvalidId_NotThrow(string badId)
    {
        var handler = new GetPartyRelationshipByIdQueryHandler(
            Substitute.For<IPartyRelationshipRepository>(), _realIdEncryption, Substitute.For<IMapper>(), Localizer());

        var act = async () => await handler.Handle(new GetPartyRelationshipByIdQuery(badId), CancellationToken.None);
        await act.Should().NotThrowAsync();
        var result = await handler.Handle(new GetPartyRelationshipByIdQuery(badId), CancellationToken.None);
        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.InvalidId);
    }

    [Theory]
    [MemberData(nameof(BadIds))]
    public async Task UpdatePartyRelationship_ReturnsInvalidId_AndDoesNotMutate(string badId)
    {
        var unitOfWork = Substitute.For<IPartyKernelUnitOfWork>();
        var handler = new UpdatePartyRelationshipCommandHandler(
            Substitute.For<IPartyRelationshipRepository>(), Substitute.For<IPartyRepository>(),
            _realIdEncryption, unitOfWork, Localizer());
        var command = new UpdatePartyRelationshipCommand(
            badId, Guid.NewGuid(), Guid.NewGuid(), PartyRelationshipType.Guardian, DateTime.UtcNow, null);

        var act = async () => await handler.Handle(command, CancellationToken.None);
        await act.Should().NotThrowAsync();
        var result = await handler.Handle(command, CancellationToken.None);
        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.InvalidId);
        await unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Theory]
    [MemberData(nameof(BadIds))]
    public async Task DeletePartyRelationship_ReturnsInvalidId_AndDoesNotMutate(string badId)
    {
        var unitOfWork = Substitute.For<IPartyKernelUnitOfWork>();
        var handler = new DeletePartyRelationshipCommandHandler(
            Substitute.For<IPartyRelationshipRepository>(), _realIdEncryption, unitOfWork, Localizer());

        var act = async () => await handler.Handle(new DeletePartyRelationshipCommand(badId), CancellationToken.None);
        await act.Should().NotThrowAsync();
        var result = await handler.Handle(new DeletePartyRelationshipCommand(badId), CancellationToken.None);
        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.InvalidId);
        await unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    // ---- ContactPoint ----

    [Theory]
    [MemberData(nameof(BadIds))]
    public async Task GetContactPointById_ReturnsInvalidId_NotThrow(string badId)
    {
        var handler = new GetContactPointByIdQueryHandler(
            Substitute.For<IContactPointRepository>(), _realIdEncryption, Substitute.For<IMapper>(), Localizer());

        var act = async () => await handler.Handle(new GetContactPointByIdQuery(badId), CancellationToken.None);
        await act.Should().NotThrowAsync();
        var result = await handler.Handle(new GetContactPointByIdQuery(badId), CancellationToken.None);
        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.InvalidId);
    }

    [Theory]
    [MemberData(nameof(BadIds))]
    public async Task UpdateContactPoint_ReturnsInvalidId_AndDoesNotMutate(string badId)
    {
        var unitOfWork = Substitute.For<IPartyKernelUnitOfWork>();
        var handler = new UpdateContactPointCommandHandler(
            Substitute.For<IContactPointRepository>(), Substitute.For<IPartyRepository>(),
            _realIdEncryption, unitOfWork, Localizer());
        var command = new UpdateContactPointCommand(badId, Guid.NewGuid(), ContactPointType.Email, "a@b.com", true);

        var act = async () => await handler.Handle(command, CancellationToken.None);
        await act.Should().NotThrowAsync();
        var result = await handler.Handle(command, CancellationToken.None);
        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.InvalidId);
        await unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Theory]
    [MemberData(nameof(BadIds))]
    public async Task DeleteContactPoint_ReturnsInvalidId_AndDoesNotMutate(string badId)
    {
        var unitOfWork = Substitute.For<IPartyKernelUnitOfWork>();
        var handler = new DeleteContactPointCommandHandler(
            Substitute.For<IContactPointRepository>(), _realIdEncryption, unitOfWork, Localizer());

        var act = async () => await handler.Handle(new DeleteContactPointCommand(badId), CancellationToken.None);
        await act.Should().NotThrowAsync();
        var result = await handler.Handle(new DeleteContactPointCommand(badId), CancellationToken.None);
        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.InvalidId);
        await unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    // ---- MergeCandidate ----

    [Theory]
    [MemberData(nameof(BadIds))]
    public async Task GetMergeCandidateById_ReturnsInvalidId_NotThrow(string badId)
    {
        var handler = new GetMergeCandidateByIdQueryHandler(
            Substitute.For<IMergeCandidateRepository>(), _realIdEncryption, Substitute.For<IMapper>(), Localizer());

        var act = async () => await handler.Handle(new GetMergeCandidateByIdQuery(badId), CancellationToken.None);
        await act.Should().NotThrowAsync();
        var result = await handler.Handle(new GetMergeCandidateByIdQuery(badId), CancellationToken.None);
        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.InvalidId);
    }

    [Theory]
    [MemberData(nameof(BadIds))]
    public async Task UpdateMergeCandidate_ReturnsInvalidId_AndDoesNotMutate(string badId)
    {
        var unitOfWork = Substitute.For<IPartyKernelUnitOfWork>();
        var handler = new UpdateMergeCandidateCommandHandler(
            Substitute.For<IMergeCandidateRepository>(), Substitute.For<IPartyRepository>(),
            _realIdEncryption, unitOfWork, Localizer());
        var command = new UpdateMergeCandidateCommand(
            badId, Guid.NewGuid(), Guid.NewGuid(), MergeCandidateStatus.Pending, 0.9m, null);

        var act = async () => await handler.Handle(command, CancellationToken.None);
        await act.Should().NotThrowAsync();
        var result = await handler.Handle(command, CancellationToken.None);
        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.InvalidId);
        await unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Theory]
    [MemberData(nameof(BadIds))]
    public async Task DeleteMergeCandidate_ReturnsInvalidId_AndDoesNotMutate(string badId)
    {
        var unitOfWork = Substitute.For<IPartyKernelUnitOfWork>();
        var handler = new DeleteMergeCandidateCommandHandler(
            Substitute.For<IMergeCandidateRepository>(), _realIdEncryption, unitOfWork, Localizer());

        var act = async () => await handler.Handle(new DeleteMergeCandidateCommand(badId), CancellationToken.None);
        await act.Should().NotThrowAsync();
        var result = await handler.Handle(new DeleteMergeCandidateCommand(badId), CancellationToken.None);
        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.InvalidId);
        await unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }
}
