using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace DataTransfer.Infrastructure.Migrations.PostgreSql
{
    /// <inheritdoc />
    public partial class WidenDataTransferJsonColumns : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AlterColumn<string>(
                name: "mapping_json",
                schema: "datatransfer",
                table: "saved_mapping_presets",
                type: "text",
                nullable: false,
                oldClrType: typeof(string),
                oldType: "character varying(16000)",
                oldMaxLength: 16000
            );

            migrationBuilder.AlterColumn<string>(
                name: "sheet_mappings_json",
                schema: "datatransfer",
                table: "data_transfer_jobs",
                type: "text",
                nullable: true,
                oldClrType: typeof(string),
                oldType: "character varying(16000)",
                oldMaxLength: 16000,
                oldNullable: true
            );

            migrationBuilder.AlterColumn<string>(
                name: "mapping_json",
                schema: "datatransfer",
                table: "data_transfer_jobs",
                type: "text",
                nullable: true,
                oldClrType: typeof(string),
                oldType: "character varying(16000)",
                oldMaxLength: 16000,
                oldNullable: true
            );

            migrationBuilder.AlterColumn<string>(
                name: "error_summary",
                schema: "datatransfer",
                table: "data_transfer_jobs",
                type: "text",
                nullable: true,
                oldClrType: typeof(string),
                oldType: "character varying(2000)",
                oldMaxLength: 2000,
                oldNullable: true
            );

            migrationBuilder.AlterColumn<string>(
                name: "actor_snapshot_json",
                schema: "datatransfer",
                table: "data_transfer_jobs",
                type: "text",
                nullable: true,
                oldClrType: typeof(string),
                oldType: "character varying(8000)",
                oldMaxLength: 8000,
                oldNullable: true
            );
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AlterColumn<string>(
                name: "mapping_json",
                schema: "datatransfer",
                table: "saved_mapping_presets",
                type: "character varying(16000)",
                maxLength: 16000,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "text"
            );

            migrationBuilder.AlterColumn<string>(
                name: "sheet_mappings_json",
                schema: "datatransfer",
                table: "data_transfer_jobs",
                type: "character varying(16000)",
                maxLength: 16000,
                nullable: true,
                oldClrType: typeof(string),
                oldType: "text",
                oldNullable: true
            );

            migrationBuilder.AlterColumn<string>(
                name: "mapping_json",
                schema: "datatransfer",
                table: "data_transfer_jobs",
                type: "character varying(16000)",
                maxLength: 16000,
                nullable: true,
                oldClrType: typeof(string),
                oldType: "text",
                oldNullable: true
            );

            migrationBuilder.AlterColumn<string>(
                name: "error_summary",
                schema: "datatransfer",
                table: "data_transfer_jobs",
                type: "character varying(2000)",
                maxLength: 2000,
                nullable: true,
                oldClrType: typeof(string),
                oldType: "text",
                oldNullable: true
            );

            migrationBuilder.AlterColumn<string>(
                name: "actor_snapshot_json",
                schema: "datatransfer",
                table: "data_transfer_jobs",
                type: "character varying(8000)",
                maxLength: 8000,
                nullable: true,
                oldClrType: typeof(string),
                oldType: "text",
                oldNullable: true
            );
        }
    }
}
