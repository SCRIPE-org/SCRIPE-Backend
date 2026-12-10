namespace Core.Infrastructure.RowLevelSecurity.Provisioning.Providers.SqlServer;

/// <summary>
/// Classifies the DML operation targeted by a SQL Server RLS predicate TVF.
/// </summary>
internal enum SqlServerPredicateOp
{
    Read,
    Insert,
    UpdateDelete,
}
