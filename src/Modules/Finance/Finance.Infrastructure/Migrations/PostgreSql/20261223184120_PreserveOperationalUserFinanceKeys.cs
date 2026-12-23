using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Finance.Infrastructure.Migrations.PostgreSql
{
    /// <inheritdoc />
    public partial class PreserveOperationalUserFinanceKeys : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder) =>
            Move(migrationBuilder, "identity.admin", "identity.user");

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder) =>
            Move(migrationBuilder, "identity.user", "identity.admin");

        private static void Move(MigrationBuilder migrationBuilder, string source, string target)
        {
            if (migrationBuilder.ActiveProvider != "Npgsql.EntityFrameworkCore.PostgreSQL")
            {
                throw new System.NotSupportedException("This key migration requires PostgreSQL.");
            }

            // Reserve the entire destination namespace before moving any rows. Otherwise
            // a reverse migration could silently reassign unrelated pre-existing values.
            migrationBuilder.Sql(
                $"""
                LOCK TABLE finance.customer_invoices, finance.customer_invoice_lines, finance.recorded_payments IN SHARE ROW EXCLUSIVE MODE;
                DO $operational_keys$
                BEGIN
                    IF row_security_active('finance.customer_invoices')
                       OR row_security_active('finance.customer_invoice_lines')
                       OR row_security_active('finance.recorded_payments') THEN
                        RAISE EXCEPTION 'Finance key migration requires complete row visibility';
                    END IF;

                    IF EXISTS (
                        SELECT 1 FROM finance.customer_invoices
                        WHERE lower(btrim(source_entity_type_key, E' \t\r\n\f' || chr(11))) = lower('{target}')
                           OR (lower(btrim(source_entity_type_key, E' \t\r\n\f' || chr(11))) = lower('{source}') AND source_entity_type_key <> '{source}')
                    ) THEN
                        RAISE EXCEPTION 'Occupied destination or invalid source in finance.customer_invoices';
                    END IF;
                    IF EXISTS (
                        SELECT 1 FROM finance.customer_invoice_lines
                        WHERE lower(btrim(source_entity_type_key, E' \t\r\n\f' || chr(11))) = lower('{target}')
                           OR (lower(btrim(source_entity_type_key, E' \t\r\n\f' || chr(11))) = lower('{source}') AND source_entity_type_key <> '{source}')
                    ) THEN
                        RAISE EXCEPTION 'Occupied destination or invalid source in finance.customer_invoice_lines';
                    END IF;
                    IF EXISTS (
                        SELECT 1 FROM finance.recorded_payments
                        WHERE lower(btrim(source_entity_type_key, E' \t\r\n\f' || chr(11))) = lower('{target}')
                           OR (lower(btrim(source_entity_type_key, E' \t\r\n\f' || chr(11))) = lower('{source}') AND source_entity_type_key <> '{source}')
                    ) THEN
                        RAISE EXCEPTION 'Occupied destination or invalid source in finance.recorded_payments';
                    END IF;

                    UPDATE finance.customer_invoices
                    SET source_entity_type_key = '{target}'
                    WHERE source_entity_type_key = '{source}';
                    UPDATE finance.customer_invoice_lines
                    SET source_entity_type_key = '{target}'
                    WHERE source_entity_type_key = '{source}';
                    UPDATE finance.recorded_payments
                    SET source_entity_type_key = '{target}'
                    WHERE source_entity_type_key = '{source}';
                END;
                $operational_keys$;
                """
            );
        }
    }
}
