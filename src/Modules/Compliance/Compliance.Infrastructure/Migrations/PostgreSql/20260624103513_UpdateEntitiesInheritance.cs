using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Compliance.Infrastructure.Migrations.PostgreSql
{
    /// <inheritdoc />
    /// <summary>
    /// Represents the UpdateEntitiesInheritance type.
    /// </summary>
    public partial class UpdateEntitiesInheritance : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTime>(
                name: "created_at",
                table: "RetentionExecutions",
                type: "timestamp with time zone",
                nullable: false,
                defaultValue: new DateTime(1, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified));

            migrationBuilder.AddColumn<Guid>(
                name: "created_by",
                table: "RetentionExecutions",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "modified_at",
                table: "RetentionExecutions",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "modified_by",
                table: "RetentionExecutions",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "created_at",
                table: "DsrStatusHistories",
                type: "timestamp with time zone",
                nullable: false,
                defaultValue: new DateTime(1, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified));

            migrationBuilder.AddColumn<Guid>(
                name: "created_by",
                table: "DsrStatusHistories",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "modified_at",
                table: "DsrStatusHistories",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "modified_by",
                table: "DsrStatusHistories",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "created_at",
                table: "DsrModuleExecutions",
                type: "timestamp with time zone",
                nullable: false,
                defaultValue: new DateTime(1, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified));

            migrationBuilder.AddColumn<Guid>(
                name: "created_by",
                table: "DsrModuleExecutions",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "modified_at",
                table: "DsrModuleExecutions",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "modified_by",
                table: "DsrModuleExecutions",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "created_at",
                table: "ConsentSnapshots",
                type: "timestamp with time zone",
                nullable: false,
                defaultValue: new DateTime(1, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified));

            migrationBuilder.AddColumn<Guid>(
                name: "created_by",
                table: "ConsentSnapshots",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "modified_at",
                table: "ConsentSnapshots",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "modified_by",
                table: "ConsentSnapshots",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "created_at",
                table: "ConsentRecords",
                type: "timestamp with time zone",
                nullable: false,
                defaultValue: new DateTime(1, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified));

            migrationBuilder.AddColumn<Guid>(
                name: "created_by",
                table: "ConsentRecords",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "modified_at",
                table: "ConsentRecords",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "modified_by",
                table: "ConsentRecords",
                type: "uuid",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "created_at",
                table: "RetentionExecutions");

            migrationBuilder.DropColumn(
                name: "created_by",
                table: "RetentionExecutions");

            migrationBuilder.DropColumn(
                name: "modified_at",
                table: "RetentionExecutions");

            migrationBuilder.DropColumn(
                name: "modified_by",
                table: "RetentionExecutions");

            migrationBuilder.DropColumn(
                name: "created_at",
                table: "DsrStatusHistories");

            migrationBuilder.DropColumn(
                name: "created_by",
                table: "DsrStatusHistories");

            migrationBuilder.DropColumn(
                name: "modified_at",
                table: "DsrStatusHistories");

            migrationBuilder.DropColumn(
                name: "modified_by",
                table: "DsrStatusHistories");

            migrationBuilder.DropColumn(
                name: "created_at",
                table: "DsrModuleExecutions");

            migrationBuilder.DropColumn(
                name: "created_by",
                table: "DsrModuleExecutions");

            migrationBuilder.DropColumn(
                name: "modified_at",
                table: "DsrModuleExecutions");

            migrationBuilder.DropColumn(
                name: "modified_by",
                table: "DsrModuleExecutions");

            migrationBuilder.DropColumn(
                name: "created_at",
                table: "ConsentSnapshots");

            migrationBuilder.DropColumn(
                name: "created_by",
                table: "ConsentSnapshots");

            migrationBuilder.DropColumn(
                name: "modified_at",
                table: "ConsentSnapshots");

            migrationBuilder.DropColumn(
                name: "modified_by",
                table: "ConsentSnapshots");

            migrationBuilder.DropColumn(
                name: "created_at",
                table: "ConsentRecords");

            migrationBuilder.DropColumn(
                name: "created_by",
                table: "ConsentRecords");

            migrationBuilder.DropColumn(
                name: "modified_at",
                table: "ConsentRecords");

            migrationBuilder.DropColumn(
                name: "modified_by",
                table: "ConsentRecords");
        }
    }
}
