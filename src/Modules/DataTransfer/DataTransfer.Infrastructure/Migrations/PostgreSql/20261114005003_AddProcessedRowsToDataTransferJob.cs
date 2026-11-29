using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace DataTransfer.Infrastructure.Migrations.PostgreSql
{
    /// <inheritdoc />
    public partial class AddProcessedRowsToDataTransferJob : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "processed_rows",
                schema: "datatransfer",
                table: "data_transfer_jobs",
                type: "integer",
                nullable: false,
                defaultValue: 0
            );
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "processed_rows",
                schema: "datatransfer",
                table: "data_transfer_jobs"
            );
        }
    }
}
