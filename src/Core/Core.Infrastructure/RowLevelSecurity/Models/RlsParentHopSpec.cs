using Core.Domain.RowLevelSecurity;

namespace Core.Infrastructure.RowLevelSecurity;

/// <summary>
/// Describes a single parent foreign-key hop used by <see cref="RlsTableTier.ChildParentScoped"/>
/// tables whose tenant ownership is inherited through a parent entity.
/// </summary>
/// <param name="ParentEntityClrName">Simple CLR name of the parent entity in the same DbContext model.</param>
/// <param name="ForeignKeyClrName">CLR property name of the foreign key on the child entity.</param>
/// <param name="ParentKeyClrName">CLR property name of the referenced key on the parent entity (usually <c>Id</c>).</param>
public sealed record RlsParentHopSpec(
    string ParentEntityClrName,
    string ForeignKeyClrName,
    string ParentKeyClrName = "Id"
);
