// FILE-EXCEPTION: file length
// EF1002: only schema identifiers are interpolated; they are validated by SqlIdentifier.Require (DDL identifiers cannot be parameterized).
#pragma warning disable EF1002
using Core.Infrastructure.Database;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Identity.Infrastructure.Persistence.Seeding;

/// <summary>
/// Ensures guardian triggers exist conditionally based on the database provider.
/// </summary>
public static class GuardianTriggerSeeder
{
    public static async Task EnsureAsync(
        IdentityDbContext context,
        ILogger logger,
        CancellationToken ct
    )
    {
        logger.LogDebug("Ensuring guardian triggers exist...");

        if (context.Database.IsOracle())
        {
            await EnsureOracleAsync(context, logger, ct);
        }
        else if (context.Database.IsSqlServer())
        {
            await EnsureSqlServerAsync(context, ct);
        }
        else if (context.Database.ProviderName?.Contains("Npgsql") == true)
        {
            await EnsurePostgreSqlAsync(context, ct);
        }
        else if (context.Database.ProviderName?.Contains("Sqlite") == true)
        {
            await EnsureSqliteAsync(context, ct);
        }
        else if (
            context.Database.ProviderName?.Contains("MySql") == true
            || context.Database.ProviderName?.Contains("Pomelo") == true
        )
        {
            await EnsureMySqlAsync(context, ct);
        }
        else
        {
            logger.LogWarning(
                "Guardian triggers are not implemented for provider {Provider}",
                context.Database.ProviderName
            );
        }

        logger.LogDebug("Guardian triggers ensured successfully");
    }

    private static async Task EnsurePostgreSqlAsync(IdentityDbContext context, CancellationToken ct)
    {
        var schema = SqlIdentifier.Require(
            context.Model.FindEntityType(typeof(Identity.Domain.Entities.Admin))?.GetSchema()
                ?? "identity"
        );
        var tablePrefix = string.IsNullOrWhiteSpace(schema) ? "" : $"\"{schema}\".";
        var funcPrefix = string.IsNullOrWhiteSpace(schema) ? "" : $"\"{schema}\".";

        // PostgreSQL triggers (PostgreSQL uses snake_case table and column names)
        await context.Database.ExecuteSqlRawAsync(
            $@"
CREATE OR REPLACE FUNCTION {funcPrefix}tr_guardian_admin_delete_fn() RETURNS trigger AS $$
BEGIN
    IF OLD.is_protected = true THEN
        RAISE EXCEPTION 'GUARDIAN_ERROR: Cannot delete protected super admin';
    END IF;
    IF OLD.is_last_super_admin_in_tenant = true THEN
        RAISE EXCEPTION 'GUARDIAN_ERROR: Cannot delete the last super admin in tenant';
    END IF;
    RETURN OLD;
END;
$$ LANGUAGE plpgsql;

DROP TRIGGER IF EXISTS tr_guardian_admin_delete ON {tablePrefix}admins;
CREATE TRIGGER tr_guardian_admin_delete
BEFORE DELETE ON {tablePrefix}admins
FOR EACH ROW EXECUTE FUNCTION {funcPrefix}tr_guardian_admin_delete_fn();
",
            ct
        );

        await context.Database.ExecuteSqlRawAsync(
            $@"
CREATE OR REPLACE FUNCTION {funcPrefix}tr_guardian_role_delete_fn() RETURNS trigger AS $$
BEGIN
    IF OLD.is_deletable = false THEN
        RAISE EXCEPTION 'GUARDIAN_ERROR: This role is marked as non-deletable';
    END IF;
    IF OLD.is_tenant_super_admin = true THEN
        RAISE EXCEPTION 'GUARDIAN_ERROR: Cannot delete tenant super admin role';
    END IF;
    IF OLD.is_default_role = true THEN
        RAISE EXCEPTION 'GUARDIAN_ERROR: Cannot delete default role';
    END IF;
    RETURN OLD;
END;
$$ LANGUAGE plpgsql;

DROP TRIGGER IF EXISTS tr_guardian_role_delete ON {tablePrefix}roles;
CREATE TRIGGER tr_guardian_role_delete
BEFORE DELETE ON {tablePrefix}roles
FOR EACH ROW EXECUTE FUNCTION {funcPrefix}tr_guardian_role_delete_fn();
",
            ct
        );

        await context.Database.ExecuteSqlRawAsync(
            $@"
CREATE OR REPLACE FUNCTION {funcPrefix}tr_guardian_roleperm_insert_fn() RETURNS trigger AS $$
DECLARE v_is_locked boolean;
BEGIN
    SELECT is_permission_locked INTO v_is_locked FROM {tablePrefix}roles WHERE id = NEW.role_id;
    IF v_is_locked = true THEN
        RAISE EXCEPTION 'GUARDIAN_ERROR: Cannot add permissions to locked role';
    END IF;
    RETURN NEW;
END;
$$ LANGUAGE plpgsql;

DROP TRIGGER IF EXISTS tr_guardian_roleperm_insert ON {tablePrefix}role_permissions;
CREATE TRIGGER tr_guardian_roleperm_insert
BEFORE INSERT ON {tablePrefix}role_permissions
FOR EACH ROW EXECUTE FUNCTION {funcPrefix}tr_guardian_roleperm_insert_fn();
",
            ct
        );

        await context.Database.ExecuteSqlRawAsync(
            $@"
CREATE OR REPLACE FUNCTION {funcPrefix}tr_guardian_roleperm_delete_fn() RETURNS trigger AS $$
DECLARE v_is_locked boolean;
BEGIN
    SELECT is_permission_locked INTO v_is_locked FROM {tablePrefix}roles WHERE id = OLD.role_id;
    IF v_is_locked = true THEN
        RAISE EXCEPTION 'GUARDIAN_ERROR: Cannot remove permissions from locked role';
    END IF;
    RETURN OLD;
END;
$$ LANGUAGE plpgsql;

DROP TRIGGER IF EXISTS tr_guardian_roleperm_delete ON {tablePrefix}role_permissions;
CREATE TRIGGER tr_guardian_roleperm_delete
BEFORE DELETE ON {tablePrefix}role_permissions
FOR EACH ROW EXECUTE FUNCTION {funcPrefix}tr_guardian_roleperm_delete_fn();
",
            ct
        );
    }

