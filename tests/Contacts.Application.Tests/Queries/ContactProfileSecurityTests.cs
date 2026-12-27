using Contacts.Application.DTOs;
using Contacts.Application.Queries;
using Contacts.Domain.Entities;
using Contacts.Domain.Enums;
using Contacts.Domain.Interfaces;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using NSubstitute;

namespace Contacts.Application.Tests.Queries;

public sealed class ContactProfileSecurityTests
{
    [Fact]
    public async Task Profile_read_requires_an_authenticated_tenant_before_repository_access()
    {
        var contacts = Substitute.For<IContactRepository>();
        var currentUser = Substitute.For<ICurrentUser>();
        currentUser.TenantId.Returns((Guid?)null);
        var handler = CreateHandler(
            contacts,
            currentUser,
            Substitute.For<IPersonProfileRepository>(),
            EmptyRestrictions()
        );

        var result = await handler.Handle(new(Guid.NewGuid()), default);

        Assert.False(result.IsSuccess);
        Assert.Equal(ErrorCodes.NotAuthenticated, result.Error.Code);
        await contacts.DidNotReceive().GetByIdAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Person_profile_requires_typed_view_permission()
    {
        var tenant = Guid.NewGuid();
        var contactId = Guid.NewGuid();
        var currentUser = User(tenant);
        currentUser.HasPermissionForTenant("person-profiles.view", tenant).Returns(false);
        var contacts = Substitute.For<IContactRepository>();
        contacts
            .GetByIdAsync(contactId, Arg.Any<CancellationToken>())
            .Returns(
                new Contact
                {
                    Id = contactId,
                    TenantId = tenant,
                    Type = ContactType.Person,
                    DisplayName = "Mariam",
                }
            );
        var people = Substitute.For<IPersonProfileRepository>();
        var handler = CreateHandler(contacts, currentUser, people, EmptyRestrictions(), contactId);

        var result = await handler.Handle(new(contactId), default);

        Assert.False(result.IsSuccess);
        Assert.Equal(ErrorCodes.Forbidden, result.Error.Code);
        await people
            .DidNotReceive()
            .GetByContactIdAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Profile_masks_restricted_full_name_and_duplicate_display_name_alias()
    {
        var tenant = Guid.NewGuid();
        var contactId = Guid.NewGuid();
        var currentUser = User(tenant);
        currentUser.HasPermissionForTenant("person-profiles.view", tenant).Returns(true);
        var contacts = Substitute.For<IContactRepository>();
        contacts
            .GetByIdAsync(contactId, Arg.Any<CancellationToken>())
            .Returns(
                new Contact
                {
                    Id = contactId,
                    TenantId = tenant,
                    Type = ContactType.Person,
                    DisplayName = "Mariam",
                    CreatedAt = DateTime.UtcNow,
                    ModifiedAt = DateTime.UtcNow,
                }
            );
        var people = Substitute.For<IPersonProfileRepository>();
        people
            .GetByContactIdAsync(contactId, Arg.Any<CancellationToken>())
            .Returns(
                new PersonProfile
                {
                    ContactId = contactId,
                    TenantId = tenant,
                    FullName = "Mariam",
                }
            );
        var restrictions = EmptyRestrictions();
        restrictions
            .GetRestrictedFieldsAsync("person-profiles", Arg.Any<CancellationToken>())
            .Returns(
                Task.FromResult(new HashSet<string>(["FullName"], StringComparer.OrdinalIgnoreCase))
            );
        var handler = CreateHandler(contacts, currentUser, people, restrictions, contactId);

        var result = await handler.Handle(new(contactId), default);

        Assert.True(result.IsSuccess);
        Assert.Null(result.Value.FullName);
        Assert.Null(result.Value.DisplayName);
        Assert.Equal("contact-token", result.Value.Id);
        Assert.NotEqual(default, result.Value.CreatedAt);
        Assert.NotNull(result.Value.ModifiedAt);
    }

    private static ICurrentUser User(Guid tenant)
    {
        var currentUser = Substitute.For<ICurrentUser>();
        currentUser.TenantId.Returns(tenant);
        return currentUser;
    }

    private static IRestrictedFieldsResolver EmptyRestrictions()
    {
        var restrictions = Substitute.For<IRestrictedFieldsResolver>();
        restrictions
            .GetRestrictedFieldsAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(_ => Task.FromResult(new HashSet<string>(StringComparer.OrdinalIgnoreCase)));
        return restrictions;
    }

    private static GetContactProfileByIdQueryHandler CreateHandler(
        IContactRepository contacts,
        ICurrentUser currentUser,
        IPersonProfileRepository people,
        IRestrictedFieldsResolver restrictions,
        Guid contactId = default
    )
    {
        var ids = Substitute.For<IIdEncryptionService>();
        ids.TryDecrypt("contact-token").Returns(contactId == Guid.Empty ? Guid.NewGuid() : contactId);
        ids.Encrypt(Arg.Any<Guid>()).Returns("contact-token");
        return new GetContactProfileByIdQueryHandler(
            contacts,
            people,
            Substitute.For<IOrganizationProfileRepository>(),
            ids,
            currentUser,
            restrictions,
            Substitute.For<ILocalizer>()
        );
    }
}
