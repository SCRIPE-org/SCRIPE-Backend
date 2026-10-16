using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Compliance.Infrastructure.Migrations.SqlServer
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
                name: "CreatedAt",
                table: "RetentionExecutions",
                type: "datetime2",
                nullable: false,
                defaultValue: new DateTime(1, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified));

            migrationBuilder.AddColumn<Guid>(
                name: "CreatedBy",
                table: "RetentionExecutions",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "ModifiedAt",
                table: "RetentionExecutions",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "ModifiedBy",
                table: "RetentionExecutions",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "CreatedAt",
                table: "DsrStatusHistories",
                type: "datetime2",
                nullable: false,
                defaultValue: new DateTime(1, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified));

            migrationBuilder.AddColumn<Guid>(
                name: "CreatedBy",
                table: "DsrStatusHistories",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "ModifiedAt",
                table: "DsrStatusHistories",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "ModifiedBy",
                table: "DsrStatusHistories",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "CreatedAt",
                table: "DsrModuleExecutions",
                type: "datetime2",
                nullable: false,
                defaultValue: new DateTime(1, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified));

            migrationBuilder.AddColumn<Guid>(
                name: "CreatedBy",
                table: "DsrModuleExecutions",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "ModifiedAt",
                table: "DsrModuleExecutions",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "ModifiedBy",
                table: "DsrModuleExecutions",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "CreatedAt",
                table: "ConsentSnapshots",
                type: "datetime2",
                nullable: false,
                defaultValue: new DateTime(1, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified));

            migrationBuilder.AddColumn<Guid>(
                name: "CreatedBy",
                table: "ConsentSnapshots",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "ModifiedAt",
                table: "ConsentSnapshots",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "ModifiedBy",
                table: "ConsentSnapshots",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "CreatedAt",
                table: "ConsentRecords",
                type: "datetime2",
                nullable: false,
                defaultValue: new DateTime(1, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified));

            migrationBuilder.AddColumn<Guid>(
                name: "CreatedBy",
                table: "ConsentRecords",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "ModifiedAt",
                table: "ConsentRecords",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "ModifiedBy",
                table: "ConsentRecords",
                type: "uniqueidentifier",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "CreatedAt",
                table: "RetentionExecutions");

            migrationBuilder.DropColumn(
                name: "CreatedBy",
                table: "RetentionExecutions");

            migrationBuilder.DropColumn(
                name: "ModifiedAt",
                table: "RetentionExecutions");

            migrationBuilder.DropColumn(
                name: "ModifiedBy",
                table: "RetentionExecutions");

            migrationBuilder.DropColumn(
                name: "CreatedAt",
                table: "DsrStatusHistories");

            migrationBuilder.DropColumn(
                name: "CreatedBy",
                table: "DsrStatusHistories");

            migrationBuilder.DropColumn(
                name: "ModifiedAt",
                table: "DsrStatusHistories");

            migrationBuilder.DropColumn(
                name: "ModifiedBy",
                table: "DsrStatusHistories");

            migrationBuilder.DropColumn(
                name: "CreatedAt",
                table: "DsrModuleExecutions");

            migrationBuilder.DropColumn(
                name: "CreatedBy",
                table: "DsrModuleExecutions");

            migrationBuilder.DropColumn(
                name: "ModifiedAt",
                table: "DsrModuleExecutions");

            migrationBuilder.DropColumn(
                name: "ModifiedBy",
                table: "DsrModuleExecutions");

            migrationBuilder.DropColumn(
                name: "CreatedAt",
                table: "ConsentSnapshots");

            migrationBuilder.DropColumn(
                name: "CreatedBy",
                table: "ConsentSnapshots");

            migrationBuilder.DropColumn(
                name: "ModifiedAt",
                table: "ConsentSnapshots");

            migrationBuilder.DropColumn(
                name: "ModifiedBy",
                table: "ConsentSnapshots");

            migrationBuilder.DropColumn(
                name: "CreatedAt",
                table: "ConsentRecords");

            migrationBuilder.DropColumn(
                name: "CreatedBy",
                table: "ConsentRecords");

            migrationBuilder.DropColumn(
                name: "ModifiedAt",
                table: "ConsentRecords");

            migrationBuilder.DropColumn(
                name: "ModifiedBy",
                table: "ConsentRecords");
        }
    }
}
