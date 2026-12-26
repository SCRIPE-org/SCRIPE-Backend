using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CustomFields.Infrastructure.Migrations.PostgreSql
{
    /// <inheritdoc />
    public partial class PreserveContactsCustomFieldsKeys : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder) =>
            Move(migrationBuilder, "PartyKernel", "Contacts", reverse: false);

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder) =>
            Move(migrationBuilder, "Contacts", "PartyKernel", reverse: true);

        private static void Move(
            MigrationBuilder migrationBuilder,
            string sourceModule,
            string targetModule,
            bool reverse
        )
        {
            if (migrationBuilder.ActiveProvider != "Npgsql.EntityFrameworkCore.PostgreSQL")
            {
                throw new System.NotSupportedException("This key migration requires PostgreSQL.");
            }

            var mappingRows = reverse
                ? """
                  ARRAY[
                      ARRAY['contacts.contact', 'party.party', 'contacts', 'parties'],
                      ARRAY['contacts.person', 'party.person', 'person-profiles', 'party-people'],
                      ARRAY['contacts.organization', 'party.organization', 'organization-profiles', 'party-organizations'],
                      ARRAY['contacts.role', 'party.role', 'contact-roles', 'party-roles'],
                      ARRAY['contacts.relationship', 'party.relationship', 'contact-relationships', 'party-relationships'],
                      ARRAY['contacts.contact-point', 'party.contact-point', 'contact-points', 'contact-points'],
                      ARRAY['contacts.merge-candidate', 'party.merge-candidate', 'merge-candidates', 'merge-candidates']
                  ]
                  """
                : """
                  ARRAY[
                      ARRAY['party.party', 'contacts.contact', 'parties', 'contacts'],
                      ARRAY['party.person', 'contacts.person', 'party-people', 'person-profiles'],
                      ARRAY['party.organization', 'contacts.organization', 'party-organizations', 'organization-profiles'],
                      ARRAY['party.role', 'contacts.role', 'party-roles', 'contact-roles'],
                      ARRAY['party.relationship', 'contacts.relationship', 'party-relationships', 'contact-relationships'],
                      ARRAY['party.contact-point', 'contacts.contact-point', 'contact-points', 'contact-points'],
                      ARRAY['party.merge-candidate', 'contacts.merge-candidate', 'merge-candidates', 'merge-candidates']
                  ]
                  """;

            migrationBuilder.Sql(
                $"""
                LOCK TABLE customfields.custom_fields, customfields.custom_field_values, customfields.entity_field_values, customfields.extensible_entity_types, customfields.field_definitions, customfields.field_groups IN SHARE ROW EXCLUSIVE MODE;
                DO $contacts_keys$
                DECLARE
                    key_map CONSTANT text[][] := {mappingRows};
                    i int;
                    src text;
                    dst text;
                    old_res text;
                    new_res text;
                BEGIN
                    IF row_security_active('customfields.custom_fields')
                       OR row_security_active('customfields.custom_field_values')
                       OR row_security_active('customfields.entity_field_values')
                       OR row_security_active('customfields.extensible_entity_types')
                       OR row_security_active('customfields.field_definitions')
                       OR row_security_active('customfields.field_groups') THEN
                        RAISE EXCEPTION 'CustomFields key migration requires complete row visibility';
                    END IF;

                    FOR i IN 1 .. array_length(key_map, 1) LOOP
                        src := key_map[i][1];
                        dst := key_map[i][2];
                        old_res := key_map[i][3];
                        new_res := key_map[i][4];

                        IF EXISTS (
                            SELECT 1 FROM customfields.custom_fields
                            WHERE lower(btrim(entity_type_key, E' \t\r\n\f' || chr(11))) = lower(dst)
                               OR (lower(btrim(entity_type_key, E' \t\r\n\f' || chr(11))) = lower(src) AND entity_type_key <> src)
                               OR lower(btrim(reference_target_entity_type_key, E' \t\r\n\f' || chr(11))) = lower(dst)
                               OR (lower(btrim(reference_target_entity_type_key, E' \t\r\n\f' || chr(11))) = lower(src) AND reference_target_entity_type_key <> src)
                        ) THEN
                            RAISE EXCEPTION 'Occupied destination or invalid source in customfields.custom_fields for %', src;
                        END IF;

                        IF EXISTS (
                            SELECT 1 FROM customfields.custom_field_values
                            WHERE lower(btrim(entity_type_key, E' \t\r\n\f' || chr(11))) = lower(dst)
                               OR (lower(btrim(entity_type_key, E' \t\r\n\f' || chr(11))) = lower(src) AND entity_type_key <> src)
                               OR (entity_type_key = src AND owner_entity_id IS NULL)
                               OR lower(btrim(value_target_entity_type_key, E' \t\r\n\f' || chr(11))) = lower(dst)
                               OR (lower(btrim(value_target_entity_type_key, E' \t\r\n\f' || chr(11))) = lower(src) AND value_target_entity_type_key <> src)
                               OR (value_target_entity_type_key = src AND value_target_entity_id IS NULL)
                        ) THEN
                            RAISE EXCEPTION 'Occupied destination or invalid source in customfields.custom_field_values for %', src;
                        END IF;

                        IF EXISTS (
                            SELECT 1 FROM customfields.entity_field_values
                            WHERE lower(btrim(entity_type_key, E' \t\r\n\f' || chr(11))) = lower(dst)
                               OR (lower(btrim(entity_type_key, E' \t\r\n\f' || chr(11))) = lower(src) AND entity_type_key <> src)
                               OR (entity_type_key = src AND owner_entity_id IS NULL)
                               OR lower(btrim(value_target_entity_type_key, E' \t\r\n\f' || chr(11))) = lower(dst)
                               OR (lower(btrim(value_target_entity_type_key, E' \t\r\n\f' || chr(11))) = lower(src) AND value_target_entity_type_key <> src)
                               OR (value_target_entity_type_key = src AND value_target_entity_id IS NULL)
                        ) THEN
                            RAISE EXCEPTION 'Occupied destination or invalid source in customfields.entity_field_values for %', src;
                        END IF;

                        IF EXISTS (
                            SELECT 1 FROM customfields.extensible_entity_types
                            WHERE lower(btrim(key, E' \t\r\n\f' || chr(11))) = lower(dst)
                               OR (lower(btrim(key, E' \t\r\n\f' || chr(11))) = lower(src) AND key <> src)
                               OR (key = src AND (owning_module IS DISTINCT FROM '{sourceModule}' OR permission_resource IS DISTINCT FROM old_res))
                               OR (permission_resource = old_res AND key IS DISTINCT FROM src)
                               OR (old_res <> new_res AND (
                                   lower(btrim(permission_resource, E' \t\r\n\f' || chr(11))) = lower(new_res)
                                   OR (lower(btrim(permission_resource, E' \t\r\n\f' || chr(11))) = lower(old_res) AND permission_resource <> old_res)
                               ))
                               OR (old_res = new_res AND lower(btrim(permission_resource, E' \t\r\n\f' || chr(11))) = lower(old_res) AND permission_resource <> old_res)
                        ) THEN
                            RAISE EXCEPTION 'Occupied destination or invalid source in customfields.extensible_entity_types for %', src;
                        END IF;

                        IF EXISTS (
                            SELECT 1 FROM customfields.field_definitions
                            WHERE lower(btrim(entity_type_key, E' \t\r\n\f' || chr(11))) = lower(dst)
                               OR (lower(btrim(entity_type_key, E' \t\r\n\f' || chr(11))) = lower(src) AND entity_type_key <> src)
                        ) THEN
                            RAISE EXCEPTION 'Occupied destination or invalid source in customfields.field_definitions for %', src;
                        END IF;

                        IF EXISTS (
                            SELECT 1 FROM customfields.field_groups
                            WHERE lower(btrim(entity_type_key, E' \t\r\n\f' || chr(11))) = lower(dst)
                               OR (lower(btrim(entity_type_key, E' \t\r\n\f' || chr(11))) = lower(src) AND entity_type_key <> src)
                        ) THEN
                            RAISE EXCEPTION 'Occupied destination or invalid source in customfields.field_groups for %', src;
                        END IF;
                    END LOOP;

                    IF EXISTS (
                        SELECT 1 FROM customfields.extensible_entity_types
                        WHERE lower(btrim(owning_module, E' \t\r\n\f' || chr(11))) = lower('{targetModule}')
                           OR (lower(btrim(owning_module, E' \t\r\n\f' || chr(11))) = lower('{sourceModule}') AND owning_module <> '{sourceModule}')
                           OR (owning_module = '{sourceModule}' AND key NOT IN (
                               key_map[1][1], key_map[2][1], key_map[3][1], key_map[4][1],
                               key_map[5][1], key_map[6][1], key_map[7][1]
                           ))
                    ) THEN
                        RAISE EXCEPTION 'Occupied target owning_module or unmapped entity in customfields.extensible_entity_types';
                    END IF;

                    FOR i IN 1 .. array_length(key_map, 1) LOOP
                        src := key_map[i][1];
                        dst := key_map[i][2];
                        old_res := key_map[i][3];
                        new_res := key_map[i][4];

                        UPDATE customfields.custom_fields
                        SET entity_type_key = CASE WHEN entity_type_key = src THEN dst ELSE entity_type_key END,
                            reference_target_entity_type_key = CASE WHEN reference_target_entity_type_key = src THEN dst ELSE reference_target_entity_type_key END
                        WHERE entity_type_key = src OR reference_target_entity_type_key = src;

                        UPDATE customfields.custom_field_values
                        SET entity_type_key = CASE WHEN entity_type_key = src THEN dst ELSE entity_type_key END,
                            value_target_entity_type_key = CASE WHEN value_target_entity_type_key = src THEN dst ELSE value_target_entity_type_key END
                        WHERE entity_type_key = src OR value_target_entity_type_key = src;

                        UPDATE customfields.entity_field_values
                        SET entity_type_key = CASE WHEN entity_type_key = src THEN dst ELSE entity_type_key END,
                            value_target_entity_type_key = CASE WHEN value_target_entity_type_key = src THEN dst ELSE value_target_entity_type_key END
                        WHERE entity_type_key = src OR value_target_entity_type_key = src;

                        UPDATE customfields.extensible_entity_types
                        SET key = dst,
                            owning_module = '{targetModule}',
                            permission_resource = new_res
                        WHERE key = src AND owning_module = '{sourceModule}' AND permission_resource = old_res;

                        UPDATE customfields.field_definitions
                        SET entity_type_key = dst
                        WHERE entity_type_key = src;

                        UPDATE customfields.field_groups
                        SET entity_type_key = dst
                        WHERE entity_type_key = src;
                    END LOOP;
                END;
                $contacts_keys$;
                """
            );
        }
    }
}
