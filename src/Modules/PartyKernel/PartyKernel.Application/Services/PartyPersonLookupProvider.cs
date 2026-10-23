using Core.Application.Abstractions;
using Core.Application.Common;
using PartyKernel.Domain.Entities;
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
/// THE SCOPE IS RECEIVED BUT CANNOT BE PUSHED DOWN, exactly as in <c>HrmsStaffLookupProvider</c>:
/// <see cref="IPartyPersonRepository.GetPagedAsync"/> takes page, size and search and nothing about
/// tenancy, because the people list screen leaves that to the ambient EF filter. So this provider
/// reports each row's <c>TenantId</c> and the registry drops what the caller's scope forbids. That
/// matters concretely here — <c>PartyPerson.TenantId</c> is nullable, so a platform-owned person row
/// is admitted to every tenant's DbSet by the ambient filter, and the registry's check is the only
/// thing standing between that row and a tenant admin's dropdown.
/// </para>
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
    private const string UnnamedPerson = "Unnamed person";

    public IReadOnlyList<string> HandledKeys { get; } = [PartyPersonKey];

    public async Task<PagedResult<EntityLookupRow>> SearchAsync(
        EntityLookupRequest request, EntityLookupScope scope, CancellationToken ct)
    {
        if (!string.Equals(request.EntityTypeKey, PartyPersonKey, StringComparison.OrdinalIgnoreCase))
        {
            // Unreachable through the registry, which resolves by HandledKeys. Guarded so a future
            // second key added to HandledKeys without a branch here fails closed.
            return PagedResult<EntityLookupRow>.Empty(request.Page, request.PageSize);
        }

        var (items, totalCount) = await people.GetPagedAsync(
            request.Page, request.PageSize, request.Search, ct);

        var projected = items.Select(Project).ToList();

        return new PagedResult<EntityLookupRow>(projected, totalCount, request.Page, request.PageSize);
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
    public async Task<EntityLookupRow?> ResolveAsync(
        string entityTypeKey, Guid entityId, EntityLookupScope scope, CancellationToken ct)
    {
        if (!string.Equals(entityTypeKey, PartyPersonKey, StringComparison.OrdinalIgnoreCase))
        {
            return null;
        }

        var person = await people.GetByIdAsync(entityId, ct);

        // A platform-owned person DOES come back from here -- the ambient filter admits
        // TenantId == null to every tenant. The registry collapses it into the same null-shaped
        // NotFound a deleted row produces, so this path cannot become the quieter way to name a record
        // the picker would not have offered.
        return person is null ? null : Project(person);
    }

    /// <summary>
    /// One projection, shared by both paths, carrying the row's own <c>TenantId</c> so the registry can
    /// apply the caller's scope. The no-secondary-line decision this class documents above lives here
    /// once for the same reason: a second inline projection on the by-id path would be free to drift.
    /// </summary>
    private static EntityLookupRow Project(PartyPerson person) => new(
        new EntityLookupItem(
            person.Id,
            !string.IsNullOrWhiteSpace(person.FullName)
                ? person.FullName
                : BuildDisplayName(person.FirstName, person.LastName),
            Secondary: null,
            // person.IsActive -- inherited unchanged from Entity&lt;TId&gt; (PartyPerson does not shadow
            // it the way StaffMember does), so it defaults true and is reported rather than hardcoded:
            // hardcoding would keep lying the day a PartyKernel command starts writing to this column,
            // where reading it costs nothing today and stays correct after.
            IsActive: person.IsActive),
        person.TenantId);

    /// <summary>
    /// Never returns a blank label or an internal identifier. The lookup wire contract encrypts
    /// the row id separately; repeating the raw GUID in a display label would bypass that boundary.
    /// </summary>
    private static string BuildDisplayName(string? first, string? last)
    {
        var name = $"{first} {last}".Trim();
        return name.Length > 0 ? name : UnnamedPerson;
    }
}
