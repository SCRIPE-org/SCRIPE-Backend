using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Identity.Infrastructure.Persistence.Seeding;

/// <summary>
/// Oracle PL/SQL trigger provisioning for guardian protection on roles and administrator assignments.
/// </summary>
public static partial class GuardianTriggerSeeder
{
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
}
