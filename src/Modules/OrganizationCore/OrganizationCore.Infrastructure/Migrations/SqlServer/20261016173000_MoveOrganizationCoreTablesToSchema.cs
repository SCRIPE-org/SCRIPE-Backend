using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace OrganizationCore.Infrastructure.Migrations.SqlServer
{
    /// <summary>
    /// Moves the OrganizationCore tables created by legacy SQL Server migrations
    /// from dbo into the module-owned schema without dropping or recreating data.
    /// </summary>
    public partial class MoveOrganizationCoreTablesToSchema : Migration
    {
        private static readonly string[] TableNames =
        [
            "Branches",
            "BusinessUnits",
            "Departments",
            "LegalEntities",
            "Sites",
            "Teams",
            "BranchSearchTerms",
        ];

        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.EnsureSchema(name: "organizationcore");

            foreach (var tableName in TableNames)
            {
                TransferTable(migrationBuilder, tableName, "dbo", "organizationcore");
            }
        }

        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.EnsureSchema(name: "dbo");

            foreach (var tableName in TableNames)
            {
                TransferTable(migrationBuilder, tableName, "organizationcore", "dbo");
            }
        }

        private static void TransferTable(
            MigrationBuilder migrationBuilder,
            string tableName,
            string sourceSchema,
            string destinationSchema)
        {
            // Names are the fixed module-owned list above; quoting keeps SQL Server
            // identifier parsing explicit and the values never contain user input.
            var sql = $"""
                IF OBJECT_ID(N'[{destinationSchema}].[{tableName}]', N'U') IS NOT NULL
                BEGIN
                    THROW 51000, N'Cannot move OrganizationCore table [{tableName}]: destination table already exists in [{destinationSchema}].', 1;
                END;

                IF OBJECT_ID(N'[{sourceSchema}].[{tableName}]', N'U') IS NULL
                BEGIN
                    THROW 51001, N'Cannot move OrganizationCore table [{tableName}]: expected source table is missing from [{sourceSchema}].', 1;
                END;

                ALTER SCHEMA [{destinationSchema}] TRANSFER [{sourceSchema}].[{tableName}];
                """;

            migrationBuilder.Sql(sql);
        }
    }
}
