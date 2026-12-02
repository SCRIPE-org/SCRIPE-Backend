// EF1002: only schema identifiers are interpolated; they are validated by SqlIdentifier.Require (DDL identifiers cannot be parameterized).
#pragma warning disable EF1002
using Core.Infrastructure.Database;
using Microsoft.EntityFrameworkCore;

namespace Identity.Infrastructure.Persistence.Seeding;

/// <summary>
/// SQL Server trigger provisioning for guardian protection on roles and administrator assignments.
/// </summary>
public static partial class GuardianTriggerSeeder
{
    private static async Task EnsureSqlServerAsync(IdentityDbContext context, CancellationToken ct)
    {
        var schema = SqlIdentifier.RequireOptional(
            context.Model.FindEntityType(typeof(Identity.Domain.Entities.Admin))?.GetSchema()
        );
        foreach (var sql in GetSqlServerTriggerStatements(schema))
        {
            await context.Database.ExecuteSqlRawAsync(sql, ct);
        }
    }

    /// <summary>
    /// Builds idempotent T-SQL guardian trigger statements for the given SQL Server schema.
    /// </summary>
    /// <param name="schema">The target SQL Server schema name.</param>
    /// <returns>An ordered list of idempotent trigger DDL statements.</returns>
    public static IReadOnlyList<string> GetSqlServerTriggerStatements(string? schema = "identity")
    {
        var validSchema = SqlIdentifier.RequireOptional(schema);
        var prefix = string.IsNullOrWhiteSpace(validSchema) ? "" : $"[{validSchema}].";

        return
        [
            $@"
CREATE OR ALTER TRIGGER {prefix}TR_GUARDIAN_ADMIN_DELETE
ON {prefix}Admins
AFTER DELETE
AS
BEGIN
    SET NOCOUNT ON;
    IF EXISTS (SELECT 1 FROM deleted WHERE IsProtected = 1)
    BEGIN
        RAISERROR('GUARDIAN_ERROR: Cannot delete protected super admin', 16, 1);
        ROLLBACK TRANSACTION;
        RETURN;
    END;
    
    IF EXISTS (SELECT 1 FROM deleted WHERE IsLastSuperAdminInTenant = 1)
    BEGIN
        RAISERROR('GUARDIAN_ERROR: Cannot delete the last super admin in tenant', 16, 1);
        ROLLBACK TRANSACTION;
        RETURN;
    END;
END;",
            $@"
CREATE OR ALTER TRIGGER {prefix}TR_GUARDIAN_ROLE_DELETE
ON {prefix}Roles
AFTER DELETE
AS
BEGIN
    SET NOCOUNT ON;
    IF EXISTS (SELECT 1 FROM deleted WHERE IsDeletable = 0)
    BEGIN
        RAISERROR('GUARDIAN_ERROR: This role is marked as non-deletable', 16, 1);
        ROLLBACK TRANSACTION;
        RETURN;
    END;
    
    IF EXISTS (SELECT 1 FROM deleted WHERE IsTenantSuperAdmin = 1)
    BEGIN
        RAISERROR('GUARDIAN_ERROR: Cannot delete tenant super admin role', 16, 1);
        ROLLBACK TRANSACTION;
        RETURN;
    END;
    
    IF EXISTS (SELECT 1 FROM deleted WHERE IsDefaultRole = 1)
    BEGIN
        RAISERROR('GUARDIAN_ERROR: Cannot delete default role', 16, 1);
        ROLLBACK TRANSACTION;
        RETURN;
    END;
END;",
            $@"
CREATE OR ALTER TRIGGER {prefix}TR_GUARDIAN_ROLEPERM_INSERT
ON {prefix}RolePermissions
AFTER INSERT
AS
BEGIN
    SET NOCOUNT ON;
    IF EXISTS (
        SELECT 1 
        FROM inserted i
        JOIN {prefix}Roles r ON i.RoleId = r.Id
        WHERE r.IsPermissionLocked = 1
    )
    BEGIN
        RAISERROR('GUARDIAN_ERROR: Cannot add permissions to locked role', 16, 1);
        ROLLBACK TRANSACTION;
        RETURN;
    END;
END;",
            $@"
CREATE OR ALTER TRIGGER {prefix}TR_GUARDIAN_ROLEPERM_DELETE
ON {prefix}RolePermissions
AFTER DELETE
AS
BEGIN
    SET NOCOUNT ON;
    IF EXISTS (
        SELECT 1 
        FROM deleted d
        JOIN {prefix}Roles r ON d.RoleId = r.Id
        WHERE r.IsPermissionLocked = 1
    )
    BEGIN
        RAISERROR('GUARDIAN_ERROR: Cannot remove permissions from locked role', 16, 1);
        ROLLBACK TRANSACTION;
        RETURN;
    END;
END;",
            $@"
CREATE OR ALTER TRIGGER {prefix}TR_GUARDIAN_TENANT_DELETE
ON {prefix}Tenants
AFTER DELETE
AS
BEGIN
    SET NOCOUNT ON;
    IF EXISTS (SELECT 1 FROM deleted WHERE Kind = N'Internal')
    BEGIN
        RAISERROR('GUARDIAN_ERROR: Cannot delete internal tenant', 16, 1);
        ROLLBACK TRANSACTION;
        RETURN;
    END;
END;",
            $@"
CREATE OR ALTER TRIGGER {prefix}TR_GUARDIAN_TENANT_UPDATE
ON {prefix}Tenants
AFTER UPDATE
AS
BEGIN
    SET NOCOUNT ON;
    IF EXISTS (SELECT 1 FROM inserted i INNER JOIN deleted d ON i.Id = d.Id WHERE d.Kind = N'Internal' AND i.IsDeleted = 1 AND d.IsDeleted = 0)
    BEGIN
        RAISERROR('GUARDIAN_ERROR: Cannot soft-delete internal tenant', 16, 1);
        ROLLBACK TRANSACTION;
        RETURN;
    END;
    IF EXISTS (SELECT 1 FROM inserted i INNER JOIN deleted d ON i.Id = d.Id WHERE d.Kind = N'Internal' AND i.IsActive = 0 AND d.IsActive = 1)
    BEGIN
        RAISERROR('GUARDIAN_ERROR: Cannot deactivate internal tenant', 16, 1);
        ROLLBACK TRANSACTION;
        RETURN;
    END;
    IF EXISTS (SELECT 1 FROM inserted i INNER JOIN deleted d ON i.Id = d.Id WHERE d.Kind = N'Internal' AND i.IsSuspended = 1 AND d.IsSuspended = 0)
    BEGIN
        RAISERROR('GUARDIAN_ERROR: Cannot suspend internal tenant', 16, 1);
        ROLLBACK TRANSACTION;
        RETURN;
    END;
    IF EXISTS (SELECT 1 FROM inserted i INNER JOIN deleted d ON i.Id = d.Id WHERE d.Kind = N'Internal' AND i.Kind <> d.Kind)
    BEGIN
        RAISERROR('GUARDIAN_ERROR: Cannot change Kind on internal tenant', 16, 1);
        ROLLBACK TRANSACTION;
        RETURN;
    END;
    IF EXISTS (SELECT 1 FROM inserted i INNER JOIN deleted d ON i.Id = d.Id WHERE d.Kind = N'Internal' AND i.Code <> d.Code)
    BEGIN
        RAISERROR('GUARDIAN_ERROR: Cannot change Code on internal tenant', 16, 1);
        ROLLBACK TRANSACTION;
        RETURN;
    END;
    IF EXISTS (
        SELECT 1
        FROM inserted i
        INNER JOIN deleted d ON i.Id = d.Id
        WHERE d.Kind = N'Internal'
          AND (
              i.ParentTenantId <> d.ParentTenantId
              OR (i.ParentTenantId IS NULL AND d.ParentTenantId IS NOT NULL)
              OR (i.ParentTenantId IS NOT NULL AND d.ParentTenantId IS NULL)
          )
    )
    BEGIN
        RAISERROR('GUARDIAN_ERROR: Cannot change ParentTenantId on internal tenant', 16, 1);
        ROLLBACK TRANSACTION;
        RETURN;
    END;
END;",
        ];
    }
}
