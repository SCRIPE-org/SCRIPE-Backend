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
        foreach (var sql in GetPostgreSqlTriggerStatements(schema))
        {
            await context.ExecutePrivilegedDdlAsync(sql, ct);
        }
    }

    /// <summary>
    /// Builds idempotent PL/pgSQL guardian trigger statements for the given PostgreSQL schema.
    /// </summary>
    /// <param name="schema">The target PostgreSQL schema name.</param>
    /// <returns>An ordered list of idempotent trigger DDL statements.</returns>
    public static IReadOnlyList<string> GetPostgreSqlTriggerStatements(string schema = "identity")
    {
        var validSchema = SqlIdentifier.Require(schema);
        var tablePrefix = string.IsNullOrWhiteSpace(validSchema) ? "" : $"\"{validSchema}\".";
        var funcPrefix = string.IsNullOrWhiteSpace(validSchema) ? "" : $"\"{validSchema}\".";

        return
        [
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
$$ LANGUAGE plpgsql SET search_path = '';

DROP TRIGGER IF EXISTS tr_guardian_admin_delete ON {tablePrefix}admins;
CREATE TRIGGER tr_guardian_admin_delete
BEFORE DELETE ON {tablePrefix}admins
FOR EACH ROW EXECUTE FUNCTION {funcPrefix}tr_guardian_admin_delete_fn();
",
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
$$ LANGUAGE plpgsql SET search_path = '';

DROP TRIGGER IF EXISTS tr_guardian_role_delete ON {tablePrefix}roles;
CREATE TRIGGER tr_guardian_role_delete
BEFORE DELETE ON {tablePrefix}roles
FOR EACH ROW EXECUTE FUNCTION {funcPrefix}tr_guardian_role_delete_fn();
",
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
$$ LANGUAGE plpgsql SET search_path = '';

DROP TRIGGER IF EXISTS tr_guardian_roleperm_insert ON {tablePrefix}role_permissions;
CREATE TRIGGER tr_guardian_roleperm_insert
BEFORE INSERT ON {tablePrefix}role_permissions
FOR EACH ROW EXECUTE FUNCTION {funcPrefix}tr_guardian_roleperm_insert_fn();
",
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
$$ LANGUAGE plpgsql SET search_path = '';

DROP TRIGGER IF EXISTS tr_guardian_roleperm_delete ON {tablePrefix}role_permissions;
CREATE TRIGGER tr_guardian_roleperm_delete
BEFORE DELETE ON {tablePrefix}role_permissions
FOR EACH ROW EXECUTE FUNCTION {funcPrefix}tr_guardian_roleperm_delete_fn();
",
            $@"
CREATE OR REPLACE FUNCTION {funcPrefix}tr_guardian_tenant_delete_fn() RETURNS trigger AS $$
BEGIN
    IF OLD.kind = 'Internal' THEN
        RAISE EXCEPTION 'GUARDIAN_ERROR: Cannot delete internal tenant';
    END IF;
    RETURN OLD;
END;
$$ LANGUAGE plpgsql SET search_path = '';

DROP TRIGGER IF EXISTS tr_guardian_tenant_delete ON {tablePrefix}tenants;
CREATE TRIGGER tr_guardian_tenant_delete
BEFORE DELETE ON {tablePrefix}tenants
FOR EACH ROW EXECUTE FUNCTION {funcPrefix}tr_guardian_tenant_delete_fn();
",
            $@"
CREATE OR REPLACE FUNCTION {funcPrefix}tr_guardian_tenant_update_fn() RETURNS trigger AS $$
BEGIN
    IF OLD.kind = 'Internal' THEN
        IF NEW.is_deleted = true AND OLD.is_deleted = false THEN
            RAISE EXCEPTION 'GUARDIAN_ERROR: Cannot soft-delete internal tenant';
        END IF;
        IF NEW.is_active = false AND OLD.is_active = true THEN
            RAISE EXCEPTION 'GUARDIAN_ERROR: Cannot deactivate internal tenant';
        END IF;
        IF NEW.is_suspended = true AND OLD.is_suspended = false THEN
            RAISE EXCEPTION 'GUARDIAN_ERROR: Cannot suspend internal tenant';
        END IF;
        IF NEW.kind IS DISTINCT FROM OLD.kind THEN
            RAISE EXCEPTION 'GUARDIAN_ERROR: Cannot change kind on internal tenant';
        END IF;
        IF NEW.code IS DISTINCT FROM OLD.code THEN
            RAISE EXCEPTION 'GUARDIAN_ERROR: Cannot change code on internal tenant';
        END IF;
        IF NEW.parent_tenant_id IS DISTINCT FROM OLD.parent_tenant_id THEN
            RAISE EXCEPTION 'GUARDIAN_ERROR: Cannot change parent_tenant_id on internal tenant';
        END IF;
    END IF;
    RETURN NEW;
END;
$$ LANGUAGE plpgsql SET search_path = '';

DROP TRIGGER IF EXISTS tr_guardian_tenant_update ON {tablePrefix}tenants;
CREATE TRIGGER tr_guardian_tenant_update
BEFORE UPDATE ON {tablePrefix}tenants
FOR EACH ROW EXECUTE FUNCTION {funcPrefix}tr_guardian_tenant_update_fn();
",
        ];
    }
}
