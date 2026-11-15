// EF1002: only schema identifiers are interpolated; they are validated by SqlIdentifier.Require (DDL identifiers cannot be parameterized).
#pragma warning disable EF1002
using Core.Infrastructure.Database;
using Microsoft.EntityFrameworkCore;

namespace Identity.Infrastructure.Persistence.Seeding;

/// <summary>
/// PostgreSQL trigger provisioning for guardian protection on roles and administrator assignments.
/// </summary>
public static partial class GuardianTriggerSeeder
{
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
}
