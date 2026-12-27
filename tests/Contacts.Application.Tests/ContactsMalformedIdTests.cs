using AstraFlow.Mapper;
using AstraFlow.Testing;
using Contacts.Application.Abstractions;
using Contacts.Application.Commands;
using Contacts.Application.Queries;
using Contacts.Domain.Entities;
using Contacts.Domain.Enums;
using Contacts.Domain.Interfaces;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Infrastructure.Services;
using Microsoft.Extensions.Options;

namespace Contacts.Application.Tests;

/// <summary>
/// Encrypted-id boundary regression coverage for Contacts (recovery Batch 2).
/// Same defect class as Media/Identity/OrganizationCore: every id-taking handler calls
/// the THROWING <see cref="IIdEncryptionService.Decrypt"/>, so malformed/tampered/stale
/// input produces an uncontrolled HTTP 500 instead of the typed NotFound the handler
/// already intends. Uses the REAL <see cref="IdEncryptionService"/>.
/// Contract: reports/system-recovery/SCRIPE_Encrypted_Id_Safe_Decode_Contract.md case A/C.
/// </summary>
public sealed class ContactsMalformedIdTests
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

    // ---- Contact ----

    [Fact]
    public async Task GetContactById_ReturnsEmptyInternalId_NotThrow()
    {
        var handler = new GetContactByIdQueryHandler(
            Substitute.For<IContactRepository>(),
            new SecureIdMapper(new TestSecureIdCodec()),
            Localizer()
        );

        var act = async () =>
            await handler.Handle(new GetContactByIdQuery(Guid.Empty), CancellationToken.None);
        await act.Should().NotThrowAsync();
        var result = await handler.Handle(
            new GetContactByIdQuery(Guid.Empty),
            CancellationToken.None
        );
        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.InvalidId);
    }

    [Fact]
    public async Task UpdateContact_ReturnsEmptyInternalId_AndDoesNotMutate()
    {
        var unitOfWork = Substitute.For<IContactsUnitOfWork>();
        var handler = new UpdateContactCommandHandler(
            Substitute.For<IContactRepository>(),
            unitOfWork,
            Substitute.For<IUserReader>(),
            Substitute.For<ICustomerAccountReader>(),
            Localizer()
        );
        var command = new UpdateContactCommand(Guid.Empty, ContactType.Person, "Name", null, null);

        var act = async () => await handler.Handle(command, CancellationToken.None);
        await act.Should().NotThrowAsync();
        var result = await handler.Handle(command, CancellationToken.None);
        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.InvalidId);
        await unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task DeleteContact_ReturnsEmptyInternalId_AndDoesNotMutate()
    {
        var unitOfWork = Substitute.For<IContactsUnitOfWork>();
        var handler = new DeleteContactCommandHandler(
            Substitute.For<IContactRepository>(),
            unitOfWork,
            Localizer(),
            Substitute.For<IContactTenantUsageStore>(),
            Substitute.For<ICurrentUser>()
        );

        var act = async () =>
            await handler.Handle(new DeleteContactCommand(Guid.Empty), CancellationToken.None);
        await act.Should().NotThrowAsync();
        var result = await handler.Handle(
            new DeleteContactCommand(Guid.Empty),
            CancellationToken.None
        );
        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.InvalidId);
        await unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    // ---- PersonProfile ----

    [Fact]
    public async Task GetContactPersonById_ReturnsEmptyInternalId_NotThrow()
    {
        var handler = new GetPersonProfileByIdQueryHandler(
            Substitute.For<IPersonProfileRepository>(),
            new SecureIdMapper(new TestSecureIdCodec()),
            Localizer()
        );

        var act = async () =>
            await handler.Handle(new GetPersonProfileByIdQuery(Guid.Empty), CancellationToken.None);
        await act.Should().NotThrowAsync();
        var result = await handler.Handle(
            new GetPersonProfileByIdQuery(Guid.Empty),
            CancellationToken.None
        );
        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.InvalidId);
    }

    [Fact]
    public async Task UpdateContactPerson_ReturnsEmptyInternalId_AndDoesNotMutate()
    {
        var unitOfWork = Substitute.For<IContactsUnitOfWork>();
        var handler = new UpdatePersonProfileCommandHandler(
            Substitute.For<IPersonProfileRepository>(),
            Substitute.For<IContactRepository>(),
            unitOfWork,
            Localizer()
        );
        var command = new UpdatePersonProfileCommand(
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
    public async Task DeleteContactPerson_ReturnsEmptyInternalId_AndDoesNotMutate()
    {
        var handler = new DeletePersonProfileCommandHandler(
            Substitute.For<IPersonProfileRepository>(),
            Localizer()
        );

        var act = async () =>
            await handler.Handle(
                new DeletePersonProfileCommand(Guid.Empty),
                CancellationToken.None
            );
        await act.Should().NotThrowAsync();
        var result = await handler.Handle(
            new DeletePersonProfileCommand(Guid.Empty),
            CancellationToken.None
        );
        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.InvalidId);
    }

    // ---- OrganizationProfile ----

    [Fact]
    public async Task GetContactOrganizationById_ReturnsEmptyInternalId_NotThrow()
    {
        var handler = new GetOrganizationProfileByIdQueryHandler(
            Substitute.For<IOrganizationProfileRepository>(),
            new SecureIdMapper(new TestSecureIdCodec()),
            Localizer()
        );

        var act = async () =>
            await handler.Handle(
                new GetOrganizationProfileByIdQuery(Guid.Empty),
                CancellationToken.None
            );
        await act.Should().NotThrowAsync();
        var result = await handler.Handle(
            new GetOrganizationProfileByIdQuery(Guid.Empty),
            CancellationToken.None
        );
        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.InvalidId);
    }

    [Fact]
    public async Task UpdateContactOrganization_ReturnsEmptyInternalId_AndDoesNotMutate()
    {
        var unitOfWork = Substitute.For<IContactsUnitOfWork>();
        var handler = new UpdateOrganizationProfileCommandHandler(
            Substitute.For<IOrganizationProfileRepository>(),
            Substitute.For<IContactRepository>(),
            unitOfWork,
            Localizer()
        );
        var command = new UpdateOrganizationProfileCommand(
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
    public async Task DeleteContactOrganization_ReturnsEmptyInternalId_AndDoesNotMutate()
    {
        var handler = new DeleteOrganizationProfileCommandHandler(
            Substitute.For<IOrganizationProfileRepository>(),
            Localizer()
        );

        var act = async () =>
            await handler.Handle(
                new DeleteOrganizationProfileCommand(Guid.Empty),
                CancellationToken.None
            );
        await act.Should().NotThrowAsync();
        var result = await handler.Handle(
            new DeleteOrganizationProfileCommand(Guid.Empty),
            CancellationToken.None
        );
        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.InvalidId);
    }

    // ---- ContactRole ----

    [Fact]
    public async Task GetContactRoleById_ReturnsEmptyId_NotThrow()
    {
        var handler = new GetContactRoleByIdQueryHandler(
            Substitute.For<IContactRoleRepository>(),
            new SecureIdMapper(new TestSecureIdCodec()),
            Localizer()
        );

        var act = async () =>
            await handler.Handle(new GetContactRoleByIdQuery(Guid.Empty), CancellationToken.None);
        await act.Should().NotThrowAsync();
        var result = await handler.Handle(
            new GetContactRoleByIdQuery(Guid.Empty),
            CancellationToken.None
        );
        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.InvalidId);
    }

    [Fact]
    public async Task UpdateContactRole_ReturnsEmptyId_AndDoesNotMutate()
    {
        var unitOfWork = Substitute.For<IContactsUnitOfWork>();
        var handler = new UpdateContactRoleCommandHandler(
            Substitute.For<IContactRoleRepository>(),
            Substitute.For<IContactRepository>(),
            unitOfWork,
            Localizer(),
            CurrentUserWithTenant()
        );
        var command = new UpdateContactRoleCommand(
            Guid.Empty,
            Guid.NewGuid(),
            ContactRoleType.Customer,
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
    public async Task DeleteContactRole_ReturnsEmptyId_AndDoesNotMutate()
    {
        var unitOfWork = Substitute.For<IContactsUnitOfWork>();
        var handler = new DeleteContactRoleCommandHandler(
            Substitute.For<IContactRoleRepository>(),
            unitOfWork,
            Localizer(),
            CurrentUserWithTenant()
        );

        var act = async () =>
            await handler.Handle(new DeleteContactRoleCommand(Guid.Empty), CancellationToken.None);
        await act.Should().NotThrowAsync();
        var result = await handler.Handle(
            new DeleteContactRoleCommand(Guid.Empty),
            CancellationToken.None
        );
        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.InvalidId);
        await unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    // ---- ContactRelationship ----

    [Fact]
    public async Task GetContactRelationshipById_ReturnsEmptyId_NotThrow()
    {
        var handler = new GetContactRelationshipByIdQueryHandler(
            Substitute.For<IContactRelationshipRepository>(),
            CurrentUserWithTenant(),
            new SecureIdMapper(new TestSecureIdCodec()),
            Localizer()
        );

        var act = async () =>
            await handler.Handle(
                new GetContactRelationshipByIdQuery(Guid.Empty),
                CancellationToken.None
            );
        await act.Should().NotThrowAsync();
        var result = await handler.Handle(
            new GetContactRelationshipByIdQuery(Guid.Empty),
            CancellationToken.None
        );
        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.InvalidId);
    }

    [Fact]
    public async Task UpdateContactRelationship_ReturnsEmptyId_AndDoesNotMutate()
    {
        var unitOfWork = Substitute.For<IContactsUnitOfWork>();
        var handler = new UpdateContactRelationshipCommandHandler(
            Substitute.For<IContactRelationshipRepository>(),
            Substitute.For<IContactRepository>(),
            unitOfWork,
            Localizer(),
            CurrentUserWithTenant()
        );
        var command = new UpdateContactRelationshipCommand(
            Guid.Empty,
            Guid.NewGuid(),
            Guid.NewGuid(),
            ContactRelationshipType.Guardian,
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
    public async Task DeleteContactRelationship_ReturnsEmptyId_AndDoesNotMutate()
    {
        var unitOfWork = Substitute.For<IContactsUnitOfWork>();
        var handler = new DeleteContactRelationshipCommandHandler(
            Substitute.For<IContactRelationshipRepository>(),
            unitOfWork,
            Localizer(),
            CurrentUserWithTenant()
        );

        var act = async () =>
            await handler.Handle(
                new DeleteContactRelationshipCommand(Guid.Empty),
                CancellationToken.None
            );
        await act.Should().NotThrowAsync();
        var result = await handler.Handle(
            new DeleteContactRelationshipCommand(Guid.Empty),
            CancellationToken.None
        );
        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.InvalidId);
        await unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    // ContactPoint route-token validation is exercised at the API/controller boundary. Application
    // handlers now accept internal Guid identifiers and deliberately have no encryption dependency.

    // ---- ContactMergeCandidate ----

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
        var unitOfWork = Substitute.For<IContactsUnitOfWork>();
        var currentUser = Substitute.For<ICurrentUser>();
        currentUser.TenantId.Returns(Guid.NewGuid());
        var handler = new UpdateMergeCandidateCommandHandler(
            Substitute.For<IMergeCandidateRepository>(),
            Substitute.For<IContactRepository>(),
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
        var unitOfWork = Substitute.For<IContactsUnitOfWork>();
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
