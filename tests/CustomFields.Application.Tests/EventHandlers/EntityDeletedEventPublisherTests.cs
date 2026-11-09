using AwesomeAssertions;
using Core.Application;
using Core.Application.Abstractions;
using Core.Application.Services;
using Core.Domain.Events;
using Identity.Application;
using Microsoft.Extensions.DependencyInjection;

namespace CustomFields.Application.Tests.EventHandlers;

/// <summary>
/// Wave 4 row 4.5. The publisher half, tested from the CustomFields side because CustomFields is the
/// module that breaks when it is wrong.
///
/// <para>
/// Each <c>RaiseDeletedEvent</c> hard-codes its own entity-type key, because the catalogs that
/// register those keys — <c>Core.Application.CoreEntityTypeCatalog</c> for the foundation types,
/// <c>Identity.Application.IdentityEntityTypeCatalog</c> for the identity ones — all sit in
/// Application-layer projects, above the domain projects that raise the events, and so cannot be
/// referenced from there to share a constant. That is a real drift risk and the reason this file
/// exists: a typo like "identity.usr" would compile, publish, match zero reference rows, and leave
/// every reference to a deleted user dangling forever with nothing anywhere reporting a problem. These
/// tests turn that silent failure into a test failure.
/// </para>
/// </summary>
public class EntityDeletedEventPublisherTests
{
    private static IEntityTypeRegistry Registry()
    {
        // AddCoreApplication registers CoreEntityTypeCatalog, which owns "hrms.staff-member" and
        // "party.person". The two identity keys are NOT in it -- Identity ships its own
        // IdentityEntityTypeCatalog -- so AddIdentityApplication is required too. Without it the
        // registry would simply not know "identity.user", and the assertion below would report a
        // missing key that is in fact registered: a false failure, which is the better direction for a
        // setup mistake than the vacuous pass it would be if this test asserted the inverse.
        var services = new ServiceCollection();
        services.AddCoreApplication();
        services.AddIdentityApplication();

        using var provider = services.BuildServiceProvider();
        provider.InitializeEntityTypeCatalogs();
        return provider.GetRequiredService<IEntityTypeRegistry>();
    }

    private static EntityDeletedEvent SoleEventOf(Core.Domain.Primitives.IHasDomainEvents aggregate)
    {
        aggregate
            .DomainEvents.Should()
            .HaveCount(1, "RaiseDeletedEvent should raise exactly one event");
        return aggregate.DomainEvents.Single().Should().BeOfType<EntityDeletedEvent>().Subject;
    }

    [Fact]
    public void EveryPublishedEntityTypeKey_IsActuallyRegistered()
    {
        var registry = Registry();

        var user = new Identity.Domain.Entities.User
        {
            Id = Guid.NewGuid(),
            TenantId = Guid.NewGuid(),
        };
        var admin = new Identity.Domain.Entities.Admin
        {
            Id = Guid.NewGuid(),
            TenantId = Guid.NewGuid(),
        };
        var staff = new Hrms.Domain.Entities.StaffMember
        {
            Id = Guid.NewGuid(),
            TenantId = Guid.NewGuid(),
        };
        var person = new PartyKernel.Domain.Entities.PartyPerson
        {
            Id = Guid.NewGuid(),
            TenantId = Guid.NewGuid(),
        };
        var team = new OrganizationCore.Domain.Entities.Team
        {
            Id = Guid.NewGuid(),
            TenantId = Guid.NewGuid(),
        };
        var branch = new OrganizationCore.Domain.Entities.Branch
        {
            Id = Guid.NewGuid(),
            TenantId = Guid.NewGuid(),
        };

        user.RaiseDeletedEvent();
        admin.RaiseDeletedEvent();
        staff.RaiseDeletedEvent();
        person.RaiseDeletedEvent();
        team.RaiseDeletedEvent();
        branch.RaiseDeletedEvent();

        var publishedKeys = new Core.Domain.Primitives.IHasDomainEvents[]
        {
            user,
            admin,
            staff,
            person,
            team,
            branch,
        }
            .Select(a => SoleEventOf(a).EntityTypeKey)
            .ToList();

        publishedKeys.Should().HaveCount(6);

        foreach (var key in publishedKeys)
        {
            registry
                .Get(key)
                .Should()
                .NotBeNull(
                    $"'{key}' is published in an EntityDeletedEvent but is not a registered entity-type key, "
                        + "so the reference values pointing at that type would never be cleared"
                );
        }
    }

