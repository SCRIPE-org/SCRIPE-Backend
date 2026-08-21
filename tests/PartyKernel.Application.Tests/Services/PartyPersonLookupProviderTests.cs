using Core.Application.Abstractions;
using FluentAssertions;
using NSubstitute;
using PartyKernel.Application.Services;
using PartyKernel.Domain.Entities;
using PartyKernel.Domain.Interfaces;
using Xunit;

namespace PartyKernel.Application.Tests.Services;

/// <summary>
/// Same narrow contract as the Hrms provider, plus one property specific to people: the projection
/// must not leak <c>DateOfBirth</c> or <c>IsMinor</c> into a dropdown that only requires
/// <c>party-people.view</c>.
/// </summary>
public class PartyPersonLookupProviderTests
{
    private readonly IPartyPersonRepository _people = Substitute.For<IPartyPersonRepository>();

    private PartyPersonLookupProvider Provider() => new(_people);

    private void Returns(params PartyPerson[] items) =>
        _people.GetPagedAsync(Arg.Any<int>(), Arg.Any<int>(), Arg.Any<string?>(), Arg.Any<CancellationToken>())
            .Returns(((IReadOnlyList<PartyPerson>)items, items.Length));

    private static PartyPerson Person(string first, string last) =>
        new() { Id = Guid.NewGuid(), PartyId = Guid.NewGuid(), FirstName = first, LastName = last };

    [Fact]
    public void It_handles_the_registered_party_person_key()
    {
        Provider().HandledKeys.Should().BeEquivalentTo([PartyPersonLookupProvider.PartyPersonKey]);
        PartyPersonLookupProvider.PartyPersonKey.Should().Be("party.person");
    }

    [Fact]
    public async Task It_reads_through_the_repository_that_the_people_list_screen_uses()
    {
        Returns(Person("Sara", "Hassan"));

        await Provider().SearchAsync(
            new EntityLookupRequest(PartyPersonLookupProvider.PartyPersonKey, "sar", 2, 15), default);

        await _people.Received(1).GetPagedAsync(2, 15, "sar", Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task It_projects_the_full_name_and_no_secondary_line()
    {
        Returns(Person("Sara", "Hassan"));

        var page = await Provider().SearchAsync(
            new EntityLookupRequest(PartyPersonLookupProvider.PartyPersonKey, null, 1, 20), default);

        var item = page.Items.Should().ContainSingle().Subject;
        item.DisplayName.Should().Be("Sara Hassan");
        item.Secondary.Should().BeNull();
    }

    [Fact]
    public async Task It_leaks_neither_date_of_birth_nor_minor_status()
    {
        // Whether a person is a minor is a protected attribute, and a date of birth is PII the
        // picker does not need in order to work. Asserted, not merely documented: putting either in
        // Secondary would be a one-word change that makes both readable to anyone holding
        // party-people.view.
        var person = Person("Sara", "Hassan");
        person.DateOfBirth = new DateTime(2014, 3, 7, 0, 0, 0, DateTimeKind.Utc);
        person.IsMinor = true;
        Returns(person);

        var page = await Provider().SearchAsync(
            new EntityLookupRequest(PartyPersonLookupProvider.PartyPersonKey, null, 1, 20), default);

        var item = page.Items.Should().ContainSingle().Subject;
        item.Secondary.Should().BeNull();
        item.DisplayName.Should().Be("Sara Hassan");
        item.DisplayName.Should().NotContain("2014");
    }

    [Fact]
    public async Task A_row_with_no_usable_name_falls_back_to_its_id_rather_than_rendering_blank()
    {
        var person = new PartyPerson { Id = Guid.NewGuid(), PartyId = Guid.NewGuid(), FirstName = "", LastName = " " };
        Returns(person);

        var page = await Provider().SearchAsync(
            new EntityLookupRequest(PartyPersonLookupProvider.PartyPersonKey, null, 1, 20), default);

        page.Items.Should().ContainSingle().Which.DisplayName.Should().Be(person.Id.ToString());
    }

    [Fact]
    public async Task It_declines_a_key_it_does_not_handle_without_querying()
    {
        var page = await Provider().SearchAsync(
            new EntityLookupRequest("hrms.staff-member", null, 1, 20), default);

        page.Items.Should().BeEmpty();
        await _people.DidNotReceive().GetPagedAsync(
            Arg.Any<int>(), Arg.Any<int>(), Arg.Any<string?>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task It_preserves_the_repository_total_count_for_paging()
    {
        _people.GetPagedAsync(Arg.Any<int>(), Arg.Any<int>(), Arg.Any<string?>(), Arg.Any<CancellationToken>())
            .Returns(((IReadOnlyList<PartyPerson>)[Person("Sara", "Hassan")], 412));

        var page = await Provider().SearchAsync(
            new EntityLookupRequest(PartyPersonLookupProvider.PartyPersonKey, null, 1, 20), default);

        page.TotalCount.Should().Be(412);
    }

    // ── ResolveAsync: the by-id path a stored reference renders through ───────────────────────

    [Fact]
    public async Task Resolve_reads_through_the_same_repository_the_paged_path_uses()
    {
        var person = Person("Sara", "Nabil");
        _people.GetByIdAsync(person.Id, Arg.Any<CancellationToken>()).Returns(person);

        var item = await Provider().ResolveAsync(
            PartyPersonLookupProvider.PartyPersonKey, person.Id, default);

        await _people.Received(1).GetByIdAsync(person.Id, Arg.Any<CancellationToken>());
        item.Should().NotBeNull();
        item!.DisplayName.Should().Be("Sara Nabil");
    }

    [Fact]
    public async Task Resolve_returns_null_when_the_repository_does_not_return_the_row()
    {
        _people.GetByIdAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>()).Returns((PartyPerson?)null);

        var item = await Provider().ResolveAsync(
            PartyPersonLookupProvider.PartyPersonKey, Guid.NewGuid(), default);

        item.Should().BeNull();
    }

    [Fact]
    public async Task Resolve_still_carries_no_secondary_line()
    {
        // The no-PII-in-the-secondary decision applies to the by-id path unchanged, and matters more
        // here: a single-row read is where DateOfBirth gets added "just to disambiguate", which would
        // publish a date of birth -- and implicitly whether the person is a minor -- to every holder
        // of party-people.view.
        var person = Person("Sara", "Nabil");
        _people.GetByIdAsync(person.Id, Arg.Any<CancellationToken>()).Returns(person);

        var item = await Provider().ResolveAsync(
            PartyPersonLookupProvider.PartyPersonKey, person.Id, default);

        item!.Secondary.Should().BeNull();
    }

    [Fact]
    public async Task Resolve_declines_a_key_it_does_not_handle_without_querying()
    {
        var item = await Provider().ResolveAsync("hrms.staff-member", Guid.NewGuid(), default);

        item.Should().BeNull();
        await _people.DidNotReceive().GetByIdAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>());
    }
}
