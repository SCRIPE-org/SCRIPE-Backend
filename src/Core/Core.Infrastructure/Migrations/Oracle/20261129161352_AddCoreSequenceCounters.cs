using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Core.Infrastructure.Migrations.Oracle
{
    /// <inheritdoc />
    public partial class AddCoreSequenceCounters : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "CORE_SEQUENCE_COUNTERS",
                schema: "CORE",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TENANT_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    SEQUENCE_KEY = table.Column<string>(
                        type: "VARCHAR2(128)",
                        maxLength: 128,
                        nullable: false
                    ),
                    PERIOD_KEY = table.Column<string>(
                        type: "VARCHAR2(16)",
                        maxLength: 16,
                        nullable: false
                    ),
                    LAST_NUMBER = table.Column<long>(type: "NUMBER(19)", nullable: false),
                    UPDATED_AT_UTC = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CORE_SEQUENCE_COUNTERS", x => x.ID);
                }
            );

            migrationBuilder.CreateIndex(
                name: "IX_CORE_SEQUENCE_COUNTERS_TENANT_ID_SEQUENCE_KEY_PERIOD_KEY",
                schema: "CORE",
                table: "CORE_SEQUENCE_COUNTERS",
                columns: new[] { "TENANT_ID", "SEQUENCE_KEY", "PERIOD_KEY" },
                unique: true
            );
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(name: "CORE_SEQUENCE_COUNTERS", schema: "CORE");
        }
    }
}
