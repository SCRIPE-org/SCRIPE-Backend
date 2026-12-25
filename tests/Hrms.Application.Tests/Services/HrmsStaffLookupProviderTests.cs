using AstraFlow.Assertions;
using Core.Application.Abstractions;
using Core.Application.Services;
using Hrms.Application.Services;
using Hrms.Domain.Entities;
using Hrms.Domain.Interfaces;
using NSubstitute;
using Xunit;

namespace Hrms.Application.Tests.Services;

/// <summary>
/// The provider's contract is narrow: read through the module's own repository (so the exact
/// authorized scope and soft-delete filter apply), project the minimum a picker needs, report which
/// tenant owns each row so the registry can apply the caller's scope, and never second-guess
/// authorization. Each of those is pinned here.
///
/// <para>
/// The tenant scope is pushed into the lookup-specific repository query before count and page; the
/// reported row TenantId is still checked centrally by the registry as defense in depth.
/// </para>
/// </summary>
public class HrmsStaffLookupProviderTests
{
    private static readonly Guid TenantId = Guid.Parse("11111111-1111-1111-1111-111111111111");

    /// <summary>
    /// The scope the registry hands down on every call.
    /// </summary>
    private static readonly EntityLookupScope Scope = EntityLookupScope.ForTenants([TenantId]);
    private const string StaffResource = "staff-members";

    private readonly IStaffMemberRepository _staff = Substitute.For<IStaffMemberRepository>();
    private readonly IRestrictedFieldsResolver _restrictedFields =
        Substitute.For<IRestrictedFieldsResolver>();
    private readonly ICurrentUser _currentUser = Substitute.For<ICurrentUser>();
    private readonly IOperationalScopeAccessResolver _scopeResolver =
        Substitute.For<IOperationalScopeAccessResolver>();

    public HrmsStaffLookupProviderTests()
    {
        _currentUser.TenantId.Returns(TenantId);
        _currentUser.IsAuthenticated.Returns(true);
        _scopeResolver
            .HasTenantWideScopeAsync(
                TenantId,
                "branches.scope-override",
                Arg.Any<CancellationToken>()
            )
            .Returns(true);
        _restrictedFields
            .GetRestrictedFieldsAsync(StaffResource, Arg.Any<CancellationToken>())
            .Returns(_ => Task.FromResult(new HashSet<string>(StringComparer.OrdinalIgnoreCase)));
    }

    private HrmsStaffLookupProvider Provider(bool systemProtectedAdmin = false)
    {
        if (!systemProtectedAdmin)
        {
            return new(_staff, _restrictedFields, _currentUser, _scopeResolver);
        }

        var admin = Substitute.For<ICurrentUser>();
        admin.IsAuthenticated.Returns(true);
        admin.IsSystemProtectedAdmin.Returns(true);
        return new(_staff, _restrictedFields, admin, _scopeResolver);
    }

    private void Restrict(params string[] fields) =>
        _restrictedFields
            .GetRestrictedFieldsAsync(StaffResource, Arg.Any<CancellationToken>())
            .Returns(_ =>
                Task.FromResult(new HashSet<string>(fields, StringComparer.OrdinalIgnoreCase))
            );

