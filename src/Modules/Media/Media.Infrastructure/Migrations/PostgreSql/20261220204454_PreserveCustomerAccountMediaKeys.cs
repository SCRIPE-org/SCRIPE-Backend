using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Media.Infrastructure.Migrations.PostgreSql
{
    /// <inheritdoc />
    public partial class PreserveCustomerAccountMediaKeys : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder) =>
            Move(migrationBuilder, "identity.user", "identity.customer-account");

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder) =>
            Move(migrationBuilder, "identity.customer-account", "identity.user");

        private static void Move(
            MigrationBuilder migrationBuilder,
            string source,
            string target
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
                LOCK TABLE media.media_files IN SHARE ROW EXCLUSIVE MODE;
                DO $account_keys$
                BEGIN
                    IF row_security_active('media.media_files') THEN
                        RAISE EXCEPTION 'Media key migration requires complete row visibility';
                    END IF;

                    IF EXISTS (
                        SELECT 1 FROM media.media_files
                        WHERE lower(btrim(owner_entity_type_key, E' \t\r\n')) = lower('{target}')
                           OR (lower(btrim(owner_entity_type_key, E' \t\r\n')) = lower('{source}') AND owner_entity_type_key <> '{source}')
                           OR (owner_entity_type_key = '{source}' AND owner_entity_id IS NULL)
                    ) THEN
                        RAISE EXCEPTION 'Occupied destination or invalid source in media.media_files';
                    END IF;

                    UPDATE media.media_files
                    SET owner_entity_type_key = '{target}'
                    WHERE owner_entity_type_key = '{source}';
                END;
                $account_keys$;
                """
            );
        }
    }
}
