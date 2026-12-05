// EF1002: only validated schema identifiers are interpolated (DDL identifiers cannot be parameterized).
#pragma warning disable EF1002
using Core.Infrastructure.Database;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Identity.Infrastructure.Persistence.Seeding;

/// <summary>
/// Oracle PL/SQL trigger provisioning for guardian protection on roles, administrator assignments,
/// and internal workspaces.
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
            var rawSchema = context
                .Model.FindEntityType(typeof(Identity.Domain.Entities.Admin))
                ?.GetSchema()
                ?? "IDENTITY";
            var schema = SqlIdentifier.Require(rawSchema.ToUpperInvariant());

            foreach (var sql in GetOracleTriggerStatements(schema))
            {
                await context.Database.ExecuteSqlRawAsync(sql, ct);
            }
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

    /// <summary>
    /// Builds idempotent Oracle PL/SQL guardian trigger statements with exact quoted schema/column names.
    /// </summary>
    /// <param name="schema">The target Oracle schema name.</param>
    /// <returns>An ordered list of idempotent trigger DDL statements.</returns>
    public static IReadOnlyList<string> GetOracleTriggerStatements(string schema = "IDENTITY")
    {
        var validSchema = SqlIdentifier.Require(schema.ToUpperInvariant());
        var prefix = $"\"{validSchema}\".";

        return
        [
            $@"
CREATE OR REPLACE TRIGGER {prefix}""TR_GUARDIAN_ADMIN_DELETE""
BEFORE DELETE ON {prefix}""ADMINS""
FOR EACH ROW
BEGIN
    IF :OLD.""IS_PROTECTED"" = 1 THEN
        RAISE_APPLICATION_ERROR(-20001, 'GUARDIAN_ERROR: Cannot delete protected super admin');
    END IF;
    IF :OLD.""IS_LAST_SUPER_ADMIN_IN_TENANT"" = 1 THEN
        RAISE_APPLICATION_ERROR(-20002, 'GUARDIAN_ERROR: Cannot delete the last super admin in tenant');
    END IF;
END;",
            $@"
CREATE OR REPLACE TRIGGER {prefix}""TR_GUARDIAN_ROLE_DELETE""
BEFORE DELETE ON {prefix}""ROLES""
FOR EACH ROW
BEGIN
    IF :OLD.""IS_DELETABLE"" = 0 THEN
        RAISE_APPLICATION_ERROR(-20003, 'GUARDIAN_ERROR: This role is marked as non-deletable');
    END IF;
    IF :OLD.""IS_TENANT_SUPER_ADMIN"" = 1 THEN
        RAISE_APPLICATION_ERROR(-20004, 'GUARDIAN_ERROR: Cannot delete tenant super admin role');
    END IF;
    IF :OLD.""IS_DEFAULT_ROLE"" = 1 THEN
        RAISE_APPLICATION_ERROR(-20005, 'GUARDIAN_ERROR: Cannot delete default role');
    END IF;
END;",
            $@"
CREATE OR REPLACE TRIGGER {prefix}""TR_GUARDIAN_ROLEPERM_INSERT""
BEFORE INSERT ON {prefix}""ROLE_PERMISSIONS""
FOR EACH ROW
DECLARE
    v_is_locked NUMBER(1);
BEGIN
    SELECT ""IS_PERMISSION_LOCKED"" INTO v_is_locked
    FROM {prefix}""ROLES"" WHERE ""ID"" = :NEW.""ROLE_ID"";

    IF v_is_locked = 1 THEN
        RAISE_APPLICATION_ERROR(-20006, 'GUARDIAN_ERROR: Cannot add permissions to locked role');
    END IF;
END;",
            $@"
CREATE OR REPLACE TRIGGER {prefix}""TR_GUARDIAN_ROLEPERM_DELETE""
BEFORE DELETE ON {prefix}""ROLE_PERMISSIONS""
FOR EACH ROW
DECLARE
    v_is_locked NUMBER(1);
BEGIN
    SELECT ""IS_PERMISSION_LOCKED"" INTO v_is_locked
    FROM {prefix}""ROLES"" WHERE ""ID"" = :OLD.""ROLE_ID"";

    IF v_is_locked = 1 THEN
        RAISE_APPLICATION_ERROR(-20007, 'GUARDIAN_ERROR: Cannot remove permissions from locked role');
    END IF;
END;",
            $@"
CREATE OR REPLACE TRIGGER {prefix}""TR_GUARDIAN_TENANT_DELETE""
BEFORE DELETE ON {prefix}""TENANTS""
FOR EACH ROW
BEGIN
    IF :OLD.""KIND"" = N'Internal' THEN
        RAISE_APPLICATION_ERROR(-20008, 'GUARDIAN_ERROR: Cannot delete internal tenant');
    END IF;
END;",
            $@"
CREATE OR REPLACE TRIGGER {prefix}""TR_GUARDIAN_TENANT_UPDATE""
BEFORE UPDATE ON {prefix}""TENANTS""
FOR EACH ROW
BEGIN
    IF :OLD.""KIND"" = N'Internal' THEN
        IF :NEW.""IS_DELETED"" = 1 AND :OLD.""IS_DELETED"" = 0 THEN
            RAISE_APPLICATION_ERROR(-20009, 'GUARDIAN_ERROR: Cannot soft-delete internal tenant');
        END IF;
        IF :NEW.""IS_ACTIVE"" = 0 AND :OLD.""IS_ACTIVE"" = 1 THEN
            RAISE_APPLICATION_ERROR(-20010, 'GUARDIAN_ERROR: Cannot deactivate internal tenant');
        END IF;
        IF :NEW.""IS_SUSPENDED"" = 1 AND :OLD.""IS_SUSPENDED"" = 0 THEN
            RAISE_APPLICATION_ERROR(-20011, 'GUARDIAN_ERROR: Cannot suspend internal tenant');
        END IF;
        IF NVL(:NEW.""KIND"", N'<null>') != N'Internal' THEN
            RAISE_APPLICATION_ERROR(-20012, 'GUARDIAN_ERROR: Cannot change Kind on internal tenant');
        END IF;
        IF NVL(:NEW.""CODE"", N'<null>') != NVL(:OLD.""CODE"", N'<null>') THEN
            RAISE_APPLICATION_ERROR(-20013, 'GUARDIAN_ERROR: Cannot change Code on internal tenant');
        END IF;
        IF (:NEW.""PARENT_TENANT_ID"" IS NULL AND :OLD.""PARENT_TENANT_ID"" IS NOT NULL)
           OR (:NEW.""PARENT_TENANT_ID"" IS NOT NULL AND :OLD.""PARENT_TENANT_ID"" IS NULL)
           OR (:NEW.""PARENT_TENANT_ID"" IS NOT NULL AND :OLD.""PARENT_TENANT_ID"" IS NOT NULL AND :NEW.""PARENT_TENANT_ID"" != :OLD.""PARENT_TENANT_ID"") THEN
            RAISE_APPLICATION_ERROR(-20014, 'GUARDIAN_ERROR: Cannot change ParentTenantId on internal tenant');
        END IF;
    END IF;
END;",
        ];
    }
}