    private void Returns(params StaffMember[] items) =>
        _staff
            .GetLookupPagedAsync(
                Arg.Any<int>(),
                Arg.Any<int>(),
                Arg.Any<string?>(),
                Arg.Any<string?>(),
                Arg.Any<string?>(),
                Arg.Any<IReadOnlyList<Guid>?>(),
                Arg.Any<bool>(),
                Arg.Any<IReadOnlyList<string>?>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(((IReadOnlyList<StaffMember>)items, items.Length));

    private static StaffMember Staff(string first, string last, string? jobTitle = null) =>
        new()
        {
            Id = Guid.NewGuid(),
            FirstName = first,
            LastName = last,
            JobTitle = jobTitle,
            TenantId = TenantId,
        };

    [Theory]
    [InlineData(nameof(StaffMember.Email))]
    [InlineData(nameof(StaffMember.FirstName))]
    [InlineData(nameof(StaffMember.LastName))]
    [InlineData(nameof(StaffMember.IsActive))]
    public async Task Search_fails_closed_before_matching_or_counting_restricted_fields(
        string field
    )
    {
        Restrict(field);
        Returns(Staff("Protected", "Member"));

        var page = await Provider()
            .SearchAsync(
                new EntityLookupRequest(HrmsStaffLookupProvider.StaffMemberKey, "protected", 1, 20),
                Scope,
                default
            );

        page.Items.Should().BeEmpty();
        page.TotalCount.Should().Be(0);
        await _staff
            .DidNotReceive()
            .GetLookupPagedAsync(
                Arg.Any<int>(),
                Arg.Any<int>(),
                Arg.Any<string?>(),
                Arg.Any<string?>(),
                Arg.Any<string?>(),
                Arg.Any<IReadOnlyList<Guid>?>(),
                Arg.Any<bool>(),
                Arg.Any<IReadOnlyList<string>?>(),
                Arg.Any<CancellationToken>()
            );
    }

    [Fact]
    public async Task Search_and_resolve_omit_a_restricted_job_title()
    {
        Restrict(nameof(StaffMember.JobTitle));
        var staff = Staff("Amina", "Coach", "Head Coach");
        Returns(staff);
        _staff
            .GetLookupByIdAsync(
                staff.Id,
                Arg.Any<IReadOnlyList<Guid>?>(),
                Arg.Any<bool>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(staff);

        var page = await Provider()
            .SearchAsync(
                new EntityLookupRequest(HrmsStaffLookupProvider.StaffMemberKey, null, 1, 20),
                Scope,
                default
            );
        var resolved = await Provider()
            .ResolveAsync(HrmsStaffLookupProvider.StaffMemberKey, staff.Id, Scope, default);

        page.Items.Should().ContainSingle().Which.Item.Secondary.Should().BeNull();
        resolved!.Item.Secondary.Should().BeNull();
    }

    [Fact]
    public async Task Resolve_does_not_return_a_label_when_a_projected_name_field_is_restricted()
    {
        Restrict(nameof(StaffMember.FirstName));
        var staff = Staff("Protected", "Member");
        _staff
            .GetLookupByIdAsync(
                staff.Id,
                Arg.Any<IReadOnlyList<Guid>?>(),
                Arg.Any<bool>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(staff);

        var row = await Provider()
            .ResolveAsync(HrmsStaffLookupProvider.StaffMemberKey, staff.Id, Scope, default);

        row.Should().BeNull();
        await _staff
            .DidNotReceive()
            .GetLookupByIdAsync(
                Arg.Any<Guid>(),
                Arg.Any<IReadOnlyList<Guid>?>(),
                Arg.Any<bool>(),
                Arg.Any<CancellationToken>()
            );
    }

    [Fact]
    public void It_handles_the_registered_staff_member_key()
    {
        // A typo here would not fail the build -- it would make the registry report the whole Hrms
        // module as unavailable, which reads as an infrastructure problem rather than a typo.
        Provider().HandledKeys.Should().BeEquivalentTo([HrmsStaffLookupProvider.StaffMemberKey]);
        HrmsStaffLookupProvider.StaffMemberKey.Should().Be("hrms.staff-member");
    }

    [Fact]
    public async Task It_reads_through_the_repository_that_the_staff_list_screen_uses()
    {
        // The lookup-specific repository path preserves the module filters and applies the permission
        // scope before the count and page are produced.
        Returns(Staff("Ahmed", "Ali"));

        await Provider()
            .SearchAsync(
                new EntityLookupRequest(HrmsStaffLookupProvider.StaffMemberKey, "ahm", 2, 15),
                Scope,
                default
            );

        await _staff
            .Received(1)
            .GetLookupPagedAsync(
                2,
                15,
                "ahm",
                Arg.Any<string?>(),
                Arg.Any<string?>(),
                Arg.Is<IReadOnlyList<Guid>?>(ids => ids!.SequenceEqual(new[] { TenantId })),
                false,
                Arg.Any<IReadOnlyList<string>?>(),
                Arg.Any<CancellationToken>()
            );
    }

    [Fact]
    public async Task Search_adds_profiled_ascii_and_unicode_aliases_for_a_valid_idn_email()
    {
        Returns(Staff("Amina", "Coach"));
        const string asciiEmail = "amina@xn--bcher-kva.de";

        await Provider()
            .SearchAsync(
                new EntityLookupRequest(HrmsStaffLookupProvider.StaffMemberKey, asciiEmail, 1, 20),
                Scope,
                default
            );

        await _staff
            .Received(1)
            .GetLookupPagedAsync(
                1,
                20,
                asciiEmail,
                "FirstName",
                "asc",
                Arg.Is<IReadOnlyList<Guid>?>(ids => ids!.SequenceEqual(new[] { TenantId })),
                false,
                Arg.Is<IReadOnlyList<string>?>(aliases =>
                    aliases != null
                    && aliases.SequenceEqual(new[] { asciiEmail, "amina@bücher.de" })
                ),
                Arg.Any<CancellationToken>()
            );
    }

    [Fact]
    public async Task It_sorts_explicitly_so_paging_does_not_repeat_rows()
    {
        Returns(Staff("Ahmed", "Ali"));

        await Provider()
            .SearchAsync(
                new EntityLookupRequest(HrmsStaffLookupProvider.StaffMemberKey, null, 1, 20),
                Scope,
                default
            );

        await _staff
            .Received(1)
            .GetLookupPagedAsync(
                Arg.Any<int>(),
                Arg.Any<int>(),
                Arg.Any<string?>(),
                sortBy: Arg.Is<string?>(s => !string.IsNullOrWhiteSpace(s)),
                sortDirection: Arg.Is<string?>(s => !string.IsNullOrWhiteSpace(s)),
                tenantIds: Arg.Any<IReadOnlyList<Guid>?>(),
                includePlatformRows: Arg.Any<bool>(),
                emailSearchAliases: Arg.Any<IReadOnlyList<string>?>(),
                ct: Arg.Any<CancellationToken>()
            );
    }

    [Fact]
    public async Task It_projects_the_full_name_and_the_job_title()
    {
        Returns(Staff("Ahmed", "Ali", "Head Coach"));

        var page = await Provider()
            .SearchAsync(
                new EntityLookupRequest(HrmsStaffLookupProvider.StaffMemberKey, null, 1, 20),
                Scope,
                default
            );

        var item = page.Items.Should().ContainSingle().Subject;
        item.Item.DisplayName.Should().Be("Ahmed Ali");
        item.Item.Secondary.Should().Be("Head Coach");
    }

    [Fact]
    public async Task It_reports_the_tenant_that_owns_each_row()
    {
        // The registry's scope filter has nothing to work with unless this is reported truthfully. A
        // projection that hardcoded null would make every row invisible to every tenant caller (loudly
        // wrong); one that hardcoded the caller's own tenant would admit every row (silently wrong).
        Returns(Staff("Ahmed", "Ali"));

        var page = await Provider()
            .SearchAsync(
                new EntityLookupRequest(HrmsStaffLookupProvider.StaffMemberKey, null, 1, 20),
                Scope,
                default
            );

        page.Items.Should().ContainSingle().Which.TenantId.Should().Be(TenantId);
    }

    [Fact]
    public async Task A_platform_owned_row_is_reported_as_platform_owned_not_coerced_to_a_tenant()
    {
        // StaffMember.TenantId is nullable and the ambient filter admits nulls to EVERY tenant, so
        // these rows really do arrive here. Passing the null up unchanged is what lets the registry
        // recognise and drop them; substituting anything for it is the leak.
        var platformStaff = Staff("Platform", "Operator");
        platformStaff.TenantId = null;
        Returns(platformStaff);

        var page = await Provider()
            .SearchAsync(
                new EntityLookupRequest(HrmsStaffLookupProvider.StaffMemberKey, null, 1, 20),
                Scope,
                default
            );

        page.Items.Should().ContainSingle().Which.TenantId.Should().BeNull();
    }

    [Fact]
    public async Task Resolve_reports_the_tenant_that_owns_the_row_too()
    {
        // Asserted separately from the paged path on purpose: the by-id path is the one that gets
        // written with one fewer field, and the field it would lose here is the only tenancy signal it
        // carries.
        var staff = Staff("Ahmed", "Ali");
        staff.TenantId = null;
        _staff
            .GetLookupByIdAsync(
                staff.Id,
                Arg.Any<IReadOnlyList<Guid>?>(),
                Arg.Any<bool>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(staff);

        var row = await Provider(systemProtectedAdmin: true)
            .ResolveAsync(
                HrmsStaffLookupProvider.StaffMemberKey,
                staff.Id,
                EntityLookupScope.PlatformWide,
                default
            );

        row!.TenantId.Should().BeNull();
    }

    [Fact]
    public async Task It_does_not_project_the_email_address()
    {
        // A picker needs a disambiguator, not the contact details. Asserted rather than merely
        // documented, because adding Email to the projection is a one-word change that no compiler
        // or reviewer would flag.
        var staff = Staff("Ahmed", "Ali", "Head Coach");
        staff.Email = "ahmed.ali@example.test";
        Returns(staff);

        var page = await Provider()
            .SearchAsync(
                new EntityLookupRequest(HrmsStaffLookupProvider.StaffMemberKey, null, 1, 20),
                Scope,
                default
            );

        var item = page.Items.Should().ContainSingle().Subject;
        item.Item.DisplayName.Should().NotContain("@");
        item.Item.Secondary.Should().NotContain("@");
    }

    [Fact]
    public async Task A_row_with_no_usable_name_falls_back_to_its_id_rather_than_rendering_blank()
    {
        var staff = new StaffMember
        {
            Id = Guid.NewGuid(),
            FirstName = "",
            LastName = "  ",
        };
        Returns(staff);

        var page = await Provider()
            .SearchAsync(
                new EntityLookupRequest(HrmsStaffLookupProvider.StaffMemberKey, null, 1, 20),
                Scope,
                default
            );

        page.Items.Should().ContainSingle().Which.Item.DisplayName.Should().Be(staff.Id.ToString());
    }

    [Fact]
    public async Task An_inactive_staff_member_is_reported_as_inactive_rather_than_hardcoded_active()
    {
        // staff.IsActive is StaffMember's own `new bool IsActive`, shadowing Entity<TId>.IsActive rather
        // than inheriting it -- CreateStaffMemberCommandHandler and UpdateStaffMemberCommandHandler both
        // write it from the request DTO, and StaffMemberMaps renders the same property on the
        // staff list screen. A hardcoded true here would offer a deactivated staff member in the picker
        // as if nothing were wrong, and the picker and the screen would disagree about this one row.
        var staff = Staff("Ahmed", "Ali");
        staff.IsActive = false;
        Returns(staff);

        var page = await Provider()
            .SearchAsync(
                new EntityLookupRequest(HrmsStaffLookupProvider.StaffMemberKey, null, 1, 20),
                Scope,
                default
            );

        page.Items.Should().ContainSingle().Which.Item.IsActive.Should().BeFalse();
    }

    [Fact]
    public async Task It_declines_a_key_it_does_not_handle_without_querying()
    {
        var page = await Provider()
            .SearchAsync(new EntityLookupRequest("contacts.person", null, 1, 20), Scope, default);

        page.Items.Should().BeEmpty();
        await _staff
            .DidNotReceive()
            .GetLookupPagedAsync(
                Arg.Any<int>(),
                Arg.Any<int>(),
                Arg.Any<string?>(),
                Arg.Any<string?>(),
                Arg.Any<string?>(),
                Arg.Any<IReadOnlyList<Guid>?>(),
                Arg.Any<bool>(),
                Arg.Any<IReadOnlyList<string>?>(),
                Arg.Any<CancellationToken>()
            );
    }

    [Fact]
    public async Task It_preserves_the_repository_total_count_for_paging()
    {
        _staff
            .GetLookupPagedAsync(
                Arg.Any<int>(),
                Arg.Any<int>(),
                Arg.Any<string?>(),
                Arg.Any<string?>(),
                Arg.Any<string?>(),
                Arg.Any<IReadOnlyList<Guid>?>(),
                Arg.Any<bool>(),
                Arg.Any<IReadOnlyList<string>?>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(((IReadOnlyList<StaffMember>)[Staff("Ahmed", "Ali")], 137));

        var page = await Provider()
            .SearchAsync(
                new EntityLookupRequest(HrmsStaffLookupProvider.StaffMemberKey, null, 1, 20),
                Scope,
                default
            );

        // Reporting the page length instead would cap the picker at one page.
        page.TotalCount.Should().Be(137);
    }

    // ── ResolveAsync: the by-id path a stored reference renders through ───────────────────────

    [Fact]
    public async Task Resolve_reads_through_the_same_repository_the_paged_path_uses()
    {
        // The single-row path is where "it's only a display name" tempts someone into a bespoke
        // query. It must carry the exact registry scope, including hierarchy tenants beyond the
        // ambient tenant filter, so a valid reference remains resolvable without widening access.
        var staff = Staff("Ahmed", "Ali", "Head Coach");
        _staff
            .GetLookupByIdAsync(
                staff.Id,
                Arg.Any<IReadOnlyList<Guid>?>(),
                Arg.Any<bool>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(staff);

        var item = await Provider()
            .ResolveAsync(HrmsStaffLookupProvider.StaffMemberKey, staff.Id, Scope, default);

        await _staff
            .Received(1)
            .GetLookupByIdAsync(
                staff.Id,
                Arg.Is<IReadOnlyList<Guid>?>(ids => ids!.SequenceEqual(new[] { TenantId })),
                false,
                Arg.Any<CancellationToken>()
            );
        item.Should().NotBeNull();
        item!.Item.DisplayName.Should().Be("Ahmed Ali");
        item.Item.Secondary.Should().Be("Head Coach");
    }

    [Fact]
    public async Task Resolve_returns_null_when_the_repository_does_not_return_the_row()
    {
        // Deleted, soft-deleted, and another tenant's row are one observation from in here, because
        // the repository's own filters make them one. Fabricating a placeholder item, or reporting
        // which of the three it was, are both wrong for the same reason.
        _staff
            .GetLookupByIdAsync(
                Arg.Any<Guid>(),
                Arg.Any<IReadOnlyList<Guid>?>(),
                Arg.Any<bool>(),
                Arg.Any<CancellationToken>()
            )
            .Returns((StaffMember?)null);

        var item = await Provider()
            .ResolveAsync(HrmsStaffLookupProvider.StaffMemberKey, Guid.NewGuid(), Scope, default);

        item.Should().BeNull();
    }

    [Fact]
    public async Task Resolve_declines_a_key_it_does_not_handle_without_querying()
    {
        var item = await Provider().ResolveAsync("contacts.person", Guid.NewGuid(), Scope, default);

        item.Should().BeNull();
        await _staff
            .DidNotReceive()
            .GetLookupByIdAsync(
                Arg.Any<Guid>(),
                Arg.Any<IReadOnlyList<Guid>?>(),
                Arg.Any<bool>(),
                Arg.Any<CancellationToken>()
            );
    }

    [Fact]
    public async Task Resolve_does_not_project_the_email_address_either()
    {
        // The same assertion as the paged path's, repeated deliberately. A single-row read is exactly
        // where a projection drifts wider, because one more field always looks affordable.
        var staff = Staff("Ahmed", "Ali", "Head Coach");
        staff.Email = "ahmed.ali@example.test";
        _staff
            .GetLookupByIdAsync(
                staff.Id,
                Arg.Any<IReadOnlyList<Guid>?>(),
                Arg.Any<bool>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(staff);

        var item = await Provider()
            .ResolveAsync(HrmsStaffLookupProvider.StaffMemberKey, staff.Id, Scope, default);

        item!.Item.DisplayName.Should().NotContain("@");
        item.Item.Secondary.Should().NotContain("@");
    }
}
