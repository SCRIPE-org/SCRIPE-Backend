using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CRM.Infrastructure.Migrations.SqlServer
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
                newName: "TransitionsJson"
            );

            migrationBuilder.AlterColumn<string>(
                name: "PropertiesJson",
                schema: "crm",
                table: "crm_pipelines",
                type: "nvarchar(max)",
                nullable: true,
                oldClrType: typeof(string),
                oldType: "nvarchar(4000)",
                oldMaxLength: 4000,
                oldNullable: true
            );

            migrationBuilder.AddColumn<int>(
                name: "Version",
                schema: "crm",
                table: "crm_pipelines",
                type: "int",
                nullable: false,
                defaultValue: 1
            );

            migrationBuilder.AddColumn<byte[]>(
                name: "RowVersion",
                schema: "crm",
                table: "crm_pipeline_stages",
                type: "varbinary(16)",
                maxLength: 16,
                nullable: true
            );
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(name: "Version", schema: "crm", table: "crm_pipelines");

            migrationBuilder.DropColumn(
                name: "RowVersion",
                schema: "crm",
                table: "crm_pipeline_stages"
            );

            migrationBuilder.RenameColumn(
                name: "TransitionsJson",
                schema: "crm",
                table: "crm_pipelines",
                newName: "transitions_json"
            );

            migrationBuilder.AlterColumn<string>(
                name: "PropertiesJson",
                schema: "crm",
                table: "crm_pipelines",
                type: "nvarchar(4000)",
                maxLength: 4000,
                nullable: true,
                oldClrType: typeof(string),
                oldType: "nvarchar(max)",
                oldNullable: true
            );
        }
    }
}