    private static async Task EnsureSqliteAsync(IdentityDbContext context, CancellationToken ct)
    {
        // SQLite triggers
        await context.Database.ExecuteSqlRawAsync(
            @"
DROP TRIGGER IF EXISTS TR_GUARDIAN_ADMIN_DELETE;
CREATE TRIGGER TR_GUARDIAN_ADMIN_DELETE BEFORE DELETE ON Admins
BEGIN
    SELECT CASE WHEN OLD.IsProtected = 1 THEN RAISE(ABORT, 'GUARDIAN_ERROR: Cannot delete protected super admin') END;
    SELECT CASE WHEN OLD.IsLastSuperAdminInTenant = 1 THEN RAISE(ABORT, 'GUARDIAN_ERROR: Cannot delete the last super admin in tenant') END;
END;
",
            ct
        );

        await context.Database.ExecuteSqlRawAsync(
            @"
DROP TRIGGER IF EXISTS TR_GUARDIAN_ROLE_DELETE;
CREATE TRIGGER TR_GUARDIAN_ROLE_DELETE BEFORE DELETE ON Roles
BEGIN
    SELECT CASE WHEN OLD.IsDeletable = 0 THEN RAISE(ABORT, 'GUARDIAN_ERROR: This role is marked as non-deletable') END;
    SELECT CASE WHEN OLD.IsTenantSuperAdmin = 1 THEN RAISE(ABORT, 'GUARDIAN_ERROR: Cannot delete tenant super admin role') END;
    SELECT CASE WHEN OLD.IsDefaultRole = 1 THEN RAISE(ABORT, 'GUARDIAN_ERROR: Cannot delete default role') END;
END;
",
            ct
        );

        await context.Database.ExecuteSqlRawAsync(
            @"
DROP TRIGGER IF EXISTS TR_GUARDIAN_ROLEPERM_INSERT;
CREATE TRIGGER TR_GUARDIAN_ROLEPERM_INSERT BEFORE INSERT ON RolePermissions
BEGIN
    SELECT CASE WHEN (SELECT IsPermissionLocked FROM Roles WHERE Id = NEW.RoleId) = 1 THEN RAISE(ABORT, 'GUARDIAN_ERROR: Cannot add permissions to locked role') END;
END;
",
            ct
        );

        await context.Database.ExecuteSqlRawAsync(
            @"
DROP TRIGGER IF EXISTS TR_GUARDIAN_ROLEPERM_DELETE;
CREATE TRIGGER TR_GUARDIAN_ROLEPERM_DELETE BEFORE DELETE ON RolePermissions
BEGIN
    SELECT CASE WHEN (SELECT IsPermissionLocked FROM Roles WHERE Id = OLD.RoleId) = 1 THEN RAISE(ABORT, 'GUARDIAN_ERROR: Cannot remove permissions from locked role') END;
END;
",
            ct
        );
    }

