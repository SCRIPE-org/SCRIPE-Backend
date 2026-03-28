using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Identity.Infrastructure.Migrations.Oracle
{
    /// <inheritdoc />
    public partial class UpdateTheMarketPlace : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_LOGINTHEMES_REQUIREDEDITION",
                table: "LOGINTHEMES");

            migrationBuilder.DropColumn(
                name: "REQUIREDEDITION",
                table: "LOGINTHEMES");

            migrationBuilder.AddColumn<bool>(
                name: "ISALSOBUYABLE",
                table: "LOGINTHEMES",
                type: "NUMBER(1)",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<int>(
                name: "MINTIERLEVEL",
                table: "LOGINTHEMES",
                type: "NUMBER(10)",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<decimal>(
                name: "PRICE",
                table: "LOGINTHEMES",
                type: "DECIMAL(18,2)",
                precision: 18,
                scale: 2,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "PRICECURRENCY",
                table: "LOGINTHEMES",
                type: "VARCHAR2(3)",
                maxLength: 3,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "PRICINGTYPE",
                table: "LOGINTHEMES",
                type: "NVARCHAR2(20)",
                maxLength: 20,
                nullable: false,
                defaultValue: "");

            migrationBuilder.CreateTable(
                name: "LOGINTHEMEPURCHASES",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TENANTID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    LOGINTHEMEID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    PURCHASEDBYADMINID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    PAIDAMOUNT = table.Column<decimal>(type: "DECIMAL(18,2)", precision: 18, scale: 2, nullable: false),
                    CURRENCY = table.Column<string>(type: "VARCHAR2(3)", maxLength: 3, nullable: false),
                    TRANSACTIONREF = table.Column<string>(type: "VARCHAR2(200)", maxLength: 200, nullable: true),
                    PURCHASEDAT = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    ISREFUNDED = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    REFUNDEDAT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    ISDELETED = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    ISACTIVE = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    DELETEDAT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    DELETEDBY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    NOTES = table.Column<string>(type: "VARCHAR2(500)", maxLength: 500, nullable: true),
                    CREATEDAT = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    CREATEDBY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    MODIFIEDAT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    MODIFIEDBY = table.Column<Guid>(type: "RAW(16)", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_LOGINTHEMEPURCHASES", x => x.ID);
                    table.ForeignKey(
                        name: "FK_LOGINTHEMEPURCHASES_LOGINTHEMES_LOGINTHEMEID",
                        column: x => x.LOGINTHEMEID,
                        principalTable: "LOGINTHEMES",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_LOGINTHEMES_MINTIERLEVEL",
                table: "LOGINTHEMES",
                column: "MINTIERLEVEL");

            migrationBuilder.CreateIndex(
                name: "IX_LOGINTHEMES_PRICINGTYPE",
                table: "LOGINTHEMES",
                column: "PRICINGTYPE");

            migrationBuilder.CreateIndex(
                name: "IX_LOGINTHEMEPURCHASES_LOGINTHEMEID",
                table: "LOGINTHEMEPURCHASES",
                column: "LOGINTHEMEID");

            migrationBuilder.CreateIndex(
                name: "IX_LOGINTHEMEPURCHASES_TENANTID",
                table: "LOGINTHEMEPURCHASES",
                column: "TENANTID");

            migrationBuilder.CreateIndex(
                name: "IX_LOGINTHEMEPURCHASES_TENANTID_LOGINTHEMEID",
                table: "LOGINTHEMEPURCHASES",
                columns: new[] { "TENANTID", "LOGINTHEMEID" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "LOGINTHEMEPURCHASES");

            migrationBuilder.DropIndex(
                name: "IX_LOGINTHEMES_MINTIERLEVEL",
                table: "LOGINTHEMES");

            migrationBuilder.DropIndex(
                name: "IX_LOGINTHEMES_PRICINGTYPE",
                table: "LOGINTHEMES");

            migrationBuilder.DropColumn(
                name: "ISALSOBUYABLE",
                table: "LOGINTHEMES");

            migrationBuilder.DropColumn(
                name: "MINTIERLEVEL",
                table: "LOGINTHEMES");

            migrationBuilder.DropColumn(
                name: "PRICE",
                table: "LOGINTHEMES");

            migrationBuilder.DropColumn(
                name: "PRICECURRENCY",
                table: "LOGINTHEMES");

            migrationBuilder.DropColumn(
                name: "PRICINGTYPE",
                table: "LOGINTHEMES");

            migrationBuilder.AddColumn<string>(
                name: "REQUIREDEDITION",
                table: "LOGINTHEMES",
                type: "VARCHAR2(50)",
                maxLength: 50,
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_LOGINTHEMES_REQUIREDEDITION",
                table: "LOGINTHEMES",
                column: "REQUIREDEDITION");
        }
    }
}
