using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace DataTransfer.Infrastructure.Migrations.Oracle
{
    /// <inheritdoc />
    public partial class WidenDataTransferJsonColumns : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AlterColumn<string>(
                name: "ERROR_SUMMARY",
                schema: "datatransfer",
                table: "data_transfer_jobs",
                type: "CLOB",
                nullable: true,
                oldClrType: typeof(string),
                oldType: "VARCHAR2(2000)",
                oldMaxLength: 2000,
                oldNullable: true
            );
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AlterColumn<string>(
                name: "ERROR_SUMMARY",
                schema: "datatransfer",
                table: "data_transfer_jobs",
                type: "VARCHAR2(2000)",
                maxLength: 2000,
                nullable: true,
                oldClrType: typeof(string),
                oldType: "CLOB",
                oldNullable: true
            );
        }
    }
}
