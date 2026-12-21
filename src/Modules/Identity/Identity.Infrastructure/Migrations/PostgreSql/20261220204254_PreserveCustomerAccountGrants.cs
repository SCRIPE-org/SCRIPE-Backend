using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Identity.Infrastructure.Migrations.PostgreSql;

/// <summary>
/// Transfers the customer namespace in place before operational users can reuse it.
/// Grant, membership, workspace entry and override FKs keep their original IDs.
/// </summary>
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
        if (migrationBuilder.ActiveProvider != "Npgsql.EntityFrameworkCore.PostgreSQL")
            throw new NotSupportedException("Customer grant reconciliation requires PostgreSQL.");

        // All four inputs are fixed migration constants. Keep checks and writes in
        // the same EF transaction, including soft-deleted grants and restrictions.
        migrationBuilder.Sql(
            $$"""
            LOCK TABLE identity.permissions, identity.user_group_restrictions,
                identity.menu_items, identity.roles, identity.workspaces,
                identity.personal_access_tokens, identity.admin_delegations,
                identity.admin_preferences IN SHARE ROW EXCLUSIVE MODE;

            DO $customer_grants$
            DECLARE
                src constant text := '{{source}}';
                dst constant text := '{{destination}}';
                actions constant text[] := ARRAY[
                    'view','create','import','export','update','delete',
                    'unlock','reset_password','impersonate','assign_group'
                ];
                item record;
                rewritten text;
            BEGIN
                IF EXISTS (
                    SELECT 1 FROM unnest(ARRAY[
                        'permissions','user_group_restrictions','menu_items','roles',
                        'workspaces','personal_access_tokens','admin_delegations','admin_preferences'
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
                    WHERE normalized = dst
                       OR (normalized = src AND (resource <> src OR action <> ALL(actions)))
                ) THEN
                    RAISE EXCEPTION 'Customer permission destination occupied or source action unmapped';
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
                    ) AND code NOT IN ('{{oldFeature}}.Enabled', '{{oldFeature}}.Unlock.Enabled')
                ) THEN
                    RAISE EXCEPTION 'Customer feature destination occupied or noncanonical source';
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
                    RAISE EXCEPTION 'Customer navigation destination occupied or noncanonical source';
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
                            FROM identity.admin_delegations
                    )
                    SELECT 1 FROM codes
                    WHERE lower(split_part(regexp_replace(code, '[[:space:]]', '', 'g'), '.', 1)) = dst
                       OR (lower(split_part(regexp_replace(code, '[[:space:]]', '', 'g'), '.', 1)) = src
                           AND NOT (bare AND code = src)
                           AND NOT EXISTS (SELECT 1 FROM unnest(actions) AS a WHERE code = src || '.' || a))
                ) THEN
                    RAISE EXCEPTION 'Customer grant destination occupied or unrecognized scope';
                END IF;

                -- Reject non-string scope entries instead of normalizing unrelated
                -- JSON values into strings while reconstructing a grant list.
                IF EXISTS (
                    SELECT 1 FROM (
                        SELECT jsonb_array_elements(scopes_json::jsonb) AS token
                        FROM identity.personal_access_tokens
                        UNION ALL
                        SELECT jsonb_array_elements(granted_scopes_json::jsonb)
                        FROM identity.admin_delegations
                    ) entries WHERE jsonb_typeof(token) <> 'string'
                ) THEN
                    RAISE EXCEPTION 'Malformed permission scope array';
                END IF;

                -- Compute the exact compact representation before touching grants.
                -- The two source columns are varchar(2000), not unbounded JSON.
                IF EXISTS (
                    WITH lists(kind, id, payload) AS (
                        SELECT 'pat', id, scopes_json FROM identity.personal_access_tokens
                        UNION ALL SELECT 'delegation', id, granted_scopes_json FROM identity.admin_delegations
                    ), mapped AS (
                        SELECT kind, id, pos, split_part(code, '.', 1) = src AS changed,
                               CASE WHEN split_part(code, '.', 1) = src
                                    THEN dst || substr(code, length(src) + 1) ELSE code END AS mapped_code
                        FROM lists CROSS JOIN LATERAL
                             jsonb_array_elements_text(payload::jsonb) WITH ORDINALITY AS s(code, pos)
                    )
                    SELECT 1 FROM mapped GROUP BY kind, id
                    HAVING bool_or(changed) AND length(
                        '[' || string_agg(to_jsonb(mapped_code)::text, ',' ORDER BY pos) || ']'
                    ) > 2000
                ) THEN
                    RAISE EXCEPTION 'Updated customer scopes exceed 2000 characters';
                END IF;

                -- Preserve context keys, timestamps and metadata. Never evict a
                -- preference to make a longer target fit the application budget.
                FOR item IN
                    SELECT id, startup_preferences_json::jsonb AS data
                    FROM identity.admin_preferences
                    WHERE nullif(btrim(startup_preferences_json), '') IS NOT NULL
                LOOP
                    IF EXISTS (
                        SELECT 1 FROM jsonb_each(item.data) entry
                        CROSS JOIN LATERAL jsonb_each_text(entry.value) field
                        WHERE lower(regexp_replace(field.key, '[[:space:]]', '', 'g')) = 'target'
                          AND rtrim(lower(regexp_replace(field.value, '[[:space:]]', '', 'g')), '/')
                              IN ('menu:' || src, 'menu:' || dst)
                          AND (field.key <> 'target' OR field.value <> 'menu:' || src)
                    ) THEN
                        RAISE EXCEPTION 'Customer startup preference destination occupied';
                    END IF;
                    IF EXISTS (SELECT 1 FROM jsonb_each(item.data)
                               WHERE value->>'target' = 'menu:' || src) THEN
                        SELECT jsonb_object_agg(key, CASE WHEN value->>'target' = 'menu:' || src
                            THEN jsonb_set(value, '{target}', to_jsonb('menu:' || dst))
                            ELSE value END)::text INTO rewritten FROM jsonb_each(item.data);
                        IF octet_length(rewritten) > 4000 THEN
                            RAISE EXCEPTION 'Updated startup preferences exceed 4000 bytes';
                        END IF;
                        UPDATE identity.admin_preferences SET startup_preferences_json = rewritten
                        WHERE id = item.id;
                    END IF;
                END LOOP;

                UPDATE identity.permissions
                SET resource = CASE WHEN resource = src THEN dst ELSE resource END,
                    required_feature = CASE required_feature
                        WHEN '{{oldFeature}}.Enabled' THEN '{{newFeature}}.Enabled'
                        WHEN '{{oldFeature}}.Unlock.Enabled' THEN '{{newFeature}}.Unlock.Enabled'
                        ELSE required_feature END
                WHERE resource = src
                   OR required_feature IN ('{{oldFeature}}.Enabled', '{{oldFeature}}.Unlock.Enabled');

                UPDATE identity.user_group_restrictions
                SET permission_code = dst || substr(permission_code, length(src) + 1)
                WHERE split_part(permission_code, '.', 1) = src;

                UPDATE identity.menu_items
                SET feature_flag = CASE feature_flag
                        WHEN '{{oldFeature}}.Enabled' THEN '{{newFeature}}.Enabled'
                        WHEN '{{oldFeature}}.Unlock.Enabled' THEN '{{newFeature}}.Unlock.Enabled'
                        ELSE feature_flag END,
                    slug = CASE WHEN slug = src THEN dst ELSE slug END,
                    resource = CASE WHEN resource = src THEN dst ELSE resource END,
                    href = CASE WHEN href = '/' || src THEN '/' || dst ELSE href END
                WHERE slug = src OR resource = src OR href = '/' || src
                   OR feature_flag IN ('{{oldFeature}}.Enabled', '{{oldFeature}}.Unlock.Enabled');

                UPDATE identity.workspaces
                SET feature_flag = CASE feature_flag
                        WHEN '{{oldFeature}}.Enabled' THEN '{{newFeature}}.Enabled'
                        WHEN '{{oldFeature}}.Unlock.Enabled' THEN '{{newFeature}}.Unlock.Enabled'
                        ELSE feature_flag END,
                    home_route = CASE WHEN home_route = '/' || src THEN '/' || dst ELSE home_route END,
                    platform_home_route = CASE WHEN platform_home_route = '/' || src THEN '/' || dst ELSE platform_home_route END,
                    required_permission = CASE WHEN split_part(required_permission, '.', 1) = src
                        THEN dst || substr(required_permission, length(src) + 1) ELSE required_permission END
                WHERE home_route = '/' || src OR platform_home_route = '/' || src
                   OR split_part(required_permission, '.', 1) = src
                   OR feature_flag IN ('{{oldFeature}}.Enabled', '{{oldFeature}}.Unlock.Enabled');

                UPDATE identity.roles SET default_landing_target = 'menu:' || dst
                WHERE default_landing_target = 'menu:' || src;

                UPDATE identity.personal_access_tokens AS pat
                SET scopes_json = (
                    SELECT '[' || string_agg(to_jsonb(CASE WHEN split_part(code, '.', 1) = src
                        THEN dst || substr(code, length(src) + 1) ELSE code END)::text, ',' ORDER BY pos) || ']'
                    FROM jsonb_array_elements_text(pat.scopes_json::jsonb) WITH ORDINALITY AS s(code, pos)
                )
                WHERE EXISTS (SELECT 1 FROM jsonb_array_elements_text(pat.scopes_json::jsonb) AS s(code)
                              WHERE split_part(code, '.', 1) = src);

                UPDATE identity.admin_delegations AS delegation
                SET granted_scopes_json = (
                    SELECT '[' || string_agg(to_jsonb(CASE WHEN split_part(code, '.', 1) = src
                        THEN dst || substr(code, length(src) + 1) ELSE code END)::text, ',' ORDER BY pos) || ']'
                    FROM jsonb_array_elements_text(delegation.granted_scopes_json::jsonb)
                        WITH ORDINALITY AS s(code, pos)
                )
                WHERE EXISTS (SELECT 1 FROM jsonb_array_elements_text(delegation.granted_scopes_json::jsonb) AS s(code)
                              WHERE split_part(code, '.', 1) = src);
            END;
            $customer_grants$;
            """
        );
    }
}
