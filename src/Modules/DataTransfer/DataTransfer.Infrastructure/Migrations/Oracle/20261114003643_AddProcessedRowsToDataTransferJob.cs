using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace DataTransfer.Infrastructure.Migrations.Oracle
{
    /// <inheritdoc />
    public partial class AddProcessedRowsToDataTransferJob : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "PROCESSED_ROWS",
                schema: "DATATRANSFER",
                table: "data_transfer_jobs",
                type: "NUMBER(10)",
                nullable: false,
                defaultValue: 0
            );
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "PROCESSED_ROWS",
                schema: "DATATRANSFER",
                table: "data_transfer_jobs"
            );
        }
    }
}
