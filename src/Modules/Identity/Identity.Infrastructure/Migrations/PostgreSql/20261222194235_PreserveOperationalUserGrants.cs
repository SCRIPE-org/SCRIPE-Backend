using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Identity.Infrastructure.Migrations.PostgreSql;

/// <summary>
/// Move only the approved operational grants after customer namespace evacuation.
/// Grant, membership, workspace entry and override FKs keep their original IDs.
/// </summary>
public partial class PreserveOperationalUserGrants : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder) =>
        Move(
            migrationBuilder,
            "admins",
            "users",
            "Identity.Admins",
            "Identity.Users"
        );

    protected override void Down(MigrationBuilder migrationBuilder) =>
        Move(
            migrationBuilder,
            "users",
            "admins",
            "Identity.Users",
            "Identity.Admins"
        );

    private static void Move(
        MigrationBuilder migrationBuilder,
        string source,
        string destination,
        string oldFeature,
        string newFeature
    )
    {
        if (migrationBuilder.ActiveProvider != "Npgsql.EntityFrameworkCore.PostgreSQL")
            throw new NotSupportedException("Operational user grant reconciliation requires PostgreSQL.");

        // All four inputs are fixed migration constants. Keep checks and writes in
        // the same EF transaction, including soft-deleted grants and restrictions.
        migrationBuilder.Sql(
            $$"""
            LOCK TABLE identity.permissions, identity.user_group_restrictions,
                identity.menu_items, identity.roles, identity.workspaces,
                identity.personal_access_tokens, identity.user_delegations,
                identity.user_preferences IN SHARE ROW EXCLUSIVE MODE;

            DO $operational_user_grants$
            DECLARE
                src constant text := '{{source}}';
                dst constant text := '{{destination}}';
                actions constant text[] := ARRAY[
                    'view','view_details','create','update','delete','assign_roles','reset_password',
                    'bulk_activate','bulk_deactivate','bulk_delete','impersonate','transfer','import','export'
                ];
                retained constant text[] := ARRAY['admins.read','admins.break_glass'];
                source_codes constant text[] := ARRAY(SELECT src || '.' || a FROM unnest(actions) a);
                feature_suffixes constant text[] := ARRAY['Enabled','MaxPerTenant','Transfer.Enabled','ResetPassword.Enabled'];
                old_features constant text[] := ARRAY(SELECT '{{oldFeature}}.' || x FROM unnest(feature_suffixes) x);
                item record;
                rewritten text;
            BEGIN
                IF EXISTS (
                    SELECT 1 FROM unnest(ARRAY[
                        'permissions','user_group_restrictions','menu_items','roles',
                        'workspaces','personal_access_tokens','user_delegations','user_preferences'
                    ]) AS t(name) WHERE row_security_active(('identity.' || t.name)::regclass)
                ) THEN
                    RAISE EXCEPTION 'Grant reconciliation requires full migration visibility';
                END IF;

                -- Normalize only for detection. Reject ambiguous values rather
                -- than granting them access by silently changing their spelling.
                IF EXISTS (
                    WITH permission_keys AS (
                        SELECT resource, action,
                               lower(regexp_replace(resource, '[[:space:]]', '', 'g')) AS normalized
                        FROM identity.permissions
                    )
                    SELECT 1 FROM permission_keys
                    WHERE normalized IN (src, dst)
                      AND (resource || '.' || action = ANY(retained)) IS NOT TRUE
                      AND (resource = src AND action = ANY(actions)) IS NOT TRUE
                ) THEN
                    RAISE EXCEPTION 'Operational user permission destination occupied or source action unmapped';
                END IF;

                IF EXISTS (
                    WITH features(code) AS (
                        SELECT required_feature FROM identity.permissions
                        UNION ALL SELECT feature_flag FROM identity.menu_items
                        UNION ALL SELECT feature_flag FROM identity.workspaces
                    )
                    SELECT 1 FROM features
                    WHERE lower(regexp_replace(code, '[[:space:]]', '', 'g')) LIKE ANY (
                        ARRAY[lower('{{oldFeature}}.%'), lower('{{newFeature}}.%')]
                    ) AND code <> ALL(old_features)
                ) THEN
                    RAISE EXCEPTION 'Operational user feature destination occupied or noncanonical source';
                END IF;

                IF EXISTS (
                    WITH navigation(token, prefix) AS (
                        SELECT slug, '' FROM identity.menu_items
                        UNION ALL SELECT resource, '' FROM identity.menu_items
                        UNION ALL SELECT href, '/' FROM identity.menu_items
                        UNION ALL SELECT default_landing_target, 'menu:' FROM identity.roles
                        UNION ALL SELECT home_route, '/' FROM identity.workspaces
                        UNION ALL SELECT platform_home_route, '/' FROM identity.workspaces
                    )
                    SELECT 1 FROM navigation
                    WHERE rtrim(lower(regexp_replace(token, '[[:space:]]', '', 'g')), '/')
                          IN (prefix || src, prefix || dst)
                      AND token <> prefix || src
                ) THEN
                    RAISE EXCEPTION 'Operational user navigation destination occupied or noncanonical source';
                END IF;

                -- Restrictions can hold a bare resource or a full permission.
                -- PATs and delegations hold arrays of exact permission codes.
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
                    WHERE lower(split_part(regexp_replace(code, '[[:space:]]', '', 'g'), '.', 1)) IN (src, dst)
                      AND code <> ALL(retained)
                      AND NOT (bare AND code = src)
                      AND code <> ALL(source_codes)
                ) THEN
                    RAISE EXCEPTION 'Operational user grant destination occupied or unrecognized scope';
                END IF;

                -- Reject non-string scope entries instead of normalizing unrelated
                -- JSON values into strings while reconstructing a grant list.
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

                -- Compute the exact compact representation before touching grants.
                -- The two source columns are varchar(2000), not unbounded JSON.
                IF EXISTS (
                    WITH lists(kind, id, payload) AS (
                        SELECT 'pat', id, scopes_json FROM identity.personal_access_tokens
                        UNION ALL SELECT 'delegation', id, granted_scopes_json FROM identity.user_delegations
                    ), mapped AS (
                        SELECT kind, id, pos, code = ANY(source_codes) AS changed,
                               CASE WHEN code = ANY(source_codes)
                                    THEN dst || substr(code, length(src) + 1) ELSE code END AS mapped_code
                        FROM lists CROSS JOIN LATERAL
                             jsonb_array_elements_text(payload::jsonb) WITH ORDINALITY AS s(code, pos)
                    )
                    SELECT 1 FROM mapped GROUP BY kind, id
                    HAVING bool_or(changed) AND length(
                        '[' || string_agg(to_jsonb(mapped_code)::text, ',' ORDER BY pos) || ']'
                    ) > 2000
                ) THEN
                    RAISE EXCEPTION 'Updated operational scopes exceed 2000 characters';
                END IF;

                -- PostgreSQL 14 supports json_each but not IS JSON WITH UNIQUE KEYS.
                -- Inspect raw JSON recursively before jsonb can discard duplicate keys.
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

                -- Preserve context keys, timestamps and metadata. Never evict a
                -- preference to make a longer target fit the application budget.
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
                              IN ('menu:' || src, 'menu:' || dst)
                          AND (field.key <> 'target' OR field.value <> 'menu:' || src)
                    ) THEN
                        RAISE EXCEPTION 'Operational user startup preference destination occupied';
                    END IF;
                    IF EXISTS (SELECT 1 FROM jsonb_each(item.data)
                               WHERE value->>'target' = 'menu:' || src) THEN
                        SELECT jsonb_object_agg(key, CASE WHEN value->>'target' = 'menu:' || src
                            THEN jsonb_set(value, '{target}', to_jsonb('menu:' || dst))
                            ELSE value END)::text INTO rewritten FROM jsonb_each(item.data);
                        IF octet_length(rewritten) > 4000 THEN
                            RAISE EXCEPTION 'Updated startup preferences exceed 4000 bytes';
                        END IF;
                        UPDATE identity.user_preferences SET startup_preferences_json = rewritten
                        WHERE id = item.id;
                    END IF;
                END LOOP;

                UPDATE identity.permissions
                SET resource = CASE WHEN resource = src AND action = ANY(actions) THEN dst ELSE resource END,
                    required_feature = CASE WHEN required_feature = ANY(old_features)
                        THEN '{{newFeature}}' || substr(required_feature, length('{{oldFeature}}') + 1)
                        ELSE required_feature END
                WHERE (resource = src AND action = ANY(actions))
                   OR required_feature = ANY(old_features);

                UPDATE identity.user_group_restrictions
                SET permission_code = dst || substr(permission_code, length(src) + 1)
                WHERE permission_code = src OR permission_code = ANY(source_codes);

                UPDATE identity.menu_items
                SET feature_flag = CASE WHEN feature_flag = ANY(old_features)
                        THEN '{{newFeature}}' || substr(feature_flag, length('{{oldFeature}}') + 1)
                        ELSE feature_flag END,
                    slug = CASE WHEN slug = src THEN dst ELSE slug END,
                    resource = CASE WHEN resource = src THEN dst ELSE resource END,
                    href = CASE WHEN href = '/' || src THEN '/' || dst ELSE href END
                WHERE slug = src OR resource = src OR href = '/' || src
                   OR feature_flag = ANY(old_features);

                UPDATE identity.workspaces
                SET feature_flag = CASE WHEN feature_flag = ANY(old_features)
                        THEN '{{newFeature}}' || substr(feature_flag, length('{{oldFeature}}') + 1)
                        ELSE feature_flag END,
                    home_route = CASE WHEN home_route = '/' || src THEN '/' || dst ELSE home_route END,
                    platform_home_route = CASE WHEN platform_home_route = '/' || src THEN '/' || dst ELSE platform_home_route END,
                    required_permission = CASE WHEN required_permission = ANY(source_codes)
                        THEN dst || substr(required_permission, length(src) + 1) ELSE required_permission END
                WHERE home_route = '/' || src OR platform_home_route = '/' || src
                   OR required_permission = ANY(source_codes)
                   OR feature_flag = ANY(old_features);

                UPDATE identity.roles SET default_landing_target = 'menu:' || dst
                WHERE default_landing_target = 'menu:' || src;

                UPDATE identity.personal_access_tokens AS pat
                SET scopes_json = (
                    SELECT '[' || string_agg(to_jsonb(CASE WHEN code = ANY(source_codes)
                        THEN dst || substr(code, length(src) + 1) ELSE code END)::text, ',' ORDER BY pos) || ']'
                    FROM jsonb_array_elements_text(pat.scopes_json::jsonb) WITH ORDINALITY AS s(code, pos)
                )
                WHERE EXISTS (SELECT 1 FROM jsonb_array_elements_text(pat.scopes_json::jsonb) AS s(code)
                              WHERE code = ANY(source_codes));

                UPDATE identity.user_delegations AS delegation
                SET granted_scopes_json = (
                    SELECT '[' || string_agg(to_jsonb(CASE WHEN code = ANY(source_codes)
                        THEN dst || substr(code, length(src) + 1) ELSE code END)::text, ',' ORDER BY pos) || ']'
                    FROM jsonb_array_elements_text(delegation.granted_scopes_json::jsonb)
                        WITH ORDINALITY AS s(code, pos)
                )
                WHERE EXISTS (SELECT 1 FROM jsonb_array_elements_text(delegation.granted_scopes_json::jsonb) AS s(code)
                              WHERE code = ANY(source_codes));
            END;
            $operational_user_grants$;
            """
        );
    }
}