    [Theory]
    [InlineData("identity.user")]
    [InlineData("identity.admin")]
    [InlineData("hrms.staff-member")]
    [InlineData("party.person")]
    [InlineData("organization.team")]
    [InlineData("organization.branch")]
    public void EveryReferenceTargetWithALookupProvider_IsCoveredByAPublisher(string key)
    {
        // The inverse direction of the test above. These six are the entity types a picker can
        // actually create a reference to today (the five IEntityLookupProvider implementations, plus
        // identity.admin), so each one needs a publisher or its references dangle. Stated as a pinned
        // list rather than derived, so that adding a further lookup provider without a publisher shows
        // up here as a deliberate decision rather than passing unnoticed. organization.team and
        // organization.branch are the pair this fixed: OrganizationTeamLookupProvider and
        // OrganizationBranchLookupProvider already let a picker create references to them before
        // Team/Branch could raise EntityDeletedEvent, so a deleted team or branch left its
        // references dangling forever -- see Team.RaiseDeletedEvent / Branch.RaiseDeletedEvent.
        var publishers = new Dictionary<string, EntityDeletedEvent>
        {
            ["identity.user"] = Raise(new Identity.Domain.Entities.User { Id = Guid.NewGuid() }),
            ["identity.admin"] = Raise(new Identity.Domain.Entities.Admin { Id = Guid.NewGuid() }),
            ["hrms.staff-member"] = Raise(
                new Hrms.Domain.Entities.StaffMember { Id = Guid.NewGuid() }
            ),
            ["party.person"] = Raise(
                new PartyKernel.Domain.Entities.PartyPerson { Id = Guid.NewGuid() }
            ),
            ["organization.team"] = Raise(
                new OrganizationCore.Domain.Entities.Team { Id = Guid.NewGuid() }
            ),
            ["organization.branch"] = Raise(
                new OrganizationCore.Domain.Entities.Branch { Id = Guid.NewGuid() }
            ),
        };

        publishers.Should().ContainKey(key);
        publishers[key].EntityTypeKey.Should().Be(key);
    }

    private static EntityDeletedEvent Raise(Identity.Domain.Entities.User u)
    {
        u.RaiseDeletedEvent();
        return SoleEventOf(u);
    }

    private static EntityDeletedEvent Raise(Identity.Domain.Entities.Admin a)
    {
        a.RaiseDeletedEvent();
        return SoleEventOf(a);
    }

    private static EntityDeletedEvent Raise(Hrms.Domain.Entities.StaffMember s)
    {
        s.RaiseDeletedEvent();
        return SoleEventOf(s);
    }

    private static EntityDeletedEvent Raise(PartyKernel.Domain.Entities.PartyPerson p)
    {
        p.RaiseDeletedEvent();
        return SoleEventOf(p);
    }

    private static EntityDeletedEvent Raise(OrganizationCore.Domain.Entities.Team t)
    {
        t.RaiseDeletedEvent();
        return SoleEventOf(t);
    }

    private static EntityDeletedEvent Raise(OrganizationCore.Domain.Entities.Branch b)
    {
        b.RaiseDeletedEvent();
        return SoleEventOf(b);
    }

    [Fact]
    public void RaiseDeletedEvent_CarriesTheEntitysOwnIdAndTenant()
    {
        var id = Guid.NewGuid();
        var tenantId = Guid.NewGuid();
        var staff = new Hrms.Domain.Entities.StaffMember { Id = id, TenantId = tenantId };

        staff.RaiseDeletedEvent();
        var @event = SoleEventOf(staff);

        @event
            .EntityId.Should()
            .Be(id, "the clearing side matches on this id; anything else clears nothing");
        @event.TenantId.Should().Be(tenantId);
        @event
            .WasSoftDeleted.Should()
            .BeTrue("the ordinary delete command soft-deletes, so that is the default");
    }

    [Fact]
    public void RaiseDeletedEvent_PlatformAdminWithNoTenant_CarriesNullRatherThanSubstitutingAValue()
    {
        var admin = new Identity.Domain.Entities.Admin { Id = Guid.NewGuid(), TenantId = null };

        admin.RaiseDeletedEvent();

        SoleEventOf(admin).TenantId.Should().BeNull();
    }

    [Fact]
    public void RaiseDeletedEvent_HardDelete_RecordsThatItWasNotSoftDeleted()
    {
        var user = new Identity.Domain.Entities.User { Id = Guid.NewGuid() };

        user.RaiseDeletedEvent(wasSoftDeleted: false);

        SoleEventOf(user).WasSoftDeleted.Should().BeFalse();
    }

    [Fact]
    public void RaiseDeletedEvent_GetsSweptIntoTheOutboxByBeingADomainEventOnAnAggregate()
    {
        // Not a test of BaseDbContext, which is exercised elsewhere -- a test of the one property this
        // design depends on it for. CaptureOutboxMessages enumerates
        // ChangeTracker.Entries<Core.Domain.Primitives.IHasDomainEvents>(), so an entity that raises
        // this event must be assignable to THAT interface (there are two same-named ones in the
        // codebase) or the event would sit on the entity and never reach the outbox at all.
        var raisers = new[]
        {
            typeof(Identity.Domain.Entities.User),
            typeof(Identity.Domain.Entities.Admin),
            typeof(Hrms.Domain.Entities.StaffMember),
            typeof(PartyKernel.Domain.Entities.PartyPerson),
            typeof(OrganizationCore.Domain.Entities.Team),
            typeof(OrganizationCore.Domain.Entities.Branch),
        };

        foreach (var type in raisers)
        {
            typeof(Core.Domain.Primitives.IHasDomainEvents)
                .IsAssignableFrom(type)
                .Should()
                .BeTrue(
                    $"{type.Name} raises EntityDeletedEvent, so it must be the IHasDomainEvents that "
                        + "BaseDbContext.CaptureOutboxMessages actually scans for"
                );
        }
    }
}
