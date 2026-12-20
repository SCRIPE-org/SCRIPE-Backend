using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Identity.Infrastructure.Migrations.SqlServer
{
    /// <inheritdoc />
    public partial class AddBoundGrantRecordScopeAndDelegationLink : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "DelegationId",
                schema: "identity",
                table: "ScopeGrants",
                type: "uniqueidentifier",
                nullable: true
            );

            migrationBuilder.AddColumn<string>(
                name: "RecordScope",
                schema: "identity",
                table: "ScopeGrants",
                type: "nvarchar(32)",
                maxLength: 32,
                nullable: true
            );

            migrationBuilder.AddColumn<string>(
                name: "RecordScope",
                schema: "identity",
                table: "RolePermissions",
                type: "nvarchar(32)",
                maxLength: 32,
                nullable: true
            );

            migrationBuilder.CreateIndex(
                name: "IX_ScopeGrants_DelegationId",
                schema: "identity",
                table: "ScopeGrants",
                column: "DelegationId"
            );
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_ScopeGrants_DelegationId",
                schema: "identity",
                table: "ScopeGrants"
            );

            migrationBuilder.DropColumn(
                name: "DelegationId",
                schema: "identity",
                table: "ScopeGrants"
            );

            migrationBuilder.DropColumn(
                name: "RecordScope",
                schema: "identity",
                table: "ScopeGrants"
            );

            migrationBuilder.DropColumn(
                name: "RecordScope",
                schema: "identity",
                table: "RolePermissions"
            );
        }
    }
}
