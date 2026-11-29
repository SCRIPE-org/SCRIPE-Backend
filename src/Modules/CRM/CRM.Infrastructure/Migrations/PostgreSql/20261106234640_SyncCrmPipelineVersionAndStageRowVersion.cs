using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CRM.Infrastructure.Migrations.PostgreSql
{
    /// <inheritdoc />
    public partial class SyncCrmPipelineVersionAndStageRowVersion : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AlterColumn<string>(
                name: "properties_json",
                schema: "crm",
                table: "crm_pipelines",
                type: "text",
                nullable: true,
                oldClrType: typeof(string),
                oldType: "character varying(4000)",
                oldMaxLength: 4000,
                oldNullable: true
            );

            migrationBuilder.Sql(
                "ALTER TABLE crm.crm_pipelines ADD COLUMN IF NOT EXISTS version integer NOT NULL DEFAULT 1;"
            );

            migrationBuilder.Sql(
                "ALTER TABLE crm.crm_pipeline_stages ADD COLUMN IF NOT EXISTS row_version bytea NULL;"
            );

            migrationBuilder.AlterColumn<string>(
                name: "response_payload_json",
                schema: "crm",
                table: "crm_idempotency_receipts",
                type: "text",
                nullable: false,
                oldClrType: typeof(string),
                oldType: "character varying(8000)",
                oldMaxLength: 8000
            );
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(name: "version", schema: "crm", table: "crm_pipelines");

            migrationBuilder.DropColumn(
                name: "row_version",
                schema: "crm",
                table: "crm_pipeline_stages"
            );

            migrationBuilder.AlterColumn<string>(
                name: "properties_json",
                schema: "crm",
                table: "crm_pipelines",
                type: "character varying(4000)",
                maxLength: 4000,
                nullable: true,
                oldClrType: typeof(string),
                oldType: "text",
                oldNullable: true
            );

            migrationBuilder.AlterColumn<string>(
                name: "response_payload_json",
                schema: "crm",
                table: "crm_idempotency_receipts",
                type: "character varying(8000)",
                maxLength: 8000,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "text"
            );
        }
    }
}
