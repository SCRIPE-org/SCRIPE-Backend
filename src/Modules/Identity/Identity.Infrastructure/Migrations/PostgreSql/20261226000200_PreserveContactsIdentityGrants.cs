using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Identity.Infrastructure.Migrations.PostgreSql;

/// <summary>
/// Reconciles PartyKernel workspace, menu, feature, renamed permission grants, and resource-scoped
/// FLS field tokens (<c>restricted_fields_json</c> on <c>user_group_restrictions</c> and
/// <c>role_permissions</c>) to Contacts in place.
/// Preserves row IDs, grant links, retained contact-points/merge-candidates permissions, and historical
/// audit_logs.module_tag = 'PartyKernel' (D-XMOD).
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
        if (migrationBuilder.ActiveProvider != "Npgsql.EntityFrameworkCore.PostgreSQL")
        {
            throw new NotSupportedException("Contacts grant reconciliation requires PostgreSQL.");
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

        var resMapSql = reverse
            ? """
                ARRAY[
                    ARRAY['contacts', 'parties'],
                    ARRAY['person-profiles', 'party-people'],
                    ARRAY['organization-profiles', 'party-organizations'],
                    ARRAY['contact-roles', 'party-roles'],
                    ARRAY['contact-relationships', 'party-relationships']
                ]
                """
            : """
                ARRAY[
                    ARRAY['parties', 'contacts'],
                    ARRAY['party-people', 'person-profiles'],
                    ARRAY['party-organizations', 'organization-profiles'],
                    ARRAY['party-roles', 'contact-roles'],
                    ARRAY['party-relationships', 'contact-relationships']
                ]
                """;

        var codeMapSql = reverse
            ? """
                ARRAY[
                    ARRAY['contacts.view', 'parties.view'],
                    ARRAY['contacts.create', 'parties.create'],
                    ARRAY['contacts.update', 'parties.update'],
                    ARRAY['contacts.delete', 'parties.delete'],
                    ARRAY['contacts.audit', 'parties.audit'],
                    ARRAY['contacts.import', 'parties.import'],
                    ARRAY['contacts.export', 'parties.export'],
                    ARRAY['person-profiles.view', 'party-people.view'],
                    ARRAY['person-profiles.create', 'party-people.create'],
                    ARRAY['person-profiles.update', 'party-people.update'],
                    ARRAY['person-profiles.delete', 'party-people.delete'],
                    ARRAY['person-profiles.import', 'party-people.import'],
                    ARRAY['person-profiles.export', 'party-people.export'],
                    ARRAY['organization-profiles.view', 'party-organizations.view'],
                    ARRAY['organization-profiles.create', 'party-organizations.create'],
                    ARRAY['organization-profiles.update', 'party-organizations.update'],
                    ARRAY['organization-profiles.delete', 'party-organizations.delete'],
                    ARRAY['organization-profiles.import', 'party-organizations.import'],
                    ARRAY['organization-profiles.export', 'party-organizations.export'],
                    ARRAY['contact-roles.view', 'party-roles.view'],
                    ARRAY['contact-roles.create', 'party-roles.create'],
                    ARRAY['contact-roles.update', 'party-roles.update'],
                    ARRAY['contact-roles.delete', 'party-roles.delete'],
                    ARRAY['contact-relationships.view', 'party-relationships.view'],
                    ARRAY['contact-relationships.create', 'party-relationships.create'],
                    ARRAY['contact-relationships.update', 'party-relationships.update'],
                    ARRAY['contact-relationships.delete', 'party-relationships.delete']
                ]
                """
            : """
                ARRAY[
                    ARRAY['parties.view', 'contacts.view'],
                    ARRAY['parties.create', 'contacts.create'],
                    ARRAY['parties.update', 'contacts.update'],
                    ARRAY['parties.delete', 'contacts.delete'],
                    ARRAY['parties.audit', 'contacts.audit'],
                    ARRAY['parties.import', 'contacts.import'],
                    ARRAY['parties.export', 'contacts.export'],
                    ARRAY['party-people.view', 'person-profiles.view'],
                    ARRAY['party-people.create', 'person-profiles.create'],
                    ARRAY['party-people.update', 'person-profiles.update'],
                    ARRAY['party-people.delete', 'person-profiles.delete'],
                    ARRAY['party-people.import', 'person-profiles.import'],
                    ARRAY['party-people.export', 'person-profiles.export'],
                    ARRAY['party-organizations.view', 'organization-profiles.view'],
                    ARRAY['party-organizations.create', 'organization-profiles.create'],
                    ARRAY['party-organizations.update', 'organization-profiles.update'],
                    ARRAY['party-organizations.delete', 'organization-profiles.delete'],
                    ARRAY['party-organizations.import', 'organization-profiles.import'],
                    ARRAY['party-organizations.export', 'organization-profiles.export'],
                    ARRAY['party-roles.view', 'contact-roles.view'],
                    ARRAY['party-roles.create', 'contact-roles.create'],
                    ARRAY['party-roles.update', 'contact-roles.update'],
                    ARRAY['party-roles.delete', 'contact-roles.delete'],
                    ARRAY['party-relationships.view', 'contact-relationships.view'],
                    ARRAY['party-relationships.create', 'contact-relationships.create'],
                    ARRAY['party-relationships.update', 'contact-relationships.update'],
                    ARRAY['party-relationships.delete', 'contact-relationships.delete']
                ]
                """;

        var featureMapSql = reverse
            ? """
                ARRAY[
                    ARRAY['Contacts.Access', 'PartyKernel.Access'],
                    ARRAY['Contacts.Enabled', 'PartyKernel.Enabled'],
                    ARRAY['Contacts.Contacts.MaxPerTenant', 'PartyKernel.Parties.MaxPerTenant'],
                    ARRAY['Contacts.DataImport', 'PartyKernel.DataImport']
                ]
                """
            : """
                ARRAY[
                    ARRAY['PartyKernel.Access', 'Contacts.Access'],
                    ARRAY['PartyKernel.Enabled', 'Contacts.Enabled'],
                    ARRAY['PartyKernel.Parties.MaxPerTenant', 'Contacts.Contacts.MaxPerTenant'],
                    ARRAY['PartyKernel.DataImport', 'Contacts.DataImport']
                ]
                """;

        var flsMapSql = reverse
            ? """
                ARRAY[
                    ARRAY['contacts', 'linkedUserId', 'linkedAdminId'],
                    ARRAY['person-profiles', 'contactId', 'partyId'],
                    ARRAY['organization-profiles', 'contactId', 'partyId'],
                    ARRAY['contact-points', 'contactId', 'partyId'],
                    ARRAY['contact-roles', 'contactId', 'partyId'],
                    ARRAY['contact-relationships', 'sourceContactId', 'sourcePartyId'],
                    ARRAY['contact-relationships', 'targetContactId', 'targetPartyId'],
                    ARRAY['merge-candidates', 'primaryContactId', 'primaryPartyId'],
                    ARRAY['merge-candidates', 'duplicateContactId', 'duplicatePartyId']
                ]
                """
            : """
                ARRAY[
                    ARRAY['parties', 'linkedAdminId', 'linkedUserId'],
                    ARRAY['party-people', 'partyId', 'contactId'],
                    ARRAY['party-organizations', 'partyId', 'contactId'],
                    ARRAY['contact-points', 'partyId', 'contactId'],
                    ARRAY['party-roles', 'partyId', 'contactId'],
                    ARRAY['party-relationships', 'sourcePartyId', 'sourceContactId'],
                    ARRAY['party-relationships', 'targetPartyId', 'targetContactId'],
                    ARRAY['merge-candidates', 'primaryPartyId', 'primaryContactId'],
                    ARRAY['merge-candidates', 'duplicatePartyId', 'duplicateContactId']
                ]
                """;

        migrationBuilder.Sql(
            $$"""
            LOCK TABLE identity.permissions, identity.role_permissions,
                identity.user_group_restrictions, identity.menu_items,
                identity.roles, identity.workspaces,
                identity.personal_access_tokens, identity.user_delegations,
                identity.user_preferences IN SHARE ROW EXCLUSIVE MODE;

            DO $contacts_grants$
            DECLARE
                src_mod constant text := '{{srcMod}}';
                dst_mod constant text := '{{dstMod}}';
                src_ws constant text := '{{srcWs}}';
                dst_ws constant text := '{{dstWs}}';
                src_group constant text := '{{srcGroupSlug}}';
                dst_group constant text := '{{dstGroupSlug}}';
                src_dir constant text := '{{srcDirSlug}}';
                dst_dir constant text := '{{dstDirSlug}}';
                src_dir_href constant text := '{{srcDirHref}}';
                dst_dir_href constant text := '{{dstDirHref}}';
                res_map constant text[][] := {{resMapSql}};
                code_map constant text[][] := {{codeMapSql}};
                feature_map constant text[][] := {{featureMapSql}};
                fls_map constant text[][] := {{flsMapSql}};
                retained_codes constant text[] := ARRAY[
                    'contact-points.view','contact-points.create','contact-points.update',
                    'contact-points.delete','contact-points.import','contact-points.export',
                    'merge-candidates.view','merge-candidates.create','merge-candidates.update',
                    'merge-candidates.delete'
                ];
                retained_res constant text[] := ARRAY['contact-points','merge-candidates'];
                legacy_tails constant text[] := ARRAY[
                    'party-people','party-organizations','party-roles',
                    'party-relationships','contact-points','merge-candidates'
                ];
                src_res constant text[] := ARRAY(SELECT res_map[g][1] FROM generate_subscripts(res_map, 1) g);
                dst_res constant text[] := ARRAY(SELECT res_map[g][2] FROM generate_subscripts(res_map, 1) g);
                src_codes constant text[] := ARRAY(SELECT code_map[g][1] FROM generate_subscripts(code_map, 1) g);
                src_features constant text[] := ARRAY(SELECT feature_map[g][1] FROM generate_subscripts(feature_map, 1) g);
                dst_features constant text[] := ARRAY(SELECT feature_map[g][2] FROM generate_subscripts(feature_map, 1) g);
                fls_res constant text[] := ARRAY(SELECT DISTINCT fls_map[g][1] FROM generate_subscripts(fls_map, 1) g);
                item record;
                rewritten text;
                i int;
            BEGIN
                IF EXISTS (
                    SELECT 1 FROM unnest(ARRAY[
                        'permissions','role_permissions','user_group_restrictions','menu_items','roles',
                        'workspaces','personal_access_tokens','user_delegations','user_preferences'
                    ]) AS t(name) WHERE row_security_active(('identity.' || t.name)::regclass)
                ) THEN
                    RAISE EXCEPTION 'Contacts grant reconciliation requires full migration visibility';
                END IF;

                IF EXISTS (
                    WITH permission_keys AS (
                        SELECT resource, action, required_module,
                               lower(regexp_replace(resource, '[[:space:]]', '', 'g')) AS norm_res,
                               lower(regexp_replace(coalesce(required_module, ''), '[[:space:]]', '', 'g')) AS norm_mod
                        FROM identity.permissions
                    )
                    SELECT 1 FROM permission_keys
                    WHERE (norm_res = ANY(ARRAY(SELECT lower(x) FROM unnest(src_res || dst_res) x))
                           AND NOT (resource || '.' || action = ANY(src_codes) AND required_module = src_mod))
                       OR (norm_mod IN (lower(src_mod), lower(dst_mod))
                           AND NOT (required_module = src_mod
                                    AND (resource || '.' || action = ANY(src_codes)
                                         OR resource || '.' || action = ANY(retained_codes))))
                       OR (norm_res = ANY(retained_res)
                           AND NOT (resource || '.' || action = ANY(retained_codes) AND required_module = src_mod))
                ) THEN
                    RAISE EXCEPTION 'Contacts permission destination occupied, wrong module, or unmapped action';
                END IF;

                IF EXISTS (
                    WITH features(code) AS (
                        SELECT required_feature FROM identity.permissions
                        UNION ALL SELECT feature_flag FROM identity.menu_items
                        UNION ALL SELECT feature_flag FROM identity.workspaces
                    )
                    SELECT 1 FROM features
                    WHERE code IS NOT NULL
                      AND lower(regexp_replace(code, '[[:space:]]', '', 'g'))
                          LIKE ANY (ARRAY[lower(src_mod || '.%'), lower(dst_mod || '.%')])
                      AND code <> ALL(src_features)
                ) THEN
                    RAISE EXCEPTION 'Contacts feature destination occupied or noncanonical source';
                END IF;

                IF EXISTS (
                    SELECT 1 FROM identity.workspaces
                    WHERE lower(regexp_replace(key, '[[:space:]]', '', 'g')) IN (lower(src_ws), lower(dst_ws))
                      AND key <> src_ws
                ) THEN
                    RAISE EXCEPTION 'Contacts workspace destination occupied or noncanonical key';
                END IF;

                IF EXISTS (
                    WITH routes(token) AS (
                        SELECT home_route FROM identity.workspaces
                        UNION ALL SELECT platform_home_route FROM identity.workspaces
                    )
                    SELECT 1 FROM routes
                    WHERE token IS NOT NULL
                      AND rtrim(lower(regexp_replace(token, '[[:space:]]', '', 'g')), '/')
                          IN ('/' || src_ws, '/' || dst_ws)
                      AND token <> '/' || src_ws
                ) THEN
                    RAISE EXCEPTION 'Contacts workspace route destination occupied or noncanonical';
                END IF;

                IF EXISTS (
                    SELECT 1 FROM identity.menu_items
                    WHERE lower(regexp_replace(slug, '[[:space:]]', '', 'g'))
                          IN (lower(src_group), lower(dst_group), lower(src_dir), lower(dst_dir))
                      AND slug NOT IN (src_group, src_dir)
                ) THEN
                    RAISE EXCEPTION 'Contacts menu slug destination occupied or noncanonical';
                END IF;

                IF EXISTS (
                    SELECT 1 FROM identity.menu_items
                    WHERE resource IS NOT NULL
                      AND lower(regexp_replace(resource, '[[:space:]]', '', 'g'))
                          = ANY(ARRAY(SELECT lower(x) FROM unnest(src_res || dst_res) x))
                      AND resource <> ALL(src_res)
                ) THEN
                    RAISE EXCEPTION 'Contacts menu resource destination occupied or noncanonical';
                END IF;

                IF EXISTS (
                    SELECT 1 FROM identity.menu_items
                    WHERE href IS NOT NULL
                      AND (
                          rtrim(lower(regexp_replace(href, '[[:space:]]', '', 'g')), '/') IN ('/' || src_ws, '/' || dst_ws)
                          OR rtrim(lower(regexp_replace(href, '[[:space:]]', '', 'g')), '/') LIKE '/' || src_ws || '/%'
                          OR rtrim(lower(regexp_replace(href, '[[:space:]]', '', 'g')), '/') LIKE '/' || dst_ws || '/%'
                      )
                      AND href NOT IN ('/' || src_ws, src_dir_href)
                      AND href <> ALL(ARRAY(SELECT '/' || src_ws || '/' || t FROM unnest(legacy_tails) t))
                ) THEN
                    RAISE EXCEPTION 'Contacts menu href destination occupied or unrecognized route';
                END IF;

                IF EXISTS (
                    SELECT 1 FROM identity.roles
                    WHERE default_landing_target IS NOT NULL
                      AND rtrim(lower(regexp_replace(default_landing_target, '[[:space:]]', '', 'g')), '/')
                          IN ('menu:' || src_dir, 'menu:' || dst_dir)
                      AND default_landing_target <> 'menu:' || src_dir
                ) THEN
                    RAISE EXCEPTION 'Contacts role default_landing_target destination occupied or noncanonical';
                END IF;

                IF EXISTS (
                    WITH codes(code, bare) AS (
                        SELECT permission_code, true FROM identity.user_group_restrictions
                        UNION ALL SELECT required_permission, false FROM identity.workspaces
                        UNION ALL SELECT jsonb_array_elements_text(scopes_json::jsonb), false
                            FROM identity.personal_access_tokens
                        UNION ALL SELECT jsonb_array_elements_text(granted_scopes_json::jsonb), false
                            FROM identity.user_delegations
                    )
                    SELECT 1 FROM codes
                    WHERE code IS NOT NULL
                      AND lower(split_part(regexp_replace(code, '[[:space:]]', '', 'g'), '.', 1))
                          = ANY(ARRAY(SELECT lower(x) FROM unnest(src_res || dst_res) x))
                      AND NOT (bare AND code = ANY(src_res))
                      AND code <> ALL(src_codes)
                ) THEN
                    RAISE EXCEPTION 'Contacts grant destination occupied or unrecognized scope';
                END IF;

                IF EXISTS (
                    SELECT 1 FROM (
                        SELECT jsonb_array_elements(scopes_json::jsonb) AS token
                        FROM identity.personal_access_tokens
                        UNION ALL
                        SELECT jsonb_array_elements(granted_scopes_json::jsonb)
                        FROM identity.user_delegations
                    ) entries WHERE jsonb_typeof(token) <> 'string'
                ) THEN
                    RAISE EXCEPTION 'Malformed permission scope array';
                END IF;

                IF EXISTS (
                    WITH code_lookup AS (
                        SELECT code_map[g][1] AS old_code, code_map[g][2] AS new_code
                        FROM generate_subscripts(code_map, 1) g
                    ), lists(kind, id, payload) AS (
                        SELECT 'pat', id, scopes_json FROM identity.personal_access_tokens
                        UNION ALL SELECT 'delegation', id, granted_scopes_json FROM identity.user_delegations
                    ), mapped AS (
                        SELECT l.kind, l.id, s.pos, cl.new_code IS NOT NULL AS changed,
                               coalesce(cl.new_code, s.code) AS mapped_code
                        FROM lists l
                        CROSS JOIN LATERAL jsonb_array_elements_text(l.payload::jsonb) WITH ORDINALITY AS s(code, pos)
                        LEFT JOIN code_lookup cl ON cl.old_code = s.code
                    )
                    SELECT 1 FROM mapped GROUP BY kind, id
                    HAVING bool_or(changed) AND length(
                        '[' || string_agg(to_jsonb(mapped_code)::text, ',' ORDER BY pos) || ']'
                    ) > 2000
                ) THEN
                    RAISE EXCEPTION 'Updated Contacts scopes exceed 2000 characters';
                END IF;

                -- SEC-P03-01: Validate resource-scoped FLS restricted_fields_json on user_group_restrictions
                -- and nullable role_permissions BEFORE permissions.resource / permission_code are rewritten.
                IF EXISTS (
                    SELECT 1 FROM (
                        SELECT 'ugr' AS kind, ugr.id, ugr.restricted_fields_json AS payload
                        FROM identity.user_group_restrictions ugr
                        WHERE split_part(ugr.permission_code, '.', 1) = ANY(fls_res)
                          AND nullif(btrim(ugr.restricted_fields_json), '') IS NOT NULL
                        UNION ALL
                        SELECT 'rp' AS kind, rp.id, rp.restricted_fields_json AS payload
                        FROM identity.role_permissions rp
                        INNER JOIN identity.permissions p ON p.id = rp.permission_id
                        WHERE p.resource = ANY(fls_res)
                          AND nullif(btrim(rp.restricted_fields_json), '') IS NOT NULL
                    ) fls_rows
                    WHERE jsonb_typeof(fls_rows.payload::jsonb) <> 'array'
                ) THEN
                    RAISE EXCEPTION 'Malformed Contacts restricted_fields_json (expected JSON array)';
                END IF;

                IF EXISTS (
                    WITH fls_rows(kind, id, res, payload) AS (
                        SELECT 'ugr', ugr.id, split_part(ugr.permission_code, '.', 1), ugr.restricted_fields_json
                        FROM identity.user_group_restrictions ugr
                        WHERE split_part(ugr.permission_code, '.', 1) = ANY(fls_res)
                          AND nullif(btrim(ugr.restricted_fields_json), '') IS NOT NULL
                        UNION ALL
                        SELECT 'rp', rp.id, p.resource, rp.restricted_fields_json
                        FROM identity.role_permissions rp
                        INNER JOIN identity.permissions p ON p.id = rp.permission_id
                        WHERE p.resource = ANY(fls_res)
                          AND nullif(btrim(rp.restricted_fields_json), '') IS NOT NULL
                    )
                    SELECT 1 FROM fls_rows r
                    CROSS JOIN LATERAL jsonb_array_elements(r.payload::jsonb) AS e(token)
                    WHERE jsonb_typeof(e.token) <> 'string'
                ) THEN
                    RAISE EXCEPTION 'Contacts restricted_fields_json entries must be strings';
                END IF;

                IF EXISTS (
                    WITH fls_lookup AS (
                        SELECT fls_map[g][1] AS res, fls_map[g][2] AS old_field, fls_map[g][3] AS new_field
                        FROM generate_subscripts(fls_map, 1) g
                    ), fls_rows(kind, id, res, payload) AS (
                        SELECT 'ugr', ugr.id, split_part(ugr.permission_code, '.', 1), ugr.restricted_fields_json
                        FROM identity.user_group_restrictions ugr
                        WHERE split_part(ugr.permission_code, '.', 1) = ANY(fls_res)
                          AND nullif(btrim(ugr.restricted_fields_json), '') IS NOT NULL
                        UNION ALL
                        SELECT 'rp', rp.id, p.resource, rp.restricted_fields_json
                        FROM identity.role_permissions rp
                        INNER JOIN identity.permissions p ON p.id = rp.permission_id
                        WHERE p.resource = ANY(fls_res)
                          AND nullif(btrim(rp.restricted_fields_json), '') IS NOT NULL
                    )
                    SELECT 1 FROM fls_rows r
                    CROSS JOIN LATERAL jsonb_array_elements_text(r.payload::jsonb) AS e(field_name)
                    INNER JOIN fls_lookup fl ON fl.res = r.res
                    WHERE lower(regexp_replace(e.field_name, '[[:space:]]', '', 'g')) = lower(fl.new_field)
                       OR (lower(regexp_replace(e.field_name, '[[:space:]]', '', 'g')) = lower(fl.old_field)
                           AND e.field_name <> fl.old_field)
                ) THEN
                    RAISE EXCEPTION 'Occupied destination or noncanonical field in Contacts restricted_fields_json';
                END IF;

                IF EXISTS (
                    WITH fls_lookup AS (
                        SELECT fls_map[g][1] AS res, fls_map[g][2] AS old_field, fls_map[g][3] AS new_field
                        FROM generate_subscripts(fls_map, 1) g
                    ), fls_rows(kind, id, res, payload) AS (
                        SELECT 'ugr', ugr.id, split_part(ugr.permission_code, '.', 1), ugr.restricted_fields_json
                        FROM identity.user_group_restrictions ugr
                        WHERE split_part(ugr.permission_code, '.', 1) = ANY(fls_res)
                          AND nullif(btrim(ugr.restricted_fields_json), '') IS NOT NULL
                        UNION ALL
                        SELECT 'rp', rp.id, p.resource, rp.restricted_fields_json
                        FROM identity.role_permissions rp
                        INNER JOIN identity.permissions p ON p.id = rp.permission_id
                        WHERE p.resource = ANY(fls_res)
                          AND nullif(btrim(rp.restricted_fields_json), '') IS NOT NULL
                    ), mapped AS (
                        SELECT r.kind, r.id, e.pos, fl.new_field IS NOT NULL AS changed,
                               coalesce(fl.new_field, e.field_name) AS mapped_field
                        FROM fls_rows r
                        CROSS JOIN LATERAL jsonb_array_elements_text(r.payload::jsonb) WITH ORDINALITY AS e(field_name, pos)
                        LEFT JOIN fls_lookup fl ON fl.res = r.res AND fl.old_field = e.field_name
                    )
                    SELECT 1 FROM mapped GROUP BY kind, id
                    HAVING bool_or(changed) AND length(
                        '[' || string_agg(to_jsonb(mapped_field)::text, ',' ORDER BY pos) || ']'
                    ) > 2000
                ) THEN
                    RAISE EXCEPTION 'Updated Contacts restricted_fields_json exceeds 2000 characters';
                END IF;

                IF EXISTS (
                    WITH RECURSIVE nodes(payload, root) AS (
                        SELECT startup_preferences_json::json, true FROM identity.user_preferences
                        WHERE nullif(btrim(startup_preferences_json), '') IS NOT NULL
                        UNION ALL
                        SELECT child.value, false FROM nodes n
                        CROSS JOIN LATERAL (
                            SELECT value FROM json_each(
                                CASE WHEN json_typeof(n.payload) = 'object' THEN n.payload ELSE '{}'::json END
                            )
                            UNION ALL
                            SELECT value FROM json_array_elements(
                                CASE WHEN json_typeof(n.payload) = 'array' THEN n.payload ELSE '[]'::json END
                            )
                        ) child
                    )
                    SELECT 1 FROM nodes
                    WHERE (root AND json_typeof(payload) <> 'object')
                       OR EXISTS (
                            SELECT 1 FROM json_each(
                                CASE WHEN json_typeof(payload) = 'object' THEN payload ELSE '{}'::json END
                            ) GROUP BY key HAVING count(*) > 1
                       )
                ) THEN
                    RAISE EXCEPTION 'Malformed or duplicate startup preference keys';
                END IF;

                FOR item IN
                    SELECT id, startup_preferences_json::jsonb AS data
                    FROM identity.user_preferences
                    WHERE nullif(btrim(startup_preferences_json), '') IS NOT NULL
                LOOP
                    IF EXISTS (
                        SELECT 1 FROM jsonb_each(item.data) entry
                        CROSS JOIN LATERAL jsonb_each_text(
                            CASE WHEN jsonb_typeof(entry.value) = 'object' THEN entry.value ELSE '{}'::jsonb END
                        ) field
                        WHERE lower(regexp_replace(field.key, '[[:space:]]', '', 'g')) = 'target'
                          AND rtrim(lower(regexp_replace(field.value, '[[:space:]]', '', 'g')), '/')
                              IN ('menu:' || src_dir, 'menu:' || dst_dir)
                          AND (field.key <> 'target' OR field.value <> 'menu:' || src_dir)
                    ) THEN
                        RAISE EXCEPTION 'Contacts startup preference destination occupied';
                    END IF;
                    IF EXISTS (SELECT 1 FROM jsonb_each(item.data)
                               WHERE value->>'target' = 'menu:' || src_dir) THEN
                        SELECT jsonb_object_agg(key, CASE WHEN value->>'target' = 'menu:' || src_dir
                            THEN jsonb_set(value, '{target}', to_jsonb('menu:' || dst_dir))
                            ELSE value END)::text INTO rewritten FROM jsonb_each(item.data);
                        IF octet_length(rewritten) > 4000 THEN
                            RAISE EXCEPTION 'Updated startup preferences exceed 4000 bytes';
                        END IF;
                        UPDATE identity.user_preferences SET startup_preferences_json = rewritten
                        WHERE id = item.id;
                    END IF;
                END LOOP;

                -- SEC-P03-01: Rewrite resource-scoped FLS tokens BEFORE renaming permissions.resource / permission_code.
                UPDATE identity.user_group_restrictions AS ugr
                SET restricted_fields_json = (
                    WITH fls_lookup AS (
                        SELECT fls_map[g][1] AS res, fls_map[g][2] AS old_field, fls_map[g][3] AS new_field
                        FROM generate_subscripts(fls_map, 1) g
                    )
                    SELECT '[' || string_agg(to_jsonb(coalesce(fl.new_field, e.field_name))::text, ',' ORDER BY e.pos) || ']'
                    FROM jsonb_array_elements_text(ugr.restricted_fields_json::jsonb) WITH ORDINALITY AS e(field_name, pos)
                    LEFT JOIN fls_lookup fl ON fl.res = split_part(ugr.permission_code, '.', 1) AND fl.old_field = e.field_name
                )
                WHERE split_part(ugr.permission_code, '.', 1) = ANY(fls_res)
                  AND nullif(btrim(ugr.restricted_fields_json), '') IS NOT NULL
                  AND EXISTS (
                      SELECT 1
                      FROM jsonb_array_elements_text(ugr.restricted_fields_json::jsonb) AS e(field_name)
                      INNER JOIN (
                          SELECT fls_map[g][1] AS res, fls_map[g][2] AS old_field
                          FROM generate_subscripts(fls_map, 1) g
                      ) fl ON fl.res = split_part(ugr.permission_code, '.', 1) AND fl.old_field = e.field_name
                  );

                UPDATE identity.role_permissions AS rp
                SET restricted_fields_json = (
                    WITH fls_lookup AS (
                        SELECT fls_map[g][1] AS res, fls_map[g][2] AS old_field, fls_map[g][3] AS new_field
                        FROM generate_subscripts(fls_map, 1) g
                    )
                    SELECT '[' || string_agg(to_jsonb(coalesce(fl.new_field, e.field_name))::text, ',' ORDER BY e.pos) || ']'
                    FROM jsonb_array_elements_text(rp.restricted_fields_json::jsonb) WITH ORDINALITY AS e(field_name, pos)
                    LEFT JOIN fls_lookup fl ON fl.res = p.resource AND fl.old_field = e.field_name
                )
                FROM identity.permissions p
                WHERE p.id = rp.permission_id
                  AND p.resource = ANY(fls_res)
                  AND nullif(btrim(rp.restricted_fields_json), '') IS NOT NULL
                  AND EXISTS (
                      SELECT 1
                      FROM jsonb_array_elements_text(rp.restricted_fields_json::jsonb) AS e(field_name)
                      INNER JOIN (
                          SELECT fls_map[g][1] AS res, fls_map[g][2] AS old_field
                          FROM generate_subscripts(fls_map, 1) g
                      ) fl ON fl.res = p.resource AND fl.old_field = e.field_name
                  );

                UPDATE identity.permissions p
                SET resource = coalesce((
                        SELECT res_map[g][2] FROM generate_subscripts(res_map, 1) g
                        WHERE res_map[g][1] = p.resource AND p.resource || '.' || p.action = ANY(src_codes)
                    ), p.resource),
                    required_module = CASE WHEN p.required_module = src_mod THEN dst_mod ELSE p.required_module END,
                    required_feature = coalesce((
                        SELECT feature_map[g][2] FROM generate_subscripts(feature_map, 1) g
                        WHERE feature_map[g][1] = p.required_feature
                    ), p.required_feature)
                WHERE p.required_module = src_mod
                   OR p.resource || '.' || p.action = ANY(src_codes)
                   OR p.required_feature = ANY(src_features);

                FOR i IN 1 .. array_length(res_map, 1) LOOP
                    UPDATE identity.user_group_restrictions
                    SET permission_code = res_map[i][2]
                    WHERE permission_code = res_map[i][1];
                END LOOP;

                FOR i IN 1 .. array_length(code_map, 1) LOOP
                    UPDATE identity.user_group_restrictions
                    SET permission_code = code_map[i][2]
                    WHERE permission_code = code_map[i][1];
                END LOOP;

                UPDATE identity.menu_items m
                SET slug = CASE
                        WHEN m.slug = src_group THEN dst_group
                        WHEN m.slug = src_dir THEN dst_dir
                        ELSE m.slug END,
                    resource = coalesce((
                        SELECT res_map[g][2] FROM generate_subscripts(res_map, 1) g
                        WHERE res_map[g][1] = m.resource
                    ), m.resource),
                    href = CASE
                        WHEN m.href = '/' || src_ws THEN '/' || dst_ws
                        WHEN m.href = src_dir_href THEN dst_dir_href
                        WHEN m.href = ANY(ARRAY(SELECT '/' || src_ws || '/' || t FROM unnest(legacy_tails) t))
                            THEN '/' || dst_ws || substr(m.href, length('/' || src_ws) + 1)
                        ELSE m.href END,
                    feature_flag = coalesce((
                        SELECT feature_map[g][2] FROM generate_subscripts(feature_map, 1) g
                        WHERE feature_map[g][1] = m.feature_flag
                    ), m.feature_flag)
                WHERE m.slug IN (src_group, src_dir)
                   OR m.resource = ANY(src_res)
                   OR m.href IN ('/' || src_ws, src_dir_href)
                   OR m.href = ANY(ARRAY(SELECT '/' || src_ws || '/' || t FROM unnest(legacy_tails) t))
                   OR m.feature_flag = ANY(src_features);

                UPDATE identity.workspaces w
                SET key = CASE WHEN w.key = src_ws THEN dst_ws ELSE w.key END,
                    home_route = CASE WHEN w.home_route = '/' || src_ws THEN '/' || dst_ws ELSE w.home_route END,
                    platform_home_route = CASE WHEN w.platform_home_route = '/' || src_ws THEN '/' || dst_ws ELSE w.platform_home_route END,
                    feature_flag = coalesce((
                        SELECT feature_map[g][2] FROM generate_subscripts(feature_map, 1) g
                        WHERE feature_map[g][1] = w.feature_flag
                    ), w.feature_flag),
                    required_permission = coalesce((
                        SELECT code_map[g][2] FROM generate_subscripts(code_map, 1) g
                        WHERE code_map[g][1] = w.required_permission
                    ), w.required_permission)
                WHERE w.key = src_ws
                   OR w.home_route = '/' || src_ws
                   OR w.platform_home_route = '/' || src_ws
                   OR w.feature_flag = ANY(src_features)
                   OR w.required_permission = ANY(src_codes);

                UPDATE identity.roles
                SET default_landing_target = 'menu:' || dst_dir
                WHERE default_landing_target = 'menu:' || src_dir;

                UPDATE identity.personal_access_tokens AS pat
                SET scopes_json = (
                    WITH code_lookup AS (
                        SELECT code_map[g][1] AS old_code, code_map[g][2] AS new_code
                        FROM generate_subscripts(code_map, 1) g
                    )
                    SELECT '[' || string_agg(to_jsonb(coalesce(cl.new_code, s.code))::text, ',' ORDER BY s.pos) || ']'
                    FROM jsonb_array_elements_text(pat.scopes_json::jsonb) WITH ORDINALITY AS s(code, pos)
                    LEFT JOIN code_lookup cl ON cl.old_code = s.code
                )
                WHERE EXISTS (
                    SELECT 1 FROM jsonb_array_elements_text(pat.scopes_json::jsonb) AS s(code)
                    WHERE s.code = ANY(src_codes)
                );

                UPDATE identity.user_delegations AS delegation
                SET granted_scopes_json = (
                    WITH code_lookup AS (
                        SELECT code_map[g][1] AS old_code, code_map[g][2] AS new_code
                        FROM generate_subscripts(code_map, 1) g
                    )
                    SELECT '[' || string_agg(to_jsonb(coalesce(cl.new_code, s.code))::text, ',' ORDER BY s.pos) || ']'
                    FROM jsonb_array_elements_text(delegation.granted_scopes_json::jsonb) WITH ORDINALITY AS s(code, pos)
                    LEFT JOIN code_lookup cl ON cl.old_code = s.code
                )
                WHERE EXISTS (
                    SELECT 1 FROM jsonb_array_elements_text(delegation.granted_scopes_json::jsonb) AS s(code)
                    WHERE s.code = ANY(src_codes)
                );
            END;
            $contacts_grants$;
            """
        );
    }
}
