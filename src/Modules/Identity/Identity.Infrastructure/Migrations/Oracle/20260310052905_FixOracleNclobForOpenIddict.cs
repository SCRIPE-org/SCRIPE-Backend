using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Identity.Infrastructure.Migrations.Oracle
{
    /// <inheritdoc />
    public partial class FixOracleNclobForOpenIddict : Migration
    {
        /// <summary>
        /// Oracle cannot ALTER NVARCHAR2 → NCLOB (ORA-22858).
        /// Workaround: DROP the column and re-ADD as NCLOB.
        /// Safe because OpenIddict tables are empty right after creation.
        /// </summary>
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            var columns = new (string Table, string Column)[]
            {
                ("OpenIddictTokens", "Properties"),
                ("OpenIddictTokens", "Payload"),
                ("OpenIddictScopes", "Resources"),
                ("OpenIddictScopes", "Properties"),
                ("OpenIddictAuthorizations", "Scopes"),
                ("OpenIddictAuthorizations", "Properties"),
                ("OpenIddictApplications", "Requirements"),
                ("OpenIddictApplications", "RedirectUris"),
                ("OpenIddictApplications", "Properties"),
                ("OpenIddictApplications", "PostLogoutRedirectUris"),
                ("OpenIddictApplications", "Permissions"),
            };

            foreach (var (table, column) in columns)
            {
                // Check if column exists and is not already NCLOB, then recreate it
                migrationBuilder.Sql($@"
DECLARE
    v_data_type user_tab_columns.data_type%TYPE;
BEGIN
    SELECT data_type INTO v_data_type
      FROM user_tab_columns
     WHERE table_name = '{table}'
       AND column_name = '{column}';

    IF v_data_type <> 'NCLOB' THEN
        EXECUTE IMMEDIATE 'ALTER TABLE ""{table}"" DROP COLUMN ""{column}""';
        EXECUTE IMMEDIATE 'ALTER TABLE ""{table}"" ADD ""{column}"" NCLOB';
    END IF;
EXCEPTION
    WHEN NO_DATA_FOUND THEN
        -- Column doesn't exist, add it
        EXECUTE IMMEDIATE 'ALTER TABLE ""{table}"" ADD ""{column}"" NCLOB';
END;");
            }
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            var columns = new (string Table, string Column)[]
            {
                ("OpenIddictTokens", "Properties"),
                ("OpenIddictTokens", "Payload"),
                ("OpenIddictScopes", "Resources"),
                ("OpenIddictScopes", "Properties"),
                ("OpenIddictAuthorizations", "Scopes"),
                ("OpenIddictAuthorizations", "Properties"),
                ("OpenIddictApplications", "Requirements"),
                ("OpenIddictApplications", "RedirectUris"),
                ("OpenIddictApplications", "Properties"),
                ("OpenIddictApplications", "PostLogoutRedirectUris"),
                ("OpenIddictApplications", "Permissions"),
            };

            foreach (var (table, column) in columns)
            {
                migrationBuilder.Sql($@"
DECLARE
    v_data_type user_tab_columns.data_type%TYPE;
BEGIN
    SELECT data_type INTO v_data_type
      FROM user_tab_columns
     WHERE table_name = '{table}'
       AND column_name = '{column}';

    IF v_data_type = 'NCLOB' THEN
        EXECUTE IMMEDIATE 'ALTER TABLE ""{table}"" DROP COLUMN ""{column}""';
        EXECUTE IMMEDIATE 'ALTER TABLE ""{table}"" ADD ""{column}"" NVARCHAR2(2000)';
    END IF;
EXCEPTION
    WHEN NO_DATA_FOUND THEN
        EXECUTE IMMEDIATE 'ALTER TABLE ""{table}"" ADD ""{column}"" NVARCHAR2(2000)';
END;");
            }
        }
    }
}
