using Core.Domain.RowLevelSecurity;

namespace Core.Infrastructure.RowLevelSecurity.Manifest;

/// <summary>
/// Concise fluent builder for assembling declarative <see cref="RlsEntityPolicySpec"/> entries
/// across bounded SCRIPE module manifests.
/// </summary>
internal sealed class RlsManifestBuilder
{
    private readonly List<RlsEntityPolicySpec> _specs = new(384);

    /// <summary>
    /// Adds a fully customized <see cref="RlsEntityPolicySpec"/> entry.
    /// </summary>
    public void Add(RlsEntityPolicySpec spec) => _specs.Add(spec);

    /// <summary>
    /// Registers entities classified as <see cref="RlsTableTier.StrictTenant"/> with a <c>TenantId</c> column.
    /// </summary>
    public void Strict(string module, params string[] entities)
    {
        foreach (var entity in entities)
        {
            _specs.Add(
                new RlsEntityPolicySpec(entity, module, RlsTableTier.StrictTenant, "TenantId")
            );
        }
    }

    /// <summary>
    /// Registers entities classified as <see cref="RlsTableTier.HybridStrict"/> with a <c>TenantId</c> column.
    /// </summary>
    public void Hybrid(string module, params string[] entities)
    {
        foreach (var entity in entities)
        {
            _specs.Add(
                new RlsEntityPolicySpec(entity, module, RlsTableTier.HybridStrict, "TenantId")
            );
        }
    }

    /// <summary>
    /// Registers sovereign identity entities classified as <see cref="RlsTableTier.HybridStrict"/>
    /// with <c>AllowSovereignHomeTenant = true</c>.
    /// </summary>
    public void HybridSovereign(string module, params string[] entities)
    {
        foreach (var entity in entities)
        {
            _specs.Add(
                new RlsEntityPolicySpec(
                    entity,
                    module,
                    RlsTableTier.HybridStrict,
                    TenantIdColumnClrName: "TenantId",
                    AllowSovereignHomeTenant: true
                )
            );
        }
    }

    /// <summary>
    /// Registers an entity classified as <see cref="RlsTableTier.HybridGlobalInheritedRead"/>.
    /// </summary>
    public void InheritedRead(string module, string entity, string? globalFlagClrName = null)
    {
        _specs.Add(
            new RlsEntityPolicySpec(
                entity,
                module,
                RlsTableTier.HybridGlobalInheritedRead,
                TenantIdColumnClrName: "TenantId",
                GlobalFlagClrName: globalFlagClrName
            )
        );
    }

    /// <summary>
    /// Registers a <see cref="RlsTableTier.ChildParentScoped"/> entity inheriting tenant isolation via parent FK hops.
    /// </summary>
    public void Child(
        string module,
        string entity,
        string parentEntity,
        string fkClrName,
        string parentKeyClrName = "Id",
        IReadOnlyList<RlsParentHopSpec>? additionalHops = null,
        RlsParentHopSpec? secondaryParent = null,
        bool allowPlatformScope = false,
        bool inheritParentGlobalRead = true,
        string? publicReadFlagClrName = null,
        int? publicReadIntValue = null,
        string? notes = null
    )
    {
        _specs.Add(
            new RlsEntityPolicySpec(
                entity,
                module,
                RlsTableTier.ChildParentScoped,
                TenantIdColumnClrName: null,
                ParentTableEntityClrName: parentEntity,
                ForeignKeyClrName: fkClrName,
                ParentKeyClrName: parentKeyClrName,
                AdditionalParentHops: additionalHops,
                SecondaryParent: secondaryParent,
                AllowPlatformScope: allowPlatformScope,
                Notes: notes,
                InheritParentGlobalRead: inheritParentGlobalRead,
                PublicReadFlagClrName: publicReadFlagClrName,
                PublicReadIntValue: publicReadIntValue
            )
        );
    }

    /// <summary>
    /// Registers entities classified as <see cref="RlsTableTier.PlatformOnly"/>.
    /// </summary>
    public void PlatformOnly(string module, params string[] entities)
    {
        foreach (var entity in entities)
        {
            _specs.Add(
                new RlsEntityPolicySpec(
                    entity,
                    module,
                    RlsTableTier.PlatformOnly,
                    TenantIdColumnClrName: null
                )
            );
        }
    }

    /// <summary>
    /// Registers entities classified as <see cref="RlsTableTier.PlatformGlobalWriteFenced"/>.
    /// </summary>
    public void PlatformGlobalWriteFenced(string module, params string[] entities)
    {
        foreach (var entity in entities)
        {
            _specs.Add(
                new RlsEntityPolicySpec(
                    entity,
                    module,
                    RlsTableTier.PlatformGlobalWriteFenced,
                    TenantIdColumnClrName: null
                )
            );
        }
    }

    /// <summary>
    /// Returns the immutable list of accumulated policy specifications.
    /// </summary>
    public IReadOnlyList<RlsEntityPolicySpec> Build() => _specs;
}
