using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CRM.Infrastructure.Migrations.PostgreSql
{
    /// <inheritdoc />
    public partial class AlignCrmPipelineAndReceiptLengths : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AlterColumn<string>(
                name: "transitions_json",
                schema: "crm",
                table: "crm_pipelines",
                type: "character varying(64000)",
                maxLength: 64000,
                nullable: true,
                oldClrType: typeof(string),
                oldType: "text",
                oldNullable: true
            );

            migrationBuilder.AlterColumn<string>(
                name: "properties_json",
                schema: "crm",
                table: "crm_pipelines",
                type: "character varying(16000)",
                maxLength: 16000,
                nullable: true,
                oldClrType: typeof(string),
                oldType: "text",
                oldNullable: true
            );

            migrationBuilder.AlterColumn<string>(
                name: "response_payload_json",
                schema: "crm",
                table: "crm_idempotency_receipts",
                type: "character varying(64000)",
                maxLength: 64000,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "text"
            );
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AlterColumn<string>(
                name: "transitions_json",
                schema: "crm",
                table: "crm_pipelines",
                type: "text",
                nullable: true,
                oldClrType: typeof(string),
                oldType: "character varying(64000)",
                oldMaxLength: 64000,
                oldNullable: true
            );

            migrationBuilder.AlterColumn<string>(
                name: "properties_json",
                schema: "crm",
                table: "crm_pipelines",
                type: "text",
                nullable: true,
                oldClrType: typeof(string),
                oldType: "character varying(16000)",
                oldMaxLength: 16000,
                oldNullable: true
            );

            migrationBuilder.AlterColumn<string>(
                name: "response_payload_json",
                schema: "crm",
                table: "crm_idempotency_receipts",
                type: "text",
                nullable: false,
                oldClrType: typeof(string),
                oldType: "character varying(64000)",
                oldMaxLength: 64000
            );
        }
    }
}
