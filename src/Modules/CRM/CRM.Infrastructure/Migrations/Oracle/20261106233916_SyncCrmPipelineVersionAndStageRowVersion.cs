using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CRM.Infrastructure.Migrations.Oracle
{
    /// <inheritdoc />
    public partial class SyncCrmPipelineVersionAndStageRowVersion : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.RenameColumn(
                name: "transitions_json",
                schema: "crm",
                table: "crm_pipelines",
                newName: "TRANSITIONS_JSON"
            );

            migrationBuilder.AlterColumn<string>(
                name: "PROPERTIES_JSON",
                schema: "crm",
                table: "crm_pipelines",
                type: "CLOB",
                nullable: true,
                oldClrType: typeof(string),
                oldType: "VARCHAR2(4000)",
                oldMaxLength: 4000,
                oldNullable: true
            );

            migrationBuilder.AddColumn<int>(
                name: "VERSION",
                schema: "crm",
                table: "crm_pipelines",
                type: "NUMBER(10)",
                nullable: false,
                defaultValue: 1
            );

            migrationBuilder.AddColumn<byte[]>(
                name: "ROW_VERSION",
                schema: "crm",
                table: "crm_pipeline_stages",
                type: "RAW(16)",
                maxLength: 16,
                nullable: true
            );
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(name: "VERSION", schema: "crm", table: "crm_pipelines");

            migrationBuilder.DropColumn(
                name: "ROW_VERSION",
                schema: "crm",
                table: "crm_pipeline_stages"
            );

            migrationBuilder.RenameColumn(
                name: "TRANSITIONS_JSON",
                schema: "crm",
                table: "crm_pipelines",
                newName: "transitions_json"
            );

            migrationBuilder.AlterColumn<string>(
                name: "PROPERTIES_JSON",
                schema: "crm",
                table: "crm_pipelines",
                type: "VARCHAR2(4000)",
                maxLength: 4000,
                nullable: true,
                oldClrType: typeof(string),
                oldType: "CLOB",
                oldNullable: true
            );
        }
    }
}
