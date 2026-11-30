using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Core.Infrastructure.Migrations.PostgreSql
{
    /// <inheritdoc />
    public partial class AddCoreSequenceCounters : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "core_sequence_counters",
                schema: "core",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: false),
                    sequence_key = table.Column<string>(
                        type: "character varying(128)",
                        maxLength: 128,
                        nullable: false
                    ),
                    period_key = table.Column<string>(
                        type: "character varying(16)",
                        maxLength: 16,
                        nullable: false
                    ),
                    last_number = table.Column<long>(type: "bigint", nullable: false),
                    updated_at_utc = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: false
                    ),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_core_sequence_counters", x => x.id);
                }
            );

            migrationBuilder.CreateIndex(
                name: "IX_core_sequence_counters_tenant_id_sequence_key_period_key",
                schema: "core",
                table: "core_sequence_counters",
                columns: new[] { "tenant_id", "sequence_key", "period_key" },
                unique: true
            );
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(name: "core_sequence_counters", schema: "core");
        }
    }
}
