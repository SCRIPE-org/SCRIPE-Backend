using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Media.Infrastructure.Migrations.PostgreSql
{
    /// <inheritdoc />
    public partial class PreserveContactsMediaKeys : Migration
    {
        private static readonly (string OldKey, string NewKey)[] EntityKeyMap =
        [
            ("party.party", "contacts.contact"),
            ("party.person", "contacts.person"),
            ("party.organization", "contacts.organization"),
            ("party.role", "contacts.role"),
            ("party.relationship", "contacts.relationship"),
            ("party.contact-point", "contacts.contact-point"),
            ("party.merge-candidate", "contacts.merge-candidate"),
        ];

        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder) => Move(migrationBuilder, reverse: false);

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder) => Move(migrationBuilder, reverse: true);

        private static void Move(MigrationBuilder migrationBuilder, bool reverse)
        {
            if (migrationBuilder.ActiveProvider != "Npgsql.EntityFrameworkCore.PostgreSQL")
            {
                throw new System.NotSupportedException("This key migration requires PostgreSQL.");
            }

            var pairs = string.Join(",\n", System.Array.ConvertAll(EntityKeyMap, p =>
                reverse ? $"ARRAY['{p.NewKey}', '{p.OldKey}']" : $"ARRAY['{p.OldKey}', '{p.NewKey}']"));

            migrationBuilder.Sql(
                $"""
                LOCK TABLE media.media_files IN SHARE ROW EXCLUSIVE MODE;
                DO $contacts_media_keys$
                DECLARE
                    key_map CONSTANT text[][] := ARRAY[
                {pairs}
                    ];
                    i int;
                BEGIN
                    IF row_security_active('media.media_files') THEN
                        RAISE EXCEPTION 'Media key migration requires complete row visibility';
                    END IF;

                    FOR i IN 1..array_length(key_map, 1) LOOP
                        IF EXISTS (
                            SELECT 1 FROM media.media_files
                            WHERE lower(btrim(owner_entity_type_key, E' \t\r\n\f' || chr(11))) = lower(key_map[i][2])
                               OR (lower(btrim(owner_entity_type_key, E' \t\r\n\f' || chr(11))) = lower(key_map[i][1]) AND owner_entity_type_key <> key_map[i][1])
                               OR (owner_entity_type_key = key_map[i][1] AND owner_entity_id IS NULL)
                        ) THEN
                            RAISE EXCEPTION 'Occupied destination or invalid source in media.media_files: %', key_map[i][1];
                        END IF;
                    END LOOP;

                    FOR i IN 1..array_length(key_map, 1) LOOP
                        UPDATE media.media_files
                        SET owner_entity_type_key = key_map[i][2]
                        WHERE owner_entity_type_key = key_map[i][1];
                    END LOOP;
                END;
                $contacts_media_keys$;
                """
            );
        }
    }
}
