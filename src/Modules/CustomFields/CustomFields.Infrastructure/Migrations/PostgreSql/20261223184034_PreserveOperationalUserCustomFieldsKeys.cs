using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CustomFields.Infrastructure.Migrations.PostgreSql
{
    /// <inheritdoc />
    public partial class PreserveOperationalUserCustomFieldsKeys : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder) =>
            Move(
                migrationBuilder,
                "identity.admin",
                "identity.user",
                "admins",
                "users"
            );

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder) =>
            Move(
                migrationBuilder,
                "identity.user",
                "identity.admin",
                "users",
                "admins"
            );

        private static void Move(
            MigrationBuilder migrationBuilder,
            string source,
            string target,
            string oldResource,
            string newResource
        )
        {
            if (migrationBuilder.ActiveProvider != "Npgsql.EntityFrameworkCore.PostgreSQL")
            {
                throw new System.NotSupportedException("This key migration requires PostgreSQL.");
            }

            // Reserve the entire destination namespace before moving any rows. Otherwise
            // a reverse migration could silently reassign unrelated pre-existing values.
            migrationBuilder.Sql(
                $"""
                LOCK TABLE customfields.custom_fields, customfields.custom_field_values, customfields.entity_field_values, customfields.extensible_entity_types, customfields.field_definitions, customfields.field_groups IN SHARE ROW EXCLUSIVE MODE;
                DO $operational_keys$
                BEGIN
                    IF row_security_active('customfields.custom_fields')
                       OR row_security_active('customfields.custom_field_values')
                       OR row_security_active('customfields.entity_field_values')
                       OR row_security_active('customfields.extensible_entity_types')
                       OR row_security_active('customfields.field_definitions')
                       OR row_security_active('customfields.field_groups') THEN
                        RAISE EXCEPTION 'CustomFields key migration requires complete row visibility';
                    END IF;

                    IF EXISTS (
                        SELECT 1 FROM customfields.custom_fields
                        WHERE lower(btrim(entity_type_key, E' \t\r\n\f' || chr(11))) = lower('{target}')
                           OR (lower(btrim(entity_type_key, E' \t\r\n\f' || chr(11))) = lower('{source}') AND entity_type_key <> '{source}')
                           OR lower(btrim(reference_target_entity_type_key, E' \t\r\n\f' || chr(11))) = lower('{target}')
                           OR (lower(btrim(reference_target_entity_type_key, E' \t\r\n\f' || chr(11))) = lower('{source}') AND reference_target_entity_type_key <> '{source}')
                    ) THEN
                        RAISE EXCEPTION 'Occupied destination or invalid source in customfields.custom_fields';
                    END IF;
                    IF EXISTS (
                        SELECT 1 FROM customfields.custom_field_values
                        WHERE lower(btrim(entity_type_key, E' \t\r\n\f' || chr(11))) = lower('{target}')
                           OR (lower(btrim(entity_type_key, E' \t\r\n\f' || chr(11))) = lower('{source}') AND entity_type_key <> '{source}')
                           OR (entity_type_key = '{source}' AND owner_entity_id IS NULL)
                           OR lower(btrim(value_target_entity_type_key, E' \t\r\n\f' || chr(11))) = lower('{target}')
                           OR (lower(btrim(value_target_entity_type_key, E' \t\r\n\f' || chr(11))) = lower('{source}') AND value_target_entity_type_key <> '{source}')
                           OR (value_target_entity_type_key = '{source}' AND value_target_entity_id IS NULL)
                    ) THEN
                        RAISE EXCEPTION 'Occupied destination or invalid source in customfields.custom_field_values';
                    END IF;
                    IF EXISTS (
                        SELECT 1 FROM customfields.entity_field_values
                        WHERE lower(btrim(entity_type_key, E' \t\r\n\f' || chr(11))) = lower('{target}')
                           OR (lower(btrim(entity_type_key, E' \t\r\n\f' || chr(11))) = lower('{source}') AND entity_type_key <> '{source}')
                           OR (entity_type_key = '{source}' AND owner_entity_id IS NULL)
                           OR lower(btrim(value_target_entity_type_key, E' \t\r\n\f' || chr(11))) = lower('{target}')
                           OR (lower(btrim(value_target_entity_type_key, E' \t\r\n\f' || chr(11))) = lower('{source}') AND value_target_entity_type_key <> '{source}')
                           OR (value_target_entity_type_key = '{source}' AND value_target_entity_id IS NULL)
                    ) THEN
                        RAISE EXCEPTION 'Occupied destination or invalid source in customfields.entity_field_values';
                    END IF;
                    IF EXISTS (
                        SELECT 1 FROM customfields.extensible_entity_types
                        WHERE lower(btrim(key, E' \t\r\n\f' || chr(11))) = lower('{target}')
                           OR (lower(btrim(key, E' \t\r\n\f' || chr(11))) = lower('{source}') AND key <> '{source}')
                           OR (key = '{source}' AND (owning_module IS DISTINCT FROM 'Identity' OR permission_resource IS DISTINCT FROM '{oldResource}'))
                           OR (permission_resource = '{oldResource}' AND key IS DISTINCT FROM '{source}')
                           OR lower(btrim(permission_resource, E' \t\r\n\f' || chr(11))) = lower('{newResource}')
                           OR (lower(btrim(permission_resource, E' \t\r\n\f' || chr(11))) = lower('{oldResource}') AND permission_resource <> '{oldResource}')
                    ) THEN
                        RAISE EXCEPTION 'Occupied destination or invalid source in customfields.extensible_entity_types';
                    END IF;
                    IF EXISTS (
                        SELECT 1 FROM customfields.field_definitions
                        WHERE lower(btrim(entity_type_key, E' \t\r\n\f' || chr(11))) = lower('{target}')
                           OR (lower(btrim(entity_type_key, E' \t\r\n\f' || chr(11))) = lower('{source}') AND entity_type_key <> '{source}')
                    ) THEN
                        RAISE EXCEPTION 'Occupied destination or invalid source in customfields.field_definitions';
                    END IF;
                    IF EXISTS (
                        SELECT 1 FROM customfields.field_groups
                        WHERE lower(btrim(entity_type_key, E' \t\r\n\f' || chr(11))) = lower('{target}')
                           OR (lower(btrim(entity_type_key, E' \t\r\n\f' || chr(11))) = lower('{source}') AND entity_type_key <> '{source}')
                    ) THEN
                        RAISE EXCEPTION 'Occupied destination or invalid source in customfields.field_groups';
                    END IF;

                    UPDATE customfields.custom_fields
                    SET entity_type_key = CASE WHEN entity_type_key = '{source}' THEN '{target}' ELSE entity_type_key END,
                        reference_target_entity_type_key = CASE WHEN reference_target_entity_type_key = '{source}' THEN '{target}' ELSE reference_target_entity_type_key END
                    WHERE entity_type_key = '{source}' OR reference_target_entity_type_key = '{source}';
                    UPDATE customfields.custom_field_values
                    SET entity_type_key = CASE WHEN entity_type_key = '{source}' THEN '{target}' ELSE entity_type_key END,
                        value_target_entity_type_key = CASE WHEN value_target_entity_type_key = '{source}' THEN '{target}' ELSE value_target_entity_type_key END
                    WHERE entity_type_key = '{source}' OR value_target_entity_type_key = '{source}';
                    UPDATE customfields.entity_field_values
                    SET entity_type_key = CASE WHEN entity_type_key = '{source}' THEN '{target}' ELSE entity_type_key END,
                        value_target_entity_type_key = CASE WHEN value_target_entity_type_key = '{source}' THEN '{target}' ELSE value_target_entity_type_key END
                    WHERE entity_type_key = '{source}' OR value_target_entity_type_key = '{source}';
                    UPDATE customfields.extensible_entity_types
                    SET key = '{target}',
                        permission_resource = '{newResource}'
                    WHERE key = '{source}' AND permission_resource = '{oldResource}';
                    UPDATE customfields.field_definitions
                    SET entity_type_key = '{target}'
                    WHERE entity_type_key = '{source}';
                    UPDATE customfields.field_groups
                    SET entity_type_key = '{target}'
                    WHERE entity_type_key = '{source}';
                END;
                $operational_keys$;
                """
            );
        }
    }
}
