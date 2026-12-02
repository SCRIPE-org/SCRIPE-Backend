namespace Identity.Application.DTOs.Account;

/// <summary>
/// Effective permission item with provenance trace ("Why do I have access?").
/// </summary>
/// <param name="Code">Canonical permission code string.</param>
/// <param name="Module">Owning module identifier.</param>
/// <param name="Resource">Target domain resource name.</param>
/// <param name="Action">Permitted operation action.</param>
/// <param name="GrantedByRole">Name of the role or override granting the permission.</param>
/// <param name="ScopeBadge">Scope classification badge (e.g., Sovereign, Tenant).</param>
/// <param name="ProvenanceChain">Human-readable inheritance trace explaining the grant.</param>
public sealed record AccountEffectivePermissionDto(
    string Code,
    string Module,
    string Resource,
    string Action,
    string GrantedByRole,
    string ScopeBadge,
    string ProvenanceChain
);