    private static async Task EnsureMySqlAsync(IdentityDbContext context, CancellationToken ct)
    {
        // MySQL/MariaDB triggers
        await context.Database.ExecuteSqlRawAsync(
            @"
DROP TRIGGER IF EXISTS TR_GUARDIAN_ADMIN_DELETE;
CREATE TRIGGER TR_GUARDIAN_ADMIN_DELETE BEFORE DELETE ON Admins
FOR EACH ROW
BEGIN
    IF OLD.IsProtected = 1 THEN
        SIGNAL SQLSTATE '45000' SET MESSAGE_TEXT = 'GUARDIAN_ERROR: Cannot delete protected super admin';
    END IF;
    IF OLD.IsLastSuperAdminInTenant = 1 THEN
        SIGNAL SQLSTATE '45000' SET MESSAGE_TEXT = 'GUARDIAN_ERROR: Cannot delete the last super admin in tenant';
    END IF;
END;
",
            ct
        );

        await context.Database.ExecuteSqlRawAsync(
            @"
DROP TRIGGER IF EXISTS TR_GUARDIAN_ROLE_DELETE;
CREATE TRIGGER TR_GUARDIAN_ROLE_DELETE BEFORE DELETE ON Roles
FOR EACH ROW
BEGIN
    IF OLD.IsDeletable = 0 THEN
        SIGNAL SQLSTATE '45000' SET MESSAGE_TEXT = 'GUARDIAN_ERROR: This role is marked as non-deletable';
    END IF;
    IF OLD.IsTenantSuperAdmin = 1 THEN
        SIGNAL SQLSTATE '45000' SET MESSAGE_TEXT = 'GUARDIAN_ERROR: Cannot delete tenant super admin role';
    END IF;
    IF OLD.IsDefaultRole = 1 THEN
        SIGNAL SQLSTATE '45000' SET MESSAGE_TEXT = 'GUARDIAN_ERROR: Cannot delete default role';
    END IF;
END;
",
            ct
        );

        await context.Database.ExecuteSqlRawAsync(
            @"
DROP TRIGGER IF EXISTS TR_GUARDIAN_ROLEPERM_INSERT;
CREATE TRIGGER TR_GUARDIAN_ROLEPERM_INSERT BEFORE INSERT ON RolePermissions
FOR EACH ROW
BEGIN
    DECLARE v_is_locked TINYINT(1);
    SELECT IsPermissionLocked INTO v_is_locked FROM Roles WHERE Id = NEW.RoleId;
    IF v_is_locked = 1 THEN
        SIGNAL SQLSTATE '45000' SET MESSAGE_TEXT = 'GUARDIAN_ERROR: Cannot add permissions to locked role';
    END IF;
END;
",
            ct
        );

        await context.Database.ExecuteSqlRawAsync(
            @"
DROP TRIGGER IF EXISTS TR_GUARDIAN_ROLEPERM_DELETE;
CREATE TRIGGER TR_GUARDIAN_ROLEPERM_DELETE BEFORE DELETE ON RolePermissions
FOR EACH ROW
BEGIN
    DECLARE v_is_locked TINYINT(1);
    SELECT IsPermissionLocked INTO v_is_locked FROM Roles WHERE Id = OLD.RoleId;
    IF v_is_locked = 1 THEN
        SIGNAL SQLSTATE '45000' SET MESSAGE_TEXT = 'GUARDIAN_ERROR: Cannot remove permissions from locked role';
    END IF;
END;
",
            ct
        );
    }

