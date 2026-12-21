using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Identity.Infrastructure.Migrations.Oracle;

/// <summary>Move customer grants in place, preserving IDs, grants, scope order and unrelated preferences.</summary>
public partial class PreserveCustomerAccountGrants : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder) =>
        Move(
            migrationBuilder,
            "users",
            "customer-accounts",
            "Identity.Users",
            "Identity.CustomerAccounts"
        );

    protected override void Down(MigrationBuilder migrationBuilder) =>
        Move(
            migrationBuilder,
            "customer-accounts",
            "users",
            "Identity.CustomerAccounts",
            "Identity.Users"
        );

    private static void Move(
        MigrationBuilder migrationBuilder,
        string source,
        string destination,
        string oldFeature,
        string newFeature
    )
    {
        if (migrationBuilder.ActiveProvider != "Oracle.EntityFrameworkCore")
            throw new NotSupportedException("Customer grant reconciliation requires Oracle.");

        // Only the four frozen literals above are substituted. The EF transaction owns all locks.
        migrationBuilder.Sql(
            $$"""
            DECLARE
                src CONSTANT VARCHAR2(32) := '{{source}}';
                dst CONSTANT VARCHAR2(32) := '{{destination}}';
                enabled_key CONSTANT VARCHAR2(100) := '{{oldFeature}}.Enabled';
                unlock_key CONSTANT VARCHAR2(100) := '{{oldFeature}}.Unlock.Enabled';
                next_enabled CONSTANT VARCHAR2(100) := '{{newFeature}}.Enabled';
                next_unlock CONSTANT VARCHAR2(100) := '{{newFeature}}.Unlock.Enabled';
                conflicts NUMBER;
                mapped VARCHAR2(32767);

                FUNCTION normalized(v VARCHAR2) RETURN VARCHAR2 IS
                BEGIN
                    RETURN LOWER(REGEXP_REPLACE(v, '[[:space:]]', ''));
                END;

                FUNCTION known_action(v VARCHAR2) RETURN BOOLEAN IS
                BEGIN
                    RETURN v IS NOT NULL AND v IN ('view','create','import','export','update','delete',
                        'unlock','reset_password','impersonate','assign_group');
                END;

                PROCEDURE check_feature(v VARCHAR2) IS
                    key_value VARCHAR2(32767) := normalized(v);
                BEGIN
                    IF (key_value LIKE LOWER('{{oldFeature}}.%') OR key_value LIKE LOWER('{{newFeature}}.%'))
                        AND v NOT IN (enabled_key, unlock_key) THEN
                        RAISE_APPLICATION_ERROR(-20101, 'Occupied or noncanonical customer feature');
                    END IF;
                END;

                PROCEDURE check_navigation(v VARCHAR2, prefix VARCHAR2) IS
                BEGIN
                    IF RTRIM(normalized(v), '/') IN (prefix||src, prefix||dst) AND v <> prefix||src THEN
                        RAISE_APPLICATION_ERROR(-20102, 'Occupied or noncanonical customer navigation');
                    END IF;
                END;

                FUNCTION map_code(v VARCHAR2, bare BOOLEAN) RETURN VARCHAR2 IS
                    key_value VARCHAR2(32767) := normalized(v);
                    resource_key VARCHAR2(32767);
                BEGIN
                    resource_key := SUBSTR(key_value, 1, INSTR(key_value||'.', '.') - 1);
                    IF resource_key = dst THEN
                        RAISE_APPLICATION_ERROR(-20103, 'Customer grant destination occupied');
                    ELSIF resource_key = src THEN
                        IF bare AND v = src THEN
                            RETURN dst;
                        ELSIF SUBSTR(v,1,LENGTH(src)+1) = src||'.'
                            AND known_action(SUBSTR(v,LENGTH(src)+2)) THEN
                            RETURN dst||SUBSTR(v,LENGTH(src)+1);
                        ELSE
                            RAISE_APPLICATION_ERROR(-20104, 'Unrecognized or noncanonical customer scope');
                        END IF;
                    END IF;
                    RETURN v;
                END;

                FUNCTION map_scopes(payload VARCHAR2) RETURN VARCHAR2 IS
                    scopes JSON_ARRAY_T := JSON_ARRAY_T.parse(payload);
                    token JSON_ELEMENT_T;
                    original VARCHAR2(32767);
                    replacement VARCHAR2(32767);
                    result_value VARCHAR2(32767);
                    changed BOOLEAN := FALSE;
                BEGIN
                    FOR i IN 0 .. scopes.get_size()-1 LOOP
                        token := scopes.get(i);
                        IF NOT token.is_string() THEN
                            RAISE_APPLICATION_ERROR(-20105, 'Scopes must be strings');
                        END IF;
                        original := scopes.get_string(i);
                        replacement := map_code(original, FALSE);
                        IF original <> replacement THEN
                            scopes.put(i, replacement, TRUE);
                            changed := TRUE;
                        END IF;
                    END LOOP;
                    IF NOT changed THEN
                        RETURN NULL;
                    END IF;
                    result_value := scopes.to_string();
                    IF LENGTHB(result_value) > 2000 THEN
                        RAISE_APPLICATION_ERROR(-20106, 'Updated customer scopes exceed 2000 bytes');
                    END IF;
                    RETURN result_value;
                END;

                FUNCTION map_preferences(payload VARCHAR2) RETURN VARCHAR2 IS
                    prefs JSON_OBJECT_T := JSON_OBJECT_T.parse(payload);
                    contexts JSON_KEY_LIST := prefs.get_keys();
                    fields JSON_KEY_LIST;
                    entry JSON_OBJECT_T;
                    token JSON_ELEMENT_T;
                    target VARCHAR2(32767);
                    result_value VARCHAR2(32767);
                    changed BOOLEAN := FALSE;
                BEGIN
                    FOR i IN 1 .. contexts.COUNT LOOP
                        token := prefs.get(contexts(i));
                        IF NOT token.is_object() THEN
                            RAISE_APPLICATION_ERROR(-20107, 'Malformed startup preference context');
                        END IF;
                        entry := TREAT(token AS JSON_OBJECT_T);
                        fields := entry.get_keys();
                        FOR k IN 1 .. fields.COUNT LOOP
                            IF normalized(fields(k)) = 'target' THEN
                                token := entry.get(fields(k));
                                IF NOT token.is_string() THEN
                                    RAISE_APPLICATION_ERROR(-20108, 'Malformed startup target');
                                END IF;
                                target := entry.get_string(fields(k));
                                IF RTRIM(normalized(target), '/') IN ('menu:'||src, 'menu:'||dst) THEN
                                    IF fields(k) <> 'target' OR target <> 'menu:'||src THEN
                                        RAISE_APPLICATION_ERROR(-20109, 'Occupied or noncanonical startup target');
                                    END IF;
                                    entry.put('target', 'menu:'||dst);
                                    changed := TRUE;
                                END IF;
                            END IF;
                        END LOOP;
                    END LOOP;
                    IF NOT changed THEN
                        RETURN NULL;
                    END IF;
                    result_value := prefs.to_string();
                    IF LENGTHB(result_value) > 4000
                        OR UTL_RAW.LENGTH(UTL_I18N.STRING_TO_RAW(result_value, 'AL32UTF8')) > 4000 THEN
                        RAISE_APPLICATION_ERROR(-20110, 'Updated startup preferences exceed 4000 bytes');
                    END IF;
                    RETURN result_value;
                END;
            BEGIN
                LOCK TABLE "IDENTITY"."PERMISSIONS", "IDENTITY"."USER_GROUP_RESTRICTIONS",
                    "IDENTITY"."MENU_ITEMS", "IDENTITY"."ROLES", "IDENTITY"."WORKSPACES",
                    "IDENTITY"."PERSONAL_ACCESS_TOKENS", "IDENTITY"."ADMIN_DELEGATIONS",
                    "IDENTITY"."ADMIN_PREFERENCES" IN EXCLUSIVE MODE;

                SELECT COUNT(*) INTO conflicts FROM NLS_SESSION_PARAMETERS
                    WHERE PARAMETER IN ('NLS_COMP','NLS_SORT') AND VALUE='BINARY';
                IF conflicts <> 2 THEN
                    RAISE_APPLICATION_ERROR(-20111, 'Grant migration requires binary name comparisons');
                END IF;
                SELECT COUNT(*) INTO conflicts FROM SESSION_PRIVS WHERE PRIVILEGE='EXEMPT ACCESS POLICY';
                IF conflicts = 0 THEN
                    SELECT COUNT(*) INTO conflicts FROM ALL_POLICIES
                    WHERE OBJECT_OWNER='IDENTITY' AND ENABLE='YES' AND OBJECT_NAME IN (
                        'PERMISSIONS','USER_GROUP_RESTRICTIONS','MENU_ITEMS','ROLES','WORKSPACES',
                        'PERSONAL_ACCESS_TOKENS','ADMIN_DELEGATIONS','ADMIN_PREFERENCES');
                    IF conflicts > 0 OR SYS_CONTEXT('USERENV','SESSION_USER') <> 'IDENTITY' THEN
                        RAISE_APPLICATION_ERROR(-20112, 'Grant migration requires full policy visibility');
                    END IF;
                END IF;

                FOR p IN (SELECT "RESOURCE", "ACTION", "REQUIRED_FEATURE" FROM "IDENTITY"."PERMISSIONS") LOOP
                    IF normalized(p."RESOURCE") = dst OR (normalized(p."RESOURCE") = src
                        AND (p."RESOURCE" <> src OR NOT known_action(p."ACTION"))) THEN
                        RAISE_APPLICATION_ERROR(-20113, 'Occupied customer resource or unmapped action');
                    END IF;
                    check_feature(p."REQUIRED_FEATURE");
                END LOOP;
                FOR m IN (SELECT "SLUG","RESOURCE","HREF","FEATURE_FLAG" FROM "IDENTITY"."MENU_ITEMS") LOOP
                    check_navigation(m."SLUG", NULL);
                    check_navigation(m."RESOURCE", NULL);
                    check_navigation(m."HREF", '/');
                    check_feature(m."FEATURE_FLAG");
                END LOOP;
                FOR r IN (SELECT "DEFAULT_LANDING_TARGET" FROM "IDENTITY"."ROLES") LOOP
                    check_navigation(r."DEFAULT_LANDING_TARGET", 'menu:');
                END LOOP;
                FOR w IN (SELECT "HOME_ROUTE","PLATFORM_HOME_ROUTE","REQUIRED_PERMISSION","FEATURE_FLAG"
                    FROM "IDENTITY"."WORKSPACES") LOOP
                    check_navigation(w."HOME_ROUTE", '/');
                    check_navigation(w."PLATFORM_HOME_ROUTE", '/');
                    check_feature(w."FEATURE_FLAG");
                    mapped := map_code(w."REQUIRED_PERMISSION", FALSE);
                END LOOP;
                FOR r IN (SELECT "PERMISSION_CODE" FROM "IDENTITY"."USER_GROUP_RESTRICTIONS") LOOP
                    mapped := map_code(r."PERMISSION_CODE", TRUE);
                END LOOP;

                SELECT COUNT(*) INTO conflicts FROM (
                    SELECT 1 FROM "IDENTITY"."PERSONAL_ACCESS_TOKENS" WHERE "SCOPES_JSON" IS NOT JSON STRICT
                    UNION ALL SELECT 1 FROM "IDENTITY"."ADMIN_DELEGATIONS" WHERE "GRANTED_SCOPES_JSON" IS NOT JSON STRICT
                    UNION ALL SELECT 1 FROM "IDENTITY"."ADMIN_PREFERENCES"
                        WHERE TRIM("STARTUP_PREFERENCES_JSON") IS NOT NULL
                          AND "STARTUP_PREFERENCES_JSON" IS NOT JSON STRICT WITH UNIQUE KEYS
                );
                IF conflicts > 0 THEN
                    RAISE_APPLICATION_ERROR(-20114, 'Invalid JSON or duplicate startup preference keys');
                END IF;

                -- The first pass validates every JSON document and its final size before any write.
                FOR pass_number IN 1 .. 2 LOOP
                    FOR p IN (SELECT "ID","SCOPES_JSON" FROM "IDENTITY"."PERSONAL_ACCESS_TOKENS") LOOP
                        mapped := map_scopes(p."SCOPES_JSON");
                        IF pass_number = 2 AND mapped IS NOT NULL THEN
                            UPDATE "IDENTITY"."PERSONAL_ACCESS_TOKENS" SET "SCOPES_JSON"=mapped WHERE "ID"=p."ID";
                        END IF;
                    END LOOP;
                    FOR d IN (SELECT "ID","GRANTED_SCOPES_JSON" FROM "IDENTITY"."ADMIN_DELEGATIONS") LOOP
                        mapped := map_scopes(d."GRANTED_SCOPES_JSON");
                        IF pass_number = 2 AND mapped IS NOT NULL THEN
                            UPDATE "IDENTITY"."ADMIN_DELEGATIONS" SET "GRANTED_SCOPES_JSON"=mapped WHERE "ID"=d."ID";
                        END IF;
                    END LOOP;
                    FOR p IN (SELECT "ID","STARTUP_PREFERENCES_JSON" FROM "IDENTITY"."ADMIN_PREFERENCES"
                        WHERE TRIM("STARTUP_PREFERENCES_JSON") IS NOT NULL) LOOP
                        mapped := map_preferences(p."STARTUP_PREFERENCES_JSON");
                        IF pass_number = 2 AND mapped IS NOT NULL THEN
                            UPDATE "IDENTITY"."ADMIN_PREFERENCES" SET "STARTUP_PREFERENCES_JSON"=mapped WHERE "ID"=p."ID";
                        END IF;
                    END LOOP;
                END LOOP;

                UPDATE "IDENTITY"."PERMISSIONS" SET
                    "RESOURCE"=CASE WHEN "RESOURCE"=src THEN dst ELSE "RESOURCE" END,
                    "REQUIRED_FEATURE"=CASE "REQUIRED_FEATURE" WHEN enabled_key THEN next_enabled
                        WHEN unlock_key THEN next_unlock ELSE "REQUIRED_FEATURE" END
                WHERE "RESOURCE"=src OR "REQUIRED_FEATURE" IN (enabled_key, unlock_key);

                UPDATE "IDENTITY"."USER_GROUP_RESTRICTIONS"
                SET "PERMISSION_CODE"=dst||SUBSTR("PERMISSION_CODE",LENGTH(src)+1)
                WHERE "PERMISSION_CODE"=src OR SUBSTR("PERMISSION_CODE",1,LENGTH(src)+1)=src||'.';

                UPDATE "IDENTITY"."MENU_ITEMS" SET
                    "FEATURE_FLAG"=CASE "FEATURE_FLAG" WHEN enabled_key THEN next_enabled
                        WHEN unlock_key THEN next_unlock ELSE "FEATURE_FLAG" END,
                    "SLUG"=CASE WHEN "SLUG"=src THEN dst ELSE "SLUG" END,
                    "RESOURCE"=CASE WHEN "RESOURCE"=src THEN dst ELSE "RESOURCE" END,
                    "HREF"=CASE WHEN "HREF"='/'||src THEN '/'||dst ELSE "HREF" END
                WHERE "SLUG"=src OR "RESOURCE"=src OR "HREF"='/'||src OR "FEATURE_FLAG" IN (enabled_key,unlock_key);

                UPDATE "IDENTITY"."WORKSPACES" SET
                    "FEATURE_FLAG"=CASE "FEATURE_FLAG" WHEN enabled_key THEN next_enabled
                        WHEN unlock_key THEN next_unlock ELSE "FEATURE_FLAG" END,
                    "HOME_ROUTE"=CASE WHEN "HOME_ROUTE"='/'||src THEN '/'||dst ELSE "HOME_ROUTE" END,
                    "PLATFORM_HOME_ROUTE"=CASE WHEN "PLATFORM_HOME_ROUTE"='/'||src
                        THEN '/'||dst ELSE "PLATFORM_HOME_ROUTE" END,
                    "REQUIRED_PERMISSION"=CASE WHEN SUBSTR("REQUIRED_PERMISSION",1,LENGTH(src)+1)=src||'.'
                        THEN dst||SUBSTR("REQUIRED_PERMISSION",LENGTH(src)+1) ELSE "REQUIRED_PERMISSION" END
                WHERE "HOME_ROUTE"='/'||src OR "PLATFORM_HOME_ROUTE"='/'||src
                    OR SUBSTR("REQUIRED_PERMISSION",1,LENGTH(src)+1)=src||'.'
                    OR "FEATURE_FLAG" IN (enabled_key,unlock_key);

                UPDATE "IDENTITY"."ROLES" SET "DEFAULT_LANDING_TARGET"='menu:'||dst
                WHERE "DEFAULT_LANDING_TARGET"='menu:'||src;
            END;
            """
        );
    }
}
