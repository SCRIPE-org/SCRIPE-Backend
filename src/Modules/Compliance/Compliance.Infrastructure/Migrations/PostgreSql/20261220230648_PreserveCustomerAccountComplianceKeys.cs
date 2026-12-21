using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Compliance.Infrastructure.Migrations.PostgreSql
{
    /// <inheritdoc />
    public partial class PreserveCustomerAccountComplianceKeys : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder) =>
            Move(migrationBuilder, "User", "CustomerAccount");

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder) =>
            Move(migrationBuilder, "CustomerAccount", "User");

        private static void Move(MigrationBuilder migrationBuilder, string source, string target)
        {
            if (migrationBuilder.ActiveProvider != "Npgsql.EntityFrameworkCore.PostgreSQL")
                throw new System.NotSupportedException("This key migration requires PostgreSQL.");

            migrationBuilder.Sql(
                $"""
                LOCK TABLE compliance.data_inventory_items IN SHARE ROW EXCLUSIVE MODE;
                DO $inventory$
                BEGIN
                    IF row_security_active('compliance.data_inventory_items') THEN
                        RAISE EXCEPTION 'Inventory migration requires complete row visibility';
                    END IF;

                    -- Include archived rows. The unique key also covers archived tenant entries.
                    IF EXISTS (
                        SELECT 1 FROM compliance.data_inventory_items
                        WHERE lower(btrim(module_name, E' \t\r\n\f' || chr(11))) = 'identity'
                          AND lower(btrim(entity_name, E' \t\r\n\f' || chr(11))) IN (lower('{source}'), lower('{target}'))
                          AND lower(btrim(field_name, E' \t\r\n\f' || chr(11))) IN ('email', 'fullname', 'passwordhash', 'phonenumber')
                          AND (module_name <> 'Identity' OR entity_name <> '{source}'
                               OR field_name NOT IN ('Email', 'FullName', 'PasswordHash', 'PhoneNumber'))
                    ) THEN
                        RAISE EXCEPTION 'Occupied or noncanonical customer inventory key';
                    END IF;

                    -- PostgreSQL unique indexes permit repeated NULL tenants. Never merge those IDs.
                    IF EXISTS (
                        SELECT 1 FROM compliance.data_inventory_items
                        WHERE module_name = 'Identity' AND entity_name = '{source}'
                          AND field_name IN ('Email', 'FullName', 'PasswordHash', 'PhoneNumber')
                        GROUP BY tenant_id, field_name HAVING count(*) > 1
                    ) THEN
                        RAISE EXCEPTION 'Duplicate customer inventory field within tenant';
                    END IF;

                    UPDATE compliance.data_inventory_items SET entity_name = '{target}'
                    WHERE module_name = 'Identity' AND entity_name = '{source}'
                      AND field_name IN ('Email', 'FullName', 'PasswordHash', 'PhoneNumber');
                END
                $inventory$;
                """
            );
        }
    }
}
