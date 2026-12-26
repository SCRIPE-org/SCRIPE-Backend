using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Identity.Infrastructure.Migrations.Oracle;

/// <summary>
/// Reconciles PartyKernel workspace, menu, feature, renamed permission grants, and resource-scoped
/// FLS field tokens (<c>RESTRICTED_FIELDS_JSON</c> on <c>USER_GROUP_RESTRICTIONS</c> and
/// <c>ROLE_PERMISSIONS</c>) to Contacts in place.
/// Preserves row IDs, grant links, retained contact-points/merge-candidates permissions, and historical
/// AUDIT_LOGS.MODULE_TAG = 'PartyKernel' (D-XMOD).
/// </summary>
public partial class PreserveContactsIdentityGrants : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder) =>
        Move(migrationBuilder, reverse: false);

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder) =>
        Move(migrationBuilder, reverse: true);

    private static void Move(MigrationBuilder migrationBuilder, bool reverse)
    {
        if (migrationBuilder.ActiveProvider != "Oracle.EntityFrameworkCore")
        {
            throw new NotSupportedException("Contacts grant reconciliation requires Oracle.");
        }

        var srcMod = reverse ? "Contacts" : "PartyKernel";
        var dstMod = reverse ? "PartyKernel" : "Contacts";
        var srcWs = reverse ? "contacts" : "party-kernel";
        var dstWs = reverse ? "party-kernel" : "contacts";
        var srcGroupSlug = reverse ? "contacts-group" : "party-kernel-group";
        var dstGroupSlug = reverse ? "party-kernel-group" : "contacts-group";
        var srcDirSlug = reverse ? "contacts-directory" : "parties";
        var dstDirSlug = reverse ? "parties" : "contacts-directory";
        var srcDirHref = reverse ? "/contacts/directory" : "/party-kernel/parties";
        var dstDirHref = reverse ? "/party-kernel/parties" : "/contacts/directory";

        var resPairs = reverse
            ? new (string Src, string Dst)[]
            {
                ("contacts", "parties"),
                ("person-profiles", "party-people"),
                ("organization-profiles", "party-organizations"),
                ("contact-roles", "party-roles"),
                ("contact-relationships", "party-relationships"),
            }
            : new (string Src, string Dst)[]
            {
                ("parties", "contacts"),
                ("party-people", "person-profiles"),
                ("party-organizations", "organization-profiles"),
                ("party-roles", "contact-roles"),
                ("party-relationships", "contact-relationships"),
            };

        var codePairs = reverse
            ? new (string Src, string Dst)[]
            {
                ("contacts.view", "parties.view"),
                ("contacts.create", "parties.create"),
                ("contacts.update", "parties.update"),
                ("contacts.delete", "parties.delete"),
                ("contacts.audit", "parties.audit"),
                ("contacts.import", "parties.import"),
                ("contacts.export", "parties.export"),
                ("person-profiles.view", "party-people.view"),
                ("person-profiles.create", "party-people.create"),
                ("person-profiles.update", "party-people.update"),
                ("person-profiles.delete", "party-people.delete"),
                ("person-profiles.import", "party-people.import"),
                ("person-profiles.export", "party-people.export"),
                ("organization-profiles.view", "party-organizations.view"),
                ("organization-profiles.create", "party-organizations.create"),
                ("organization-profiles.update", "party-organizations.update"),
                ("organization-profiles.delete", "party-organizations.delete"),
                ("organization-profiles.import", "party-organizations.import"),
                ("organization-profiles.export", "party-organizations.export"),
                ("contact-roles.view", "party-roles.view"),
                ("contact-roles.create", "party-roles.create"),
                ("contact-roles.update", "party-roles.update"),
                ("contact-roles.delete", "party-roles.delete"),
                ("contact-relationships.view", "party-relationships.view"),
                ("contact-relationships.create", "party-relationships.create"),
                ("contact-relationships.update", "party-relationships.update"),
                ("contact-relationships.delete", "party-relationships.delete"),
            }
            : new (string Src, string Dst)[]
            {
                ("parties.view", "contacts.view"),
                ("parties.create", "contacts.create"),
                ("parties.update", "contacts.update"),
                ("parties.delete", "contacts.delete"),
                ("parties.audit", "contacts.audit"),
                ("parties.import", "contacts.import"),
                ("parties.export", "contacts.export"),
                ("party-people.view", "person-profiles.view"),
                ("party-people.create", "person-profiles.create"),
                ("party-people.update", "person-profiles.update"),
                ("party-people.delete", "person-profiles.delete"),
                ("party-people.import", "person-profiles.import"),
                ("party-people.export", "person-profiles.export"),
                ("party-organizations.view", "organization-profiles.view"),
                ("party-organizations.create", "organization-profiles.create"),
                ("party-organizations.update", "organization-profiles.update"),
                ("party-organizations.delete", "organization-profiles.delete"),
                ("party-organizations.import", "organization-profiles.import"),
                ("party-organizations.export", "organization-profiles.export"),
                ("party-roles.view", "contact-roles.view"),
                ("party-roles.create", "contact-roles.create"),
                ("party-roles.update", "contact-roles.update"),
                ("party-roles.delete", "contact-roles.delete"),
                ("party-relationships.view", "contact-relationships.view"),
                ("party-relationships.create", "contact-relationships.create"),
                ("party-relationships.update", "contact-relationships.update"),
                ("party-relationships.delete", "contact-relationships.delete"),
            };

        var featurePairs = reverse
            ? new (string Src, string Dst)[]
            {
                ("Contacts.Access", "PartyKernel.Access"),
                ("Contacts.Enabled", "PartyKernel.Enabled"),
                ("Contacts.Contacts.MaxPerTenant", "PartyKernel.Parties.MaxPerTenant"),
                ("Contacts.DataImport", "PartyKernel.DataImport"),
            }
            : new (string Src, string Dst)[]
            {
                ("PartyKernel.Access", "Contacts.Access"),
                ("PartyKernel.Enabled", "Contacts.Enabled"),
                ("PartyKernel.Parties.MaxPerTenant", "Contacts.Contacts.MaxPerTenant"),
                ("PartyKernel.DataImport", "Contacts.DataImport"),
            };

        var flsPairs = reverse
            ? new (string Res, string OldField, string NewField)[]
            {
                ("contacts", "linkedUserId", "linkedAdminId"),
                ("person-profiles", "contactId", "partyId"),
                ("organization-profiles", "contactId", "partyId"),
                ("contact-points", "contactId", "partyId"),
                ("contact-roles", "contactId", "partyId"),
                ("contact-relationships", "sourceContactId", "sourcePartyId"),
                ("contact-relationships", "targetContactId", "targetPartyId"),
                ("merge-candidates", "primaryContactId", "primaryPartyId"),
                ("merge-candidates", "duplicateContactId", "duplicatePartyId"),
            }
            : new (string Res, string OldField, string NewField)[]
            {
                ("parties", "linkedAdminId", "linkedUserId"),
                ("party-people", "partyId", "contactId"),
                ("party-organizations", "partyId", "contactId"),
                ("contact-points", "partyId", "contactId"),
                ("party-roles", "partyId", "contactId"),
                ("party-relationships", "sourcePartyId", "sourceContactId"),
                ("party-relationships", "targetPartyId", "targetContactId"),
                ("merge-candidates", "primaryPartyId", "primaryContactId"),
                ("merge-candidates", "duplicatePartyId", "duplicateContactId"),
            };

        var resWhen = string.Join(
            " ",
            System.Linq.Enumerable.Select(resPairs, p => $"WHEN '{p.Src}' THEN '{p.Dst}'")
        );
        var codeWhen = string.Join(
            " ",
            System.Linq.Enumerable.Select(codePairs, p => $"WHEN '{p.Src}' THEN '{p.Dst}'")
        );
        var featureWhen = string.Join(
            " ",
            System.Linq.Enumerable.Select(featurePairs, p => $"WHEN '{p.Src}' THEN '{p.Dst}'")
        );
        var flsMapWhen = string.Join(
            " ",
            System.Linq.Enumerable.Select(
                flsPairs,
                p => $"WHEN res = '{p.Res}' AND fld = '{p.OldField}' THEN '{p.NewField}'"
            )
        );
        var flsConflictWhen = string.Join(
            "\n                        OR ",
            System.Linq.Enumerable.Select(
                flsPairs,
                p =>
                    $"(res = '{p.Res}' AND (nf = LOWER('{p.NewField}') OR (nf = LOWER('{p.OldField}') AND fld <> '{p.OldField}')))"
            )
        );
        var flsResList = string.Join(
            ",",
            System.Linq.Enumerable.Select(
                System.Linq.Enumerable.Distinct(
                    System.Linq.Enumerable.Select(flsPairs, p => p.Res)
                ),
                r => $"'{r}'"
            )
        );
        var allResLower = string.Join(
            ",",
            System.Linq.Enumerable.SelectMany(resPairs, p => new[] { $"'{p.Src}'", $"'{p.Dst}'" })
        );
        var srcResList = string.Join(
            ",",
            System.Linq.Enumerable.Select(resPairs, p => $"'{p.Src}'")
        );
        var srcCodeList = string.Join(
            ",",
            System.Linq.Enumerable.Select(codePairs, p => $"'{p.Src}'")
        );
        var srcFeatureList = string.Join(
            ",",
            System.Linq.Enumerable.Select(featurePairs, p => $"'{p.Src}'")
        );

        migrationBuilder.Sql(
            $$"""
            DECLARE
                src_mod CONSTANT VARCHAR2(50) := '{{srcMod}}';
                dst_mod CONSTANT VARCHAR2(50) := '{{dstMod}}';
                src_ws CONSTANT VARCHAR2(50) := '{{srcWs}}';
                dst_ws CONSTANT VARCHAR2(50) := '{{dstWs}}';
                src_group CONSTANT VARCHAR2(100) := '{{srcGroupSlug}}';
                dst_group CONSTANT VARCHAR2(100) := '{{dstGroupSlug}}';
                src_dir CONSTANT VARCHAR2(100) := '{{srcDirSlug}}';
                dst_dir CONSTANT VARCHAR2(100) := '{{dstDirSlug}}';
                src_dir_href CONSTANT VARCHAR2(500) := '{{srcDirHref}}';
                dst_dir_href CONSTANT VARCHAR2(500) := '{{dstDirHref}}';
                conflicts NUMBER;
                mapped VARCHAR2(32767);

                FUNCTION normalized(v VARCHAR2) RETURN VARCHAR2 IS
                BEGIN
                    RETURN LOWER(REGEXP_REPLACE(v, '[[:space:]]', ''));
                END;

                FUNCTION is_legacy_tail(v VARCHAR2) RETURN BOOLEAN IS
                BEGIN
                    RETURN v IN ('party-people','party-organizations','party-roles',
                        'party-relationships','contact-points','merge-candidates');
                END;

                FUNCTION map_res(v VARCHAR2) RETURN VARCHAR2 IS
                BEGIN
                    RETURN CASE v {{resWhen}} ELSE NULL END;
                END;

                FUNCTION map_code_exact(v VARCHAR2) RETURN VARCHAR2 IS
                BEGIN
                    RETURN CASE v {{codeWhen}} ELSE NULL END;
                END;

                FUNCTION is_retained_code(v VARCHAR2) RETURN BOOLEAN IS
                BEGIN
                    RETURN v IN (
                        'contact-points.view','contact-points.create','contact-points.update',
                        'contact-points.delete','contact-points.import','contact-points.export',
                        'merge-candidates.view','merge-candidates.create','merge-candidates.update',
                        'merge-candidates.delete'
                    );
                END;

                FUNCTION map_feature(v VARCHAR2) RETURN VARCHAR2 IS
                BEGIN
                    RETURN CASE v {{featureWhen}} ELSE NULL END;
                END;

                FUNCTION map_fls_field(res VARCHAR2, fld VARCHAR2) RETURN VARCHAR2 IS
                    nf VARCHAR2(32767);
                BEGIN
                    nf := normalized(fld);
                    IF {{flsConflictWhen}} THEN
                        RAISE_APPLICATION_ERROR(-20116, 'Occupied destination or noncanonical field in Contacts RESTRICTED_FIELDS_JSON');
                    END IF;
                    RETURN CASE {{flsMapWhen}} ELSE fld END;
                END;

                FUNCTION map_fls_array(res VARCHAR2, payload VARCHAR2) RETURN VARCHAR2 IS
                    elem JSON_ELEMENT_T := JSON_ELEMENT_T.parse(payload);
                    fields JSON_ARRAY_T;
                    token JSON_ELEMENT_T;
                    original VARCHAR2(32767);
                    replacement VARCHAR2(32767);
                    result_value VARCHAR2(32767);
                    changed BOOLEAN := FALSE;
                BEGIN
                    IF NOT elem.is_array() THEN
                        RAISE_APPLICATION_ERROR(-20115, 'Malformed Contacts RESTRICTED_FIELDS_JSON (expected JSON array)');
                    END IF;
                    fields := TREAT(elem AS JSON_ARRAY_T);
                    FOR i IN 0 .. fields.get_size()-1 LOOP
                        token := fields.get(i);
                        IF NOT token.is_string() THEN
                            RAISE_APPLICATION_ERROR(-20115, 'Contacts RESTRICTED_FIELDS_JSON entries must be strings');
                        END IF;
                        original := fields.get_string(i);
                        replacement := map_fls_field(res, original);
                        IF original <> replacement THEN
                            fields.put(i, replacement, TRUE);
                            changed := TRUE;
                        END IF;
                    END LOOP;
                    IF NOT changed THEN RETURN NULL; END IF;
                    result_value := fields.to_string();
                    IF LENGTHB(result_value) > 2000
                        OR UTL_RAW.LENGTH(UTL_I18N.STRING_TO_RAW(result_value, 'AL32UTF8')) > 2000 THEN
                        RAISE_APPLICATION_ERROR(-20117, 'Updated Contacts RESTRICTED_FIELDS_JSON exceeds 2000 bytes');
                    END IF;
                    RETURN result_value;
                END;

                PROCEDURE check_feature(v VARCHAR2) IS
                    kv VARCHAR2(32767);
                BEGIN
                    IF v IS NULL THEN RETURN; END IF;
                    kv := normalized(v);
                    IF (kv LIKE LOWER(src_mod||'.%') OR kv LIKE LOWER(dst_mod||'.%'))
                        AND map_feature(v) IS NULL THEN
                        RAISE_APPLICATION_ERROR(-20101, 'Occupied or noncanonical Contacts feature');
                    END IF;
                END;

                FUNCTION map_code_checked(v VARCHAR2, bare BOOLEAN) RETURN VARCHAR2 IS
                    kv VARCHAR2(32767);
                    rk VARCHAR2(32767);
                    mapped_val VARCHAR2(32767);
                BEGIN
                    IF v IS NULL THEN RETURN NULL; END IF;
                    kv := normalized(v);
                    rk := SUBSTR(kv, 1, INSTR(kv||'.', '.') - 1);
                    IF rk IN ({{allResLower}}) THEN
                        IF bare AND map_res(v) IS NOT NULL THEN
                            RETURN map_res(v);
                        END IF;
                        mapped_val := map_code_exact(v);
                        IF mapped_val IS NOT NULL THEN
                            RETURN mapped_val;
                        END IF;
                        RAISE_APPLICATION_ERROR(-20103, 'Contacts grant destination occupied or unrecognized scope');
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
                        replacement := map_code_checked(original, FALSE);
                        IF original <> replacement THEN
                            scopes.put(i, replacement, TRUE);
                            changed := TRUE;
                        END IF;
                    END LOOP;
                    IF NOT changed THEN RETURN NULL; END IF;
                    result_value := scopes.to_string();
                    IF LENGTHB(result_value) > 2000 THEN
                        RAISE_APPLICATION_ERROR(-20106, 'Updated Contacts scopes exceed 2000 bytes');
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
                                IF RTRIM(normalized(target), '/') IN ('menu:'||src_dir, 'menu:'||dst_dir) THEN
                                    IF fields(k) <> 'target' OR target <> 'menu:'||src_dir THEN
                                        RAISE_APPLICATION_ERROR(-20109, 'Occupied or noncanonical startup target');
                                    END IF;
                                    entry.put('target', 'menu:'||dst_dir);
                                    changed := TRUE;
                                END IF;
                            END IF;
                        END LOOP;
                    END LOOP;
                    IF NOT changed THEN RETURN NULL; END IF;
                    result_value := prefs.to_string();
                    IF LENGTHB(result_value) > 4000
                        OR UTL_RAW.LENGTH(UTL_I18N.STRING_TO_RAW(result_value, 'AL32UTF8')) > 4000 THEN
                        RAISE_APPLICATION_ERROR(-20110, 'Updated startup preferences exceed 4000 bytes');
                    END IF;
                    RETURN result_value;
                END;
            BEGIN
                LOCK TABLE "IDENTITY"."PERMISSIONS", "IDENTITY"."ROLE_PERMISSIONS",
                    "IDENTITY"."USER_GROUP_RESTRICTIONS", "IDENTITY"."MENU_ITEMS",
                    "IDENTITY"."ROLES", "IDENTITY"."WORKSPACES",
                    "IDENTITY"."PERSONAL_ACCESS_TOKENS", "IDENTITY"."USER_DELEGATIONS",
                    "IDENTITY"."USER_PREFERENCES" IN EXCLUSIVE MODE;

                SELECT COUNT(*) INTO conflicts FROM NLS_SESSION_PARAMETERS
                    WHERE PARAMETER IN ('NLS_COMP','NLS_SORT') AND VALUE='BINARY';
                IF conflicts <> 2 THEN
                    RAISE_APPLICATION_ERROR(-20111, 'Grant migration requires binary name comparisons');
                END IF;
                SELECT COUNT(*) INTO conflicts FROM SESSION_PRIVS WHERE PRIVILEGE='EXEMPT ACCESS POLICY';
                IF conflicts = 0 THEN
                    -- Check all VPD policies (including disabled ones) so nothing hides rows without EXEMPT ACCESS POLICY.
                    SELECT COUNT(*) INTO conflicts FROM ALL_POLICIES
                    WHERE OBJECT_OWNER='IDENTITY' AND OBJECT_NAME IN (
                        'PERMISSIONS','ROLE_PERMISSIONS','USER_GROUP_RESTRICTIONS','MENU_ITEMS','ROLES',
                        'WORKSPACES','PERSONAL_ACCESS_TOKENS','USER_DELEGATIONS','USER_PREFERENCES');
                    IF conflicts > 0 OR SYS_CONTEXT('USERENV','SESSION_USER') <> 'IDENTITY' THEN
                        RAISE_APPLICATION_ERROR(-20112, 'Grant migration requires full policy visibility');
                    END IF;
                END IF;

                FOR p IN (SELECT "RESOURCE","ACTION","REQUIRED_MODULE","REQUIRED_FEATURE" FROM "IDENTITY"."PERMISSIONS") LOOP
                    IF normalized(p."RESOURCE") IN ({{allResLower}})
                        AND NOT (map_code_exact(p."RESOURCE"||'.'||p."ACTION") IS NOT NULL AND p."REQUIRED_MODULE" = src_mod) THEN
                        RAISE_APPLICATION_ERROR(-20113, 'Occupied Contacts permission resource, wrong module, or unmapped action');
                    END IF;
                    IF normalized(NVL(p."REQUIRED_MODULE", '')) IN (LOWER(src_mod), LOWER(dst_mod))
                        AND NOT (p."REQUIRED_MODULE" = src_mod
                            AND (map_code_exact(p."RESOURCE"||'.'||p."ACTION") IS NOT NULL
                                OR is_retained_code(p."RESOURCE"||'.'||p."ACTION"))) THEN
                        RAISE_APPLICATION_ERROR(-20113, 'Occupied Contacts REQUIRED_MODULE or unmapped permission');
                    END IF;
                    IF normalized(p."RESOURCE") IN ('contact-points','merge-candidates')
                        AND NOT (is_retained_code(p."RESOURCE"||'.'||p."ACTION") AND p."REQUIRED_MODULE" = src_mod) THEN
                        RAISE_APPLICATION_ERROR(-20113, 'Unexpected module or action for retained Contacts resource');
                    END IF;
                    check_feature(p."REQUIRED_FEATURE");
                END LOOP;

                FOR m IN (SELECT "SLUG","RESOURCE","HREF","FEATURE_FLAG" FROM "IDENTITY"."MENU_ITEMS") LOOP
                    IF normalized(m."SLUG") IN (LOWER(src_group),LOWER(dst_group),LOWER(src_dir),LOWER(dst_dir))
                        AND m."SLUG" NOT IN (src_group, src_dir) THEN
                        RAISE_APPLICATION_ERROR(-20102, 'Occupied or noncanonical Contacts menu slug');
                    END IF;
                    IF m."RESOURCE" IS NOT NULL AND normalized(m."RESOURCE") IN ({{allResLower}})
                        AND map_res(m."RESOURCE") IS NULL THEN
                        RAISE_APPLICATION_ERROR(-20102, 'Occupied or noncanonical Contacts menu resource');
                    END IF;
                    IF m."HREF" IS NOT NULL
                        AND (RTRIM(normalized(m."HREF"), '/') IN ('/'||LOWER(src_ws), '/'||LOWER(dst_ws))
                            OR RTRIM(normalized(m."HREF"), '/') LIKE '/'||LOWER(src_ws)||'/%'
                            OR RTRIM(normalized(m."HREF"), '/') LIKE '/'||LOWER(dst_ws)||'/%')
                        AND m."HREF" NOT IN ('/'||src_ws, src_dir_href)
                        AND NOT (SUBSTR(m."HREF",1,LENGTH('/'||src_ws||'/')) = '/'||src_ws||'/'
                            AND is_legacy_tail(SUBSTR(m."HREF",LENGTH('/'||src_ws||'/')+1))) THEN
                        RAISE_APPLICATION_ERROR(-20102, 'Occupied or unrecognized Contacts menu href');
                    END IF;
                    check_feature(m."FEATURE_FLAG");
                END LOOP;

                FOR r IN (SELECT "DEFAULT_LANDING_TARGET" FROM "IDENTITY"."ROLES") LOOP
                    IF r."DEFAULT_LANDING_TARGET" IS NOT NULL
                        AND RTRIM(normalized(r."DEFAULT_LANDING_TARGET"), '/') IN ('menu:'||LOWER(src_dir), 'menu:'||LOWER(dst_dir))
                        AND r."DEFAULT_LANDING_TARGET" <> 'menu:'||src_dir THEN
                        RAISE_APPLICATION_ERROR(-20102, 'Occupied or noncanonical Contacts role default landing target');
                    END IF;
                END LOOP;

                FOR w IN (SELECT "KEY","HOME_ROUTE","PLATFORM_HOME_ROUTE","REQUIRED_PERMISSION","FEATURE_FLAG"
                    FROM "IDENTITY"."WORKSPACES") LOOP
                    IF normalized(w."KEY") IN (LOWER(src_ws), LOWER(dst_ws)) AND w."KEY" <> src_ws THEN
                        RAISE_APPLICATION_ERROR(-20102, 'Occupied or noncanonical Contacts workspace key');
                    END IF;
                    IF w."HOME_ROUTE" IS NOT NULL
                        AND RTRIM(normalized(w."HOME_ROUTE"), '/') IN ('/'||LOWER(src_ws), '/'||LOWER(dst_ws))
                        AND w."HOME_ROUTE" <> '/'||src_ws THEN
                        RAISE_APPLICATION_ERROR(-20102, 'Occupied or noncanonical Contacts workspace home route');
                    END IF;
                    IF w."PLATFORM_HOME_ROUTE" IS NOT NULL
                        AND RTRIM(normalized(w."PLATFORM_HOME_ROUTE"), '/') IN ('/'||LOWER(src_ws), '/'||LOWER(dst_ws))
                        AND w."PLATFORM_HOME_ROUTE" <> '/'||src_ws THEN
                        RAISE_APPLICATION_ERROR(-20102, 'Occupied or noncanonical Contacts workspace platform home route');
                    END IF;
                    check_feature(w."FEATURE_FLAG");
                    mapped := map_code_checked(w."REQUIRED_PERMISSION", FALSE);
                END LOOP;

                FOR r IN (SELECT "PERMISSION_CODE" FROM "IDENTITY"."USER_GROUP_RESTRICTIONS") LOOP
                    mapped := map_code_checked(r."PERMISSION_CODE", TRUE);
                END LOOP;

                SELECT COUNT(*) INTO conflicts FROM (
                    SELECT 1 FROM "IDENTITY"."PERSONAL_ACCESS_TOKENS" WHERE "SCOPES_JSON" IS NOT JSON STRICT
                    UNION ALL SELECT 1 FROM "IDENTITY"."USER_DELEGATIONS" WHERE "GRANTED_SCOPES_JSON" IS NOT JSON STRICT
                    UNION ALL SELECT 1 FROM "IDENTITY"."USER_GROUP_RESTRICTIONS"
                        WHERE SUBSTR("PERMISSION_CODE", 1, INSTR("PERMISSION_CODE"||'.', '.') - 1) IN ({{flsResList}})
                          AND TRIM("RESTRICTED_FIELDS_JSON") IS NOT NULL
                          AND "RESTRICTED_FIELDS_JSON" IS NOT JSON STRICT
                    UNION ALL SELECT 1 FROM "IDENTITY"."ROLE_PERMISSIONS" rp
                        INNER JOIN "IDENTITY"."PERMISSIONS" p ON p."ID" = rp."PERMISSION_ID"
                        WHERE p."RESOURCE" IN ({{flsResList}})
                          AND TRIM(rp."RESTRICTED_FIELDS_JSON") IS NOT NULL
                          AND rp."RESTRICTED_FIELDS_JSON" IS NOT JSON STRICT
                    UNION ALL SELECT 1 FROM "IDENTITY"."USER_PREFERENCES"
                        WHERE TRIM("STARTUP_PREFERENCES_JSON") IS NOT NULL
                          AND "STARTUP_PREFERENCES_JSON" IS NOT JSON STRICT WITH UNIQUE KEYS
                );
                IF conflicts > 0 THEN
                    RAISE_APPLICATION_ERROR(-20114, 'Invalid JSON or duplicate startup preference keys');
                END IF;

                -- SEC-P03-01: Pass 1 validates every JSON document & byte budget; Pass 2 writes BEFORE resource/code renames.
                FOR pass_number IN 1 .. 2 LOOP
                    FOR g IN (SELECT "ID",
                            SUBSTR("PERMISSION_CODE", 1, INSTR("PERMISSION_CODE"||'.', '.') - 1) AS "RES",
                            "RESTRICTED_FIELDS_JSON"
                        FROM "IDENTITY"."USER_GROUP_RESTRICTIONS"
                        WHERE SUBSTR("PERMISSION_CODE", 1, INSTR("PERMISSION_CODE"||'.', '.') - 1) IN ({{flsResList}})
                          AND TRIM("RESTRICTED_FIELDS_JSON") IS NOT NULL) LOOP
                        mapped := map_fls_array(g."RES", g."RESTRICTED_FIELDS_JSON");
                        IF pass_number = 2 AND mapped IS NOT NULL THEN
                            UPDATE "IDENTITY"."USER_GROUP_RESTRICTIONS" SET "RESTRICTED_FIELDS_JSON"=mapped WHERE "ID"=g."ID";
                        END IF;
                    END LOOP;
                    FOR rp IN (SELECT rp."ID", p."RESOURCE" AS "RES", rp."RESTRICTED_FIELDS_JSON"
                        FROM "IDENTITY"."ROLE_PERMISSIONS" rp
                        INNER JOIN "IDENTITY"."PERMISSIONS" p ON p."ID" = rp."PERMISSION_ID"
                        WHERE p."RESOURCE" IN ({{flsResList}})
                          AND TRIM(rp."RESTRICTED_FIELDS_JSON") IS NOT NULL) LOOP
                        mapped := map_fls_array(rp."RES", rp."RESTRICTED_FIELDS_JSON");
                        IF pass_number = 2 AND mapped IS NOT NULL THEN
                            UPDATE "IDENTITY"."ROLE_PERMISSIONS" SET "RESTRICTED_FIELDS_JSON"=mapped WHERE "ID"=rp."ID";
                        END IF;
                    END LOOP;
                    FOR p IN (SELECT "ID","SCOPES_JSON" FROM "IDENTITY"."PERSONAL_ACCESS_TOKENS") LOOP
                        mapped := map_scopes(p."SCOPES_JSON");
                        IF pass_number = 2 AND mapped IS NOT NULL THEN
                            UPDATE "IDENTITY"."PERSONAL_ACCESS_TOKENS" SET "SCOPES_JSON"=mapped WHERE "ID"=p."ID";
                        END IF;
                    END LOOP;
                    FOR d IN (SELECT "ID","GRANTED_SCOPES_JSON" FROM "IDENTITY"."USER_DELEGATIONS") LOOP
                        mapped := map_scopes(d."GRANTED_SCOPES_JSON");
                        IF pass_number = 2 AND mapped IS NOT NULL THEN
                            UPDATE "IDENTITY"."USER_DELEGATIONS" SET "GRANTED_SCOPES_JSON"=mapped WHERE "ID"=d."ID";
                        END IF;
                    END LOOP;
                    FOR p IN (SELECT "ID","STARTUP_PREFERENCES_JSON" FROM "IDENTITY"."USER_PREFERENCES"
                        WHERE TRIM("STARTUP_PREFERENCES_JSON") IS NOT NULL) LOOP
                        mapped := map_preferences(p."STARTUP_PREFERENCES_JSON");
                        IF pass_number = 2 AND mapped IS NOT NULL THEN
                            UPDATE "IDENTITY"."USER_PREFERENCES" SET "STARTUP_PREFERENCES_JSON"=mapped WHERE "ID"=p."ID";
                        END IF;
                    END LOOP;
                END LOOP;

                UPDATE "IDENTITY"."PERMISSIONS" SET
                    "RESOURCE" = CASE WHEN "RESOURCE"||'.'||"ACTION" IN ({{srcCodeList}})
                        THEN (CASE "RESOURCE" {{resWhen}} ELSE "RESOURCE" END)
                        ELSE "RESOURCE" END,
                    "REQUIRED_MODULE" = CASE WHEN "REQUIRED_MODULE"=src_mod THEN dst_mod ELSE "REQUIRED_MODULE" END,
                    "REQUIRED_FEATURE" = CASE WHEN "REQUIRED_FEATURE" IN ({{srcFeatureList}})
                        THEN (CASE "REQUIRED_FEATURE" {{featureWhen}} ELSE "REQUIRED_FEATURE" END)
                        ELSE "REQUIRED_FEATURE" END
                WHERE "REQUIRED_MODULE"=src_mod
                   OR "RESOURCE"||'.'||"ACTION" IN ({{srcCodeList}})
                   OR "REQUIRED_FEATURE" IN ({{srcFeatureList}});

                UPDATE "IDENTITY"."USER_GROUP_RESTRICTIONS"
                SET "PERMISSION_CODE" = CASE
                    WHEN "PERMISSION_CODE" IN ({{srcResList}}) THEN (CASE "PERMISSION_CODE" {{resWhen}} ELSE "PERMISSION_CODE" END)
                    WHEN "PERMISSION_CODE" IN ({{srcCodeList}}) THEN (CASE "PERMISSION_CODE" {{codeWhen}} ELSE "PERMISSION_CODE" END)
                    ELSE "PERMISSION_CODE" END
                WHERE "PERMISSION_CODE" IN ({{srcResList}})
                   OR "PERMISSION_CODE" IN ({{srcCodeList}});

                UPDATE "IDENTITY"."MENU_ITEMS" SET
                    "SLUG" = CASE WHEN "SLUG"=src_group THEN dst_group WHEN "SLUG"=src_dir THEN dst_dir ELSE "SLUG" END,
                    "RESOURCE" = CASE WHEN "RESOURCE" IN ({{srcResList}})
                        THEN (CASE "RESOURCE" {{resWhen}} ELSE "RESOURCE" END) ELSE "RESOURCE" END,
                    "HREF" = CASE
                        WHEN "HREF"='/'||src_ws THEN '/'||dst_ws
                        WHEN "HREF"=src_dir_href THEN dst_dir_href
                        WHEN SUBSTR("HREF",1,LENGTH('/'||src_ws||'/'))='/'||src_ws||'/'
                            AND SUBSTR("HREF",LENGTH('/'||src_ws||'/')+1) IN ('party-people','party-organizations','party-roles','party-relationships','contact-points','merge-candidates')
                            THEN '/'||dst_ws||SUBSTR("HREF",LENGTH('/'||src_ws)+1)
                        ELSE "HREF" END,
                    "FEATURE_FLAG" = CASE WHEN "FEATURE_FLAG" IN ({{srcFeatureList}})
                        THEN (CASE "FEATURE_FLAG" {{featureWhen}} ELSE "FEATURE_FLAG" END) ELSE "FEATURE_FLAG" END
                WHERE "SLUG" IN (src_group, src_dir)
                   OR "RESOURCE" IN ({{srcResList}})
                   OR "HREF" IN ('/'||src_ws, src_dir_href)
                   OR (SUBSTR("HREF",1,LENGTH('/'||src_ws||'/'))='/'||src_ws||'/'
                       AND SUBSTR("HREF",LENGTH('/'||src_ws||'/')+1) IN ('party-people','party-organizations','party-roles','party-relationships','contact-points','merge-candidates'))
                   OR "FEATURE_FLAG" IN ({{srcFeatureList}});

                UPDATE "IDENTITY"."WORKSPACES" SET
                    "KEY" = CASE WHEN "KEY"=src_ws THEN dst_ws ELSE "KEY" END,
                    "HOME_ROUTE" = CASE WHEN "HOME_ROUTE"='/'||src_ws THEN '/'||dst_ws ELSE "HOME_ROUTE" END,
                    "PLATFORM_HOME_ROUTE" = CASE WHEN "PLATFORM_HOME_ROUTE"='/'||src_ws THEN '/'||dst_ws ELSE "PLATFORM_HOME_ROUTE" END,
                    "FEATURE_FLAG" = CASE WHEN "FEATURE_FLAG" IN ({{srcFeatureList}})
                        THEN (CASE "FEATURE_FLAG" {{featureWhen}} ELSE "FEATURE_FLAG" END) ELSE "FEATURE_FLAG" END,
                    "REQUIRED_PERMISSION" = CASE WHEN "REQUIRED_PERMISSION" IN ({{srcCodeList}})
                        THEN (CASE "REQUIRED_PERMISSION" {{codeWhen}} ELSE "REQUIRED_PERMISSION" END) ELSE "REQUIRED_PERMISSION" END
                WHERE "KEY"=src_ws
                   OR "HOME_ROUTE"='/'||src_ws
                   OR "PLATFORM_HOME_ROUTE"='/'||src_ws
                   OR "FEATURE_FLAG" IN ({{srcFeatureList}})
                   OR "REQUIRED_PERMISSION" IN ({{srcCodeList}});

                UPDATE "IDENTITY"."ROLES" SET "DEFAULT_LANDING_TARGET"='menu:'||dst_dir
                WHERE "DEFAULT_LANDING_TARGET"='menu:'||src_dir;
            END;
            """
        );
    }
}
