using System.ComponentModel.DataAnnotations;
using CustomFields.Domain.Enums;

namespace CustomFields.Application.OptionSets;

/// <summary>
/// Create a shared option set.
///
/// <para>
/// No <c>IsSystemManaged</c> property, deliberately -- see <see cref="CreateOptionSetCommand"/>: a
/// request that could set it would let a caller mint a set nobody can subsequently edit.
/// </para>
/// </summary>
public sealed class CreateOptionSetRequest
{
    [Required]
    [MaxLength(100)]
    public string StableKey { get; set; } = null!;

    [Required]
    [MaxLength(200)]
    public string LabelEn { get; set; } = null!;

    [MaxLength(200)]
    public string? LabelAr { get; set; }

    [MaxLength(1000)]
    public string? Description { get; set; }

    /// <summary>
    /// Force platform ownership (<c>TenantId = null</c>). Re-checked against <c>IsSuperAdmin</c>
    /// server-side -- it arrives from the client and is never trusted on its own.
    /// </summary>
    public bool IsGlobal { get; set; }
}

/// <summary>Update a set's display metadata. StableKey and tenant scope are immutable.</summary>
/// <summary>
/// Represents the UpdateOptionSetRequest type.
/// </summary>
public sealed class UpdateOptionSetRequest
{
    [Required]
    [MaxLength(200)]
    public string LabelEn { get; set; } = null!;

    [MaxLength(200)]
    public string? LabelAr { get; set; }

    [MaxLength(1000)]
    public string? Description { get; set; }

    /// <summary>Optimistic concurrency token.</summary>
    public byte[]? RowVersion { get; set; }
}

/// <summary>One item in a submitted version item list.</summary>
/// <summary>
/// Represents the OptionSetItemRequest type.
/// </summary>
public sealed class OptionSetItemRequest
{
    [Required]
    [MaxLength(100)]
    public string Key { get; set; } = null!;

    [Required]
    [MaxLength(200)]
    public string LabelEn { get; set; } = null!;

    [MaxLength(200)]
    public string? LabelAr { get; set; }

    [MaxLength(50)]
    public string? Color { get; set; }

    [MaxLength(100)]
    public string? IconKey { get; set; }

    public int SortOrder { get; set; }

    public FieldOptionStatus Status { get; set; } = FieldOptionStatus.Active;
}

/// <summary>A full item list, for creating a draft version or replacing a draft's contents.</summary>
/// <summary>
/// Represents the OptionSetVersionItemsRequest type.
/// </summary>
public sealed class OptionSetVersionItemsRequest
{
    [Required]
    public List<OptionSetItemRequest> Items { get; set; } = [];
}

/// <summary>Which published option-set version a field version should follow.</summary>
/// <summary>
/// Represents the BindOptionSetRequest type.
/// </summary>
public sealed class BindOptionSetRequest
{
    [Required]
    public string OptionSetVersionId { get; set; } = null!;
}
