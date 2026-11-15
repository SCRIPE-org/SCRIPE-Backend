using Microsoft.EntityFrameworkCore;

namespace Identity.Infrastructure.Persistence.Seeding;

/// <summary>
/// SQLite and MySQL trigger provisioning for guardian protection on roles and administrator assignments.
/// </summary>
public static partial class GuardianTriggerSeeder
{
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
}
