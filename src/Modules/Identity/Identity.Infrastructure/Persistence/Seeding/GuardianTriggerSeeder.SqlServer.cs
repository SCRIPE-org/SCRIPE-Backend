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
        var prefix = string.IsNullOrWhiteSpace(schema) ? "" : $"[{schema}].";

        // SQL Server triggers

        // Trigger 1: Prevent deletion of protected admins or last super admin
        await context.Database.ExecuteSqlRawAsync(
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
            ct
        );

        // Trigger 2: Prevent deletion of protected roles (super admin, default)
        await context.Database.ExecuteSqlRawAsync(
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
            ct
        );

        // Trigger 3: Prevent permission changes on locked roles (INSERT)
        await context.Database.ExecuteSqlRawAsync(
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
            ct
        );

        // Trigger 4: Prevent permission changes on locked roles (DELETE)
        await context.Database.ExecuteSqlRawAsync(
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
            ct
        );
    }
}
