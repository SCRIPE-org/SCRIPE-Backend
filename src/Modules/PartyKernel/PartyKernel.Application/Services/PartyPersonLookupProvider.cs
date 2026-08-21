using Core.Application.Abstractions;
using Core.Application.Common;
using PartyKernel.Domain.Interfaces;

namespace PartyKernel.Application.Services;

/// <summary>
/// Makes PartyKernel people selectable from another module's picker.
///
/// Reads through <see cref="IPartyPersonRepository.GetPagedAsync"/> — the identical call
/// <c>GetPartyPeopleQueryHandler</c> makes for the people list screen, so the picker and the screen
/// agree on which rows exist. Nothing here reaches around the repository, and nothing here checks
/// permissions — <see cref="IEntityLookupRegistry"/> has already required <c>party-people.view</c>
/// before dispatching.
///
/// <para>
/// This projection carries no secondary line, on purpose. The fields that would disambiguate two
/// people of the same name are <c>DateOfBirth</c> and <c>IsMinor</c>, and neither belongs in a
/// dropdown: a date of birth is PII the picker does not need in order to work, and whether a person
/// is a minor is a protected attribute that would then be readable by anyone holding nothing more
/// than <c>party-people.view</c>. Two identically-named people therefore render identically here.
/// That is the correct trade: the caller resolves the ambiguity on the person's own screen, where
/// the fields are gated properly.
/// </para>
/// </summary>
public sealed class PartyPersonLookupProvider(IPartyPersonRepository people) : IEntityLookupProvider
{
    public const string PartyPersonKey = "party.person";

    public IReadOnlyList<string> HandledKeys { get; } = [PartyPersonKey];

    public async Task<PagedResult<EntityLookupItem>> SearchAsync(
        EntityLookupRequest request, CancellationToken ct)
    {
        if (!string.Equals(request.EntityTypeKey, PartyPersonKey, StringComparison.OrdinalIgnoreCase))
        {
            // Unreachable through the registry, which resolves by HandledKeys. Guarded so a future
            // second key added to HandledKeys without a branch here fails closed.
            return PagedResult<EntityLookupItem>.Empty(request.Page, request.PageSize);
        }

        var (items, totalCount) = await people.GetPagedAsync(
            request.Page, request.PageSize, request.Search, ct);

        var projected = items
            .Select(p => new EntityLookupItem(
                p.Id,
                BuildDisplayName(p.FirstName, p.LastName, p.Id),
                Secondary: null,
                // No active/inactive flag on PartyPerson, and soft-deleted rows are already excluded
                // by the repository, so every row that reaches here is selectable.
                IsActive: true))
            .ToList();

        return new PagedResult<EntityLookupItem>(projected, totalCount, request.Page, request.PageSize);
    }

    /// <summary>
    /// The by-id companion to <see cref="SearchAsync"/> -- see <c>HrmsStaffLookupProvider.ResolveAsync</c>
    /// for the shared reasoning: same repository, same filters, same projection, so a row the picker
    /// declines to offer cannot be named through a reference instead.
    ///
    /// <para>
    /// The no-secondary-line decision this class documents above applies here unchanged, and matters
    /// MORE on this path than on the paged one. A single-row read is exactly where someone would be
    /// tempted to add DateOfBirth "just to disambiguate" -- which would publish a date of birth, and
    /// implicitly whether the person is a minor, to every holder of <c>party-people.view</c>.
    /// </para>
    /// </summary>
    public async Task<EntityLookupItem?> ResolveAsync(
        string entityTypeKey, Guid entityId, CancellationToken ct)
    {
        if (!string.Equals(entityTypeKey, PartyPersonKey, StringComparison.OrdinalIgnoreCase))
        {
            return null;
        }

        var person = await people.GetByIdAsync(entityId, ct);

        return person is null
            ? null
            : new EntityLookupItem(
                person.Id,
                BuildDisplayName(person.FirstName, person.LastName, person.Id),
                Secondary: null,
                IsActive: true);
    }

    /// <summary>
    /// Never returns blank — see <c>HrmsStaffLookupProvider</c> for why a row with no usable name
    /// falls back to its id instead of rendering as a gap.
    /// </summary>
    private static string BuildDisplayName(string? first, string? last, Guid id)
    {
        var name = $"{first} {last}".Trim();
        return name.Length > 0 ? name : id.ToString();
    }
}
