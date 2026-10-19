using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace PartyKernel.Infrastructure.Migrations.Oracle
{
    /// <inheritdoc />
    public partial class AddContactPointCreateReceipt : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "CONTACT_POINT_CREATE_RECEIPTS",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TENANT_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    KEY_HASH = table.Column<string>(type: "VARCHAR2(64)", maxLength: 64, nullable: false),
                    REQUEST_HASH = table.Column<string>(type: "VARCHAR2(64)", maxLength: 64, nullable: false),
                    CONTACT_POINT_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    IS_DELETED = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    IS_ACTIVE = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    DELETED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    DELETED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    NOTES = table.Column<string>(type: "VARCHAR2(500)", maxLength: 500, nullable: true),
                    CREATED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    CREATED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    MODIFIED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    MODIFIED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CONTACT_POINT_CREATE_RECEIPTS", x => x.ID);
                    table.ForeignKey(
                        name: "FK_CONTACT_POINT_CREATE_RECEIPTS_CONTACT_POINTS_CONTACT_POINT_ID",
                        column: x => x.CONTACT_POINT_ID,
                        principalTable: "CONTACT_POINTS",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_CONTACT_POINT_CREATE_RECEIPTS_CONTACT_POINT_ID",
                table: "CONTACT_POINT_CREATE_RECEIPTS",
                column: "CONTACT_POINT_ID",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_CONTACT_POINT_CREATE_RECEIPTS_TENANT_ID_KEY_HASH",
                table: "CONTACT_POINT_CREATE_RECEIPTS",
                columns: new[] { "TENANT_ID", "KEY_HASH" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "CONTACT_POINT_CREATE_RECEIPTS");
        }
    }
}
