using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Caching;
using Core.Application.Idempotency;
using CustomFields.Domain.Enums;

namespace CustomFields.Application.OptionSets;

/// <summary>
/// One entry in a submitted option-set version item list.
///
/// <para>
/// <c>Key</c> is the machine identity and is what a materialised <see cref="Domain.Entities.FieldOption"/>
/// copies verbatim, so it is compared case-insensitively against local keys before any binding is
/// applied -- see <see cref="OptionSetMaterialiser.FindLocalKeyCollisions"/>.
/// </para>
/// </summary>
public sealed record OptionSetItemInput(
    string Key,
    string LabelEn,
    string? LabelAr = null,
    string? Color = null,
    string? IconKey = null,
    int SortOrder = 0,
    FieldOptionStatus Status = FieldOptionStatus.Active
);

/// <summary>
/// Create a shared option set (P-4) -- the mutable parent of a version chain, not a list of options
/// in its own right. A set with no version yet is legal and inert: nothing can bind to it until a
/// version is created and published.
///
/// <para>
/// <b>There is no IsSystemManaged parameter, deliberately.</b> That flag means "not editable through
/// this API by anyone, Super Admin included", so a create request that could set it would let a
/// caller mint a set nobody can subsequently fix -- with no API path back. It is set by seed data and
/// migrations only.
/// </para>
///
/// <para>
/// <c>IsGlobal</c> is the same shape as <c>CreateFieldGroupCommand.IsGlobal</c>: an explicit override
/// forcing <c>TenantId = null</c> (platform-owned, inherited by every tenant). The handler
/// independently re-checks <c>IsSuperAdmin</c> before honouring it -- it arrives from the client and
/// is never trusted on its own.
/// </para>
/// </summary>
public sealed record CreateOptionSetCommand(
    string StableKey,
    string LabelEn,
    string? LabelAr,
    string? Description,
    bool IsGlobal = false
) : ICommand<string>, IInvalidatesCache, IRequireFeature, IIdempotentCommand
{
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
    public string RequiredFeatureName => "CustomFields.Enabled";
    public string[] CachePrefixesToInvalidate => ["CustomFields:"];
}

/// <summary>
/// Update a set's display metadata. <c>StableKey</c> and tenant scope are immutable once created --
/// same convention as <c>UpdateFieldGroupCommand</c>, and for the stronger reason that an exported
/// schema bundle names the set by its key.
/// </summary>
public sealed record UpdateOptionSetCommand(
    string Id,
    string LabelEn,
    string? LabelAr,
    string? Description,
    byte[]? RowVersion = null
) : ICommand, IInvalidatesCache, IRequireFeature, IIdempotentCommand
{
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
    public string RequiredFeatureName => "CustomFields.Enabled";
    public string[] CachePrefixesToInvalidate => ["CustomFields:"];
}

/// <summary>
/// Delete a set (soft delete), together with its versions and items.
///
/// <para>
/// <b>Refused while any field version is still bound to it, across every tenant.</b> The alternative
/// -- nulling those bindings the way <c>DeleteFieldGroupCommandHandler</c> ungroups its members --
/// is not available here: a group is decoration, whereas a binding is what a field's option rows were
/// materialised from, and silently clearing it in another tenant's field would leave that tenant with
/// options whose provenance points nowhere. So the set stays and the message says how many fields
/// have to be unbound first.
/// </para>
/// </summary>
public sealed record DeleteOptionSetCommand(string Id)
    : ICommand,
        IInvalidatesCache,
        IRequireFeature,
        IIdempotentCommand
{
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
    public string RequiredFeatureName => "CustomFields.Enabled";
    public string[] CachePrefixesToInvalidate => ["CustomFields:"];
}

/// <summary>
/// Create the next Draft version of a set, with its full item list.
///
/// <para>
/// Always Draft. Creating a version straight into Published would skip the one place the "exactly one
/// Published per set" invariant is enforced -- see <see cref="PublishOptionSetVersionCommand"/>.
/// </para>
/// </summary>
public sealed record CreateOptionSetVersionCommand(
    string OptionSetId,
    IReadOnlyList<OptionSetItemInput> Items
) : ICommand<string>, IInvalidatesCache, IRequireFeature, IIdempotentCommand
{
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
    public string RequiredFeatureName => "CustomFields.Enabled";
    public string[] CachePrefixesToInvalidate => ["CustomFields:"];
}

/// <summary>
/// Replace a DRAFT version's item list. Refused for any other status.
///
/// <para>
/// A Published version is what stored values were captured against, so editing one retroactively
/// changes what those values mean with no record that it happened -- the exact failure the version
/// chain exists to prevent. Editing a Draft is safe by definition: nothing can bind to a Draft.
/// </para>
/// </summary>
public sealed record UpdateOptionSetVersionCommand(
    string Id,
    IReadOnlyList<OptionSetItemInput> Items,
    byte[]? RowVersion = null
) : ICommand, IInvalidatesCache, IRequireFeature, IIdempotentCommand
{
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
    public string RequiredFeatureName => "CustomFields.Enabled";
    public string[] CachePrefixesToInvalidate => ["CustomFields:"];
}

/// <summary>
/// Promote a Draft version to Published, demoting whatever was Published before it.
///
/// <para>
/// <b>Publishing does NOT move fields already bound to an earlier version.</b> They stay pinned until
/// an admin explicitly rebinds them. Auto-following the newest version would reintroduce exactly the
/// retroactive-meaning-change the version chain exists to prevent, so it is not offered -- see
/// <c>OptionSetVersion</c>'s own doc comment.
/// </para>
/// </summary>
public sealed record PublishOptionSetVersionCommand(string Id)
    : ICommand,
        IInvalidatesCache,
        IRequireFeature,
        IIdempotentCommand
{
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
    public string RequiredFeatureName => "CustomFields.Enabled";
    public string[] CachePrefixesToInvalidate => ["CustomFields:"];
}
