using Core.Application.Abstractions;
using FluentAssertions;
using Hrms.Application.Services;
using Hrms.Domain.Entities;
using Hrms.Domain.Interfaces;
using NSubstitute;
using Xunit;

namespace Hrms.Application.Tests.Services;

/// <summary>
/// The provider's contract is narrow: read through the module's own repository (so the ambient
/// tenant filter and soft-delete filter apply), project the minimum a picker needs, and never
/// second-guess authorization. Each of those is pinned here.
/// </summary>
public class HrmsStaffLookupProviderTests
{
    private readonly IStaffMemberRepository _staff = Substitute.For<IStaffMemberRepository>();

    private HrmsStaffLookupProvider Provider() => new(_staff);

    private void Returns(params StaffMember[] items) =>
        _staff.GetPagedAsync(
                Arg.Any<int>(), Arg.Any<int>(), Arg.Any<string?>(),
                Arg.Any<string?>(), Arg.Any<string?>(), Arg.Any<CancellationToken>())
            .Returns(((IReadOnlyList<StaffMember>)items, items.Length));

    private static StaffMember Staff(string first, string last, string? jobTitle = null) =>
        new() { Id = Guid.NewGuid(), FirstName = first, LastName = last, JobTitle = jobTitle };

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
        // The point of routing through GetPagedAsync rather than a bespoke query is that the picker
        // and the list screen hit the same tenant-filtered, soft-delete-filtered DbSet. If this ever
        // becomes a raw query or an IgnoreQueryFilters read, the picker silently becomes broader than
        // the screen it mirrors.
        Returns(Staff("Ahmed", "Ali"));

        await Provider().SearchAsync(
            new EntityLookupRequest(HrmsStaffLookupProvider.StaffMemberKey, "ahm", 2, 15), default);

        await _staff.Received(1).GetPagedAsync(2, 15, "ahm", Arg.Any<string?>(), Arg.Any<string?>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task It_sorts_explicitly_so_paging_does_not_repeat_rows()
    {
        Returns(Staff("Ahmed", "Ali"));

        await Provider().SearchAsync(
            new EntityLookupRequest(HrmsStaffLookupProvider.StaffMemberKey, null, 1, 20), default);

        await _staff.Received(1).GetPagedAsync(
            Arg.Any<int>(), Arg.Any<int>(), Arg.Any<string?>(),
            sortBy: Arg.Is<string?>(s => !string.IsNullOrWhiteSpace(s)),
            sortDirection: Arg.Is<string?>(s => !string.IsNullOrWhiteSpace(s)),
            ct: Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task It_projects_the_full_name_and_the_job_title()
    {
        Returns(Staff("Ahmed", "Ali", "Head Coach"));

        var page = await Provider().SearchAsync(
            new EntityLookupRequest(HrmsStaffLookupProvider.StaffMemberKey, null, 1, 20), default);

        var item = page.Items.Should().ContainSingle().Subject;
        item.DisplayName.Should().Be("Ahmed Ali");
        item.Secondary.Should().Be("Head Coach");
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

        var page = await Provider().SearchAsync(
            new EntityLookupRequest(HrmsStaffLookupProvider.StaffMemberKey, null, 1, 20), default);

        var item = page.Items.Should().ContainSingle().Subject;
        item.DisplayName.Should().NotContain("@");
        item.Secondary.Should().NotContain("@");
    }

    [Fact]
    public async Task A_row_with_no_usable_name_falls_back_to_its_id_rather_than_rendering_blank()
    {
        var staff = new StaffMember { Id = Guid.NewGuid(), FirstName = "", LastName = "  " };
        Returns(staff);

        var page = await Provider().SearchAsync(
            new EntityLookupRequest(HrmsStaffLookupProvider.StaffMemberKey, null, 1, 20), default);

        page.Items.Should().ContainSingle().Which.DisplayName.Should().Be(staff.Id.ToString());
    }

    [Fact]
    public async Task It_declines_a_key_it_does_not_handle_without_querying()
    {
        var page = await Provider().SearchAsync(
            new EntityLookupRequest("party.person", null, 1, 20), default);

        page.Items.Should().BeEmpty();
        await _staff.DidNotReceive().GetPagedAsync(
            Arg.Any<int>(), Arg.Any<int>(), Arg.Any<string?>(),
            Arg.Any<string?>(), Arg.Any<string?>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task It_preserves_the_repository_total_count_for_paging()
    {
        _staff.GetPagedAsync(
                Arg.Any<int>(), Arg.Any<int>(), Arg.Any<string?>(),
                Arg.Any<string?>(), Arg.Any<string?>(), Arg.Any<CancellationToken>())
            .Returns(((IReadOnlyList<StaffMember>)[Staff("Ahmed", "Ali")], 137));

        var page = await Provider().SearchAsync(
            new EntityLookupRequest(HrmsStaffLookupProvider.StaffMemberKey, null, 1, 20), default);

        // Reporting the page length instead would cap the picker at one page.
        page.TotalCount.Should().Be(137);
    }
}
