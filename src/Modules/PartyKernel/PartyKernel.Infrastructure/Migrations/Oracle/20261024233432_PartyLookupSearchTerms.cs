using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace PartyKernel.Infrastructure.Migrations.Oracle
{
    /// <inheritdoc />
    public partial class PartyLookupSearchTerms : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "PartyLookupSearchTerms",
                schema: "PARTYKERNEL",
                columns: table => new
                {
                    PARTY_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    FIELD_KEY = table.Column<string>(
                        type: "VARCHAR2(30)",
                        maxLength: 30,
                        nullable: false
                    ),
                    PROFILE_VERSION = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    TERM = table.Column<string>(
                        type: "VARCHAR2(12)",
                        maxLength: 12,
                        nullable: false
                    ),
                    TENANT_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    PARTY_TYPE = table.Column<int>(type: "NUMBER(10)", nullable: false),
                },
                constraints: table =>
                {
                    table.PrimaryKey(
                        "PK_PartyLookupSearchTerms",
                        x => new
                        {
                            x.PARTY_ID,
                            x.FIELD_KEY,
                            x.PROFILE_VERSION,
                            x.TERM,
                        }
                    );
                    table.ForeignKey(
                        name: "FK_PartyLookupSearchTerms_PARTIES_PARTY_ID",
                        column: x => x.PARTY_ID,
                        principalSchema: "PARTYKERNEL",
                        principalTable: "PARTIES",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Cascade
                    );
                }
            );

            migrationBuilder.CreateIndex(
                name: "IX_PartyLookupSearchTerms_TENANT_ID_PARTY_TYPE_PROFILE_VERSION_FIELD_KEY_TERM_PARTY_ID",
                schema: "PARTYKERNEL",
                table: "PartyLookupSearchTerms",
                columns: new[]
                {
                    "TENANT_ID",
                    "PARTY_TYPE",
                    "PROFILE_VERSION",
                    "FIELD_KEY",
                    "TERM",
                    "PARTY_ID",
                }
            );
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(name: "PartyLookupSearchTerms", schema: "PARTYKERNEL");
        }
    }
}
