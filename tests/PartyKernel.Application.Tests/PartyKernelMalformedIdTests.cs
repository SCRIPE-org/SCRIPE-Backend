using AstraFlow.Mapper;
using AstraFlow.Testing;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Infrastructure.Services;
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
    private static ICurrentUser CurrentUserWithTenant()
    {
        var user = Substitute.For<ICurrentUser>();
        user.TenantId.Returns(Guid.NewGuid());
        return user;
    }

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

    // ---- Party ----

    [Fact]
    public async Task GetPartyById_ReturnsEmptyInternalId_NotThrow()
    {
        var handler = new GetPartyByIdQueryHandler(
            Substitute.For<IPartyRepository>(),
            new SecureIdMapper(new TestSecureIdCodec()),
            Localizer()
        );

        var act = async () =>
            await handler.Handle(new GetPartyByIdQuery(Guid.Empty), CancellationToken.None);
        await act.Should().NotThrowAsync();
        var result = await handler.Handle(
            new GetPartyByIdQuery(Guid.Empty),
            CancellationToken.None
        );
        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.InvalidId);
    }

    [Fact]
    public async Task UpdateParty_ReturnsEmptyInternalId_AndDoesNotMutate()
    {
        var unitOfWork = Substitute.For<IPartyKernelUnitOfWork>();
        var handler = new UpdatePartyCommandHandler(
            Substitute.For<IPartyRepository>(),
            unitOfWork,
            Substitute.For<IAdminReader>(),
            Substitute.For<ICustomerAccountReader>(),
            Localizer()
        );
        var command = new UpdatePartyCommand(Guid.Empty, PartyType.Person, "Name", null, null);

        var act = async () => await handler.Handle(command, CancellationToken.None);
        await act.Should().NotThrowAsync();
        var result = await handler.Handle(command, CancellationToken.None);
        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.InvalidId);
        await unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task DeleteParty_ReturnsEmptyInternalId_AndDoesNotMutate()
    {
        var unitOfWork = Substitute.For<IPartyKernelUnitOfWork>();
        var handler = new DeletePartyCommandHandler(
            Substitute.For<IPartyRepository>(),
            unitOfWork,
            Localizer(),
            Substitute.For<IPartyTenantUsageStore>(),
            Substitute.For<ICurrentUser>()
        );

        var act = async () =>
            await handler.Handle(new DeletePartyCommand(Guid.Empty), CancellationToken.None);
        await act.Should().NotThrowAsync();
        var result = await handler.Handle(
            new DeletePartyCommand(Guid.Empty),
            CancellationToken.None
        );
        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.InvalidId);
        await unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    // ---- PartyPerson ----

    [Fact]
    public async Task GetPartyPersonById_ReturnsEmptyInternalId_NotThrow()
    {
        var handler = new GetPartyPersonByIdQueryHandler(
            Substitute.For<IPartyPersonRepository>(),
            new SecureIdMapper(new TestSecureIdCodec()),
            Localizer()
        );

        var act = async () =>
            await handler.Handle(new GetPartyPersonByIdQuery(Guid.Empty), CancellationToken.None);
        await act.Should().NotThrowAsync();
        var result = await handler.Handle(
            new GetPartyPersonByIdQuery(Guid.Empty),
            CancellationToken.None
        );
        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.InvalidId);
    }

    [Fact]
    public async Task UpdatePartyPerson_ReturnsEmptyInternalId_AndDoesNotMutate()
    {
        var unitOfWork = Substitute.For<IPartyKernelUnitOfWork>();
        var handler = new UpdatePartyPersonCommandHandler(
            Substitute.For<IPartyPersonRepository>(),
            Substitute.For<IPartyRepository>(),
            unitOfWork,
            Localizer()
        );
        var command = new UpdatePartyPersonCommand(
            Guid.Empty,
            Guid.NewGuid(),
            "First",
            "Last",
            null,
            false
        );

        var act = async () => await handler.Handle(command, CancellationToken.None);
        await act.Should().NotThrowAsync();
        var result = await handler.Handle(command, CancellationToken.None);
        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.InvalidId);
        await unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task DeletePartyPerson_ReturnsEmptyInternalId_AndDoesNotMutate()
    {
        var handler = new DeletePartyPersonCommandHandler(
            Substitute.For<IPartyPersonRepository>(),
            Localizer()
        );

        var act = async () =>
            await handler.Handle(new DeletePartyPersonCommand(Guid.Empty), CancellationToken.None);
        await act.Should().NotThrowAsync();
        var result = await handler.Handle(
            new DeletePartyPersonCommand(Guid.Empty),
            CancellationToken.None
        );
        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.InvalidId);
    }

    // ---- PartyOrganization ----

    [Fact]
    public async Task GetPartyOrganizationById_ReturnsEmptyInternalId_NotThrow()
    {
        var handler = new GetPartyOrganizationByIdQueryHandler(
            Substitute.For<IPartyOrganizationRepository>(),
            new SecureIdMapper(new TestSecureIdCodec()),
            Localizer()
        );

        var act = async () =>
            await handler.Handle(
                new GetPartyOrganizationByIdQuery(Guid.Empty),
                CancellationToken.None
            );
        await act.Should().NotThrowAsync();
        var result = await handler.Handle(
            new GetPartyOrganizationByIdQuery(Guid.Empty),
            CancellationToken.None
        );
        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.InvalidId);
    }

    [Fact]
    public async Task UpdatePartyOrganization_ReturnsEmptyInternalId_AndDoesNotMutate()
    {
        var unitOfWork = Substitute.For<IPartyKernelUnitOfWork>();
        var handler = new UpdatePartyOrganizationCommandHandler(
            Substitute.For<IPartyOrganizationRepository>(),
            Substitute.For<IPartyRepository>(),
            unitOfWork,
            Localizer()
        );
        var command = new UpdatePartyOrganizationCommand(
            Guid.Empty,
            Guid.NewGuid(),
            "LegalName",
            null
        );

        var act = async () => await handler.Handle(command, CancellationToken.None);
        await act.Should().NotThrowAsync();
        var result = await handler.Handle(command, CancellationToken.None);
        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.InvalidId);
        await unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task DeletePartyOrganization_ReturnsEmptyInternalId_AndDoesNotMutate()
    {
        var handler = new DeletePartyOrganizationCommandHandler(
            Substitute.For<IPartyOrganizationRepository>(),
            Localizer()
        );

        var act = async () =>
            await handler.Handle(
                new DeletePartyOrganizationCommand(Guid.Empty),
                CancellationToken.None
            );
        await act.Should().NotThrowAsync();
        var result = await handler.Handle(
            new DeletePartyOrganizationCommand(Guid.Empty),
            CancellationToken.None
        );
        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.InvalidId);
    }

    // ---- PartyRole ----

    [Fact]
    public async Task GetPartyRoleById_ReturnsEmptyId_NotThrow()
    {
        var handler = new GetPartyRoleByIdQueryHandler(
            Substitute.For<IPartyRoleRepository>(),
            new SecureIdMapper(new TestSecureIdCodec()),
            Localizer()
        );

        var act = async () =>
            await handler.Handle(new GetPartyRoleByIdQuery(Guid.Empty), CancellationToken.None);
        await act.Should().NotThrowAsync();
        var result = await handler.Handle(
            new GetPartyRoleByIdQuery(Guid.Empty),
            CancellationToken.None
        );
        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.InvalidId);
    }

    [Fact]
    public async Task UpdatePartyRole_ReturnsEmptyId_AndDoesNotMutate()
    {
        var unitOfWork = Substitute.For<IPartyKernelUnitOfWork>();
        var handler = new UpdatePartyRoleCommandHandler(
            Substitute.For<IPartyRoleRepository>(),
            Substitute.For<IPartyRepository>(),
            unitOfWork,
            Localizer(),
            CurrentUserWithTenant()
        );
        var command = new UpdatePartyRoleCommand(
            Guid.Empty,
            Guid.NewGuid(),
            PartyRoleType.Customer,
            DateTime.UtcNow,
            null
        );

        var act = async () => await handler.Handle(command, CancellationToken.None);
        await act.Should().NotThrowAsync();
        var result = await handler.Handle(command, CancellationToken.None);
        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.InvalidId);
        await unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task DeletePartyRole_ReturnsEmptyId_AndDoesNotMutate()
    {
        var unitOfWork = Substitute.For<IPartyKernelUnitOfWork>();
        var handler = new DeletePartyRoleCommandHandler(
            Substitute.For<IPartyRoleRepository>(),
            unitOfWork,
            Localizer(),
            CurrentUserWithTenant()
        );

        var act = async () =>
            await handler.Handle(new DeletePartyRoleCommand(Guid.Empty), CancellationToken.None);
        await act.Should().NotThrowAsync();
        var result = await handler.Handle(
            new DeletePartyRoleCommand(Guid.Empty),
            CancellationToken.None
        );
        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.InvalidId);
        await unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    // ---- PartyRelationship ----

    [Fact]
    public async Task GetPartyRelationshipById_ReturnsEmptyId_NotThrow()
    {
        var handler = new GetPartyRelationshipByIdQueryHandler(
            Substitute.For<IPartyRelationshipRepository>(),
            CurrentUserWithTenant(),
            new SecureIdMapper(new TestSecureIdCodec()),
            Localizer()
        );

        var act = async () =>
            await handler.Handle(
                new GetPartyRelationshipByIdQuery(Guid.Empty),
                CancellationToken.None
            );
        await act.Should().NotThrowAsync();
        var result = await handler.Handle(
            new GetPartyRelationshipByIdQuery(Guid.Empty),
            CancellationToken.None
        );
        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.InvalidId);
    }

    [Fact]
    public async Task UpdatePartyRelationship_ReturnsEmptyId_AndDoesNotMutate()
    {
        var unitOfWork = Substitute.For<IPartyKernelUnitOfWork>();
        var handler = new UpdatePartyRelationshipCommandHandler(
            Substitute.For<IPartyRelationshipRepository>(),
            Substitute.For<IPartyRepository>(),
            unitOfWork,
            Localizer(),
            CurrentUserWithTenant()
        );
        var command = new UpdatePartyRelationshipCommand(
            Guid.Empty,
            Guid.NewGuid(),
            Guid.NewGuid(),
            PartyRelationshipType.Guardian,
            DateTime.UtcNow,
            null
        );

        var act = async () => await handler.Handle(command, CancellationToken.None);
        await act.Should().NotThrowAsync();
        var result = await handler.Handle(command, CancellationToken.None);
        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.InvalidId);
        await unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task DeletePartyRelationship_ReturnsEmptyId_AndDoesNotMutate()
    {
        var unitOfWork = Substitute.For<IPartyKernelUnitOfWork>();
        var handler = new DeletePartyRelationshipCommandHandler(
            Substitute.For<IPartyRelationshipRepository>(),
            unitOfWork,
            Localizer(),
            CurrentUserWithTenant()
        );

        var act = async () =>
            await handler.Handle(
                new DeletePartyRelationshipCommand(Guid.Empty),
                CancellationToken.None
            );
        await act.Should().NotThrowAsync();
        var result = await handler.Handle(
            new DeletePartyRelationshipCommand(Guid.Empty),
            CancellationToken.None
        );
        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.InvalidId);
        await unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    // ContactPoint route-token validation is exercised at the API/controller boundary. Application
    // handlers now accept internal Guid identifiers and deliberately have no encryption dependency.

    // ---- MergeCandidate ----

    [Fact]
    public async Task GetMergeCandidateById_ReturnsEmptyId_NotThrow()
    {
        var handler = new GetMergeCandidateByIdQueryHandler(
            Substitute.For<IMergeCandidateRepository>(),
            new SecureIdMapper(new TestSecureIdCodec()),
            Localizer()
        );

        var act = async () =>
            await handler.Handle(
                new GetMergeCandidateByIdQuery(Guid.Empty),
                CancellationToken.None
            );
        await act.Should().NotThrowAsync();
        var result = await handler.Handle(
            new GetMergeCandidateByIdQuery(Guid.Empty),
            CancellationToken.None
        );
        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.InvalidId);
    }

    [Fact]
    public async Task UpdateMergeCandidate_ReturnsEmptyId_AndDoesNotMutate()
    {
        var unitOfWork = Substitute.For<IPartyKernelUnitOfWork>();
        var currentUser = Substitute.For<ICurrentUser>();
        currentUser.TenantId.Returns(Guid.NewGuid());
        var handler = new UpdateMergeCandidateCommandHandler(
            Substitute.For<IMergeCandidateRepository>(),
            Substitute.For<IPartyRepository>(),
            unitOfWork,
            Localizer(),
            currentUser
        );
        var command = new UpdateMergeCandidateCommand(
            Guid.Empty,
            Guid.NewGuid(),
            Guid.NewGuid(),
            MergeCandidateStatus.Pending,
            0.9m,
            null
        );

        var act = async () => await handler.Handle(command, CancellationToken.None);
        await act.Should().NotThrowAsync();
        var result = await handler.Handle(command, CancellationToken.None);
        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.InvalidId);
        await unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task DeleteMergeCandidate_ReturnsEmptyId_AndDoesNotMutate()
    {
        var unitOfWork = Substitute.For<IPartyKernelUnitOfWork>();
        var currentUser = Substitute.For<ICurrentUser>();
        currentUser.TenantId.Returns(Guid.NewGuid());
        var handler = new DeleteMergeCandidateCommandHandler(
            Substitute.For<IMergeCandidateRepository>(),
            unitOfWork,
            Localizer(),
            currentUser
        );

        var act = async () =>
            await handler.Handle(
                new DeleteMergeCandidateCommand(Guid.Empty),
                CancellationToken.None
            );
        await act.Should().NotThrowAsync();
        var result = await handler.Handle(
            new DeleteMergeCandidateCommand(Guid.Empty),
            CancellationToken.None
        );
        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.InvalidId);
        await unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }
}
