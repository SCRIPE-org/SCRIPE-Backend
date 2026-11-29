using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace PartyKernel.Infrastructure.Migrations.SqlServer
{
    /// <inheritdoc />
    public partial class PartyLookupSearchTerms : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "PartyLookupSearchTerms",
                schema: "partykernel",
                columns: table => new
                {
                    PartyId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    FieldKey = table.Column<string>(
                        type: "nvarchar(30)",
                        maxLength: 30,
                        nullable: false
                    ),
                    ProfileVersion = table.Column<int>(type: "int", nullable: false),
                    Term = table.Column<string>(
                        type: "nvarchar(12)",
                        maxLength: 12,
                        nullable: false
                    ),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    PartyType = table.Column<int>(type: "int", nullable: false),
                },
                constraints: table =>
                {
                    table.PrimaryKey(
                        "PK_PartyLookupSearchTerms",
                        x => new
                        {
                            x.PartyId,
                            x.FieldKey,
                            x.ProfileVersion,
                            x.Term,
                        }
                    );
                    table.ForeignKey(
                        name: "FK_PartyLookupSearchTerms_Parties_PartyId",
                        column: x => x.PartyId,
                        principalSchema: "partykernel",
                        principalTable: "Parties",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade
                    );
                }
            );

            migrationBuilder.CreateIndex(
                name: "IX_PartyLookupSearchTerms_TenantId_PartyType_ProfileVersion_FieldKey_Term_PartyId",
                schema: "partykernel",
                table: "PartyLookupSearchTerms",
                columns: new[]
                {
                    "TenantId",
                    "PartyType",
                    "ProfileVersion",
                    "FieldKey",
                    "Term",
                    "PartyId",
                }
            );
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(name: "PartyLookupSearchTerms", schema: "partykernel");
        }
    }
}