    private static async Task EnsureOracleAsync(
        IdentityDbContext context,
        ILogger logger,
        CancellationToken ct
    )
    {
        try
        {
            // Trigger 1: Prevent deletion of protected admins or last super admin
            await context.Database.ExecuteSqlRawAsync(
                @"
CREATE OR REPLACE TRIGGER TR_GUARDIAN_ADMIN_DELETE
BEFORE DELETE ON ADMINS
FOR EACH ROW
BEGIN
    -- Block protected admins
    IF :OLD.ISPROTECTED = 1 THEN
        RAISE_APPLICATION_ERROR(-20001, 'GUARDIAN_ERROR: Cannot delete protected super admin');
    END IF;
    
    -- Block last super admin in tenant
    IF :OLD.ISLASTSUPERADMININTENANT = 1 THEN
        RAISE_APPLICATION_ERROR(-20002, 'GUARDIAN_ERROR: Cannot delete the last super admin in tenant');
    END IF;
END;",
                ct
            );

            // Trigger 2: Prevent deletion of protected roles (super admin, default)
            await context.Database.ExecuteSqlRawAsync(
                @"
CREATE OR REPLACE TRIGGER TR_GUARDIAN_ROLE_DELETE
BEFORE DELETE ON ROLES
FOR EACH ROW
BEGIN
    -- Block non-deletable roles
    IF :OLD.ISDELETABLE = 0 THEN
        RAISE_APPLICATION_ERROR(-20003, 'GUARDIAN_ERROR: This role is marked as non-deletable');
    END IF;
    
    -- Block tenant super admin roles
    IF :OLD.ISTENANTSUPERADMIN = 1 THEN
        RAISE_APPLICATION_ERROR(-20004, 'GUARDIAN_ERROR: Cannot delete tenant super admin role');
    END IF;
    
    -- Block default roles
    IF :OLD.ISDEFAULTROLE = 1 THEN
        RAISE_APPLICATION_ERROR(-20005, 'GUARDIAN_ERROR: Cannot delete default role');
    END IF;
END;",
                ct
            );

            // Trigger 3: Prevent permission changes on locked roles (INSERT)
            await context.Database.ExecuteSqlRawAsync(
                @"
CREATE OR REPLACE TRIGGER TR_GUARDIAN_ROLEPERM_INSERT
BEFORE INSERT ON ROLEPERMISSIONS
FOR EACH ROW
DECLARE
    v_is_locked NUMBER(1);
BEGIN
    SELECT ISPERMISSIONLOCKED INTO v_is_locked 
    FROM ROLES WHERE ID = :NEW.ROLEID;
    
    IF v_is_locked = 1 THEN
        RAISE_APPLICATION_ERROR(-20006, 'GUARDIAN_ERROR: Cannot add permissions to locked role');
    END IF;
END;",
                ct
            );

            // Trigger 4: Prevent permission changes on locked roles (DELETE)
            await context.Database.ExecuteSqlRawAsync(
                @"
CREATE OR REPLACE TRIGGER TR_GUARDIAN_ROLEPERM_DELETE
BEFORE DELETE ON ROLEPERMISSIONS
FOR EACH ROW
DECLARE
    v_is_locked NUMBER(1);
BEGIN
    SELECT ISPERMISSIONLOCKED INTO v_is_locked 
    FROM ROLES WHERE ID = :OLD.ROLEID;
    
    IF v_is_locked = 1 THEN
        RAISE_APPLICATION_ERROR(-20007, 'GUARDIAN_ERROR: Cannot remove permissions from locked role');
    END IF;
END;",
                ct
            );
        }
        catch (Exception ex) when (ex.Message.Contains("ORA-01031"))
        {
            logger.LogWarning(
                "Guardian triggers could not be created — Oracle user lacks CREATE TRIGGER privilege. "
                    + "Application-level guards are still active. "
                    + "Grant CREATE TRIGGER to the Oracle user for defense-in-depth protection."
            );
        }
    }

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
