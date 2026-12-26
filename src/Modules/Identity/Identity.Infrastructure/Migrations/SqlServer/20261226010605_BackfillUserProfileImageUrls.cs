using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Identity.Infrastructure.Migrations.SqlServer;

/// <summary>
/// Backfills persisted <c>identity.Users.ProfileImageUrl</c> paths from legacy
/// <c>admin-images</c> / <c>admins-images</c> prefixes to canonical <c>user-images</c> prefixes.
/// Fully reversible via <see cref="Down"/>.
/// </summary>
public partial class BackfillUserProfileImageUrls : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder) =>
        Move(migrationBuilder, reverse: false);

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder) =>
        Move(migrationBuilder, reverse: true);

    private static void Move(MigrationBuilder migrationBuilder, bool reverse)
    {
        if (migrationBuilder.ActiveProvider != "Microsoft.EntityFrameworkCore.SqlServer")
            throw new NotSupportedException("This profile image backfill requires SqlServer.");

        var srcApi = reverse ? "/api/files/user-images/" : "/api/files/admin-images/";
        var dstApi = reverse ? "/api/files/admin-images/" : "/api/files/user-images/";
        var srcRelApi = reverse ? "api/files/user-images/" : "api/files/admin-images/";
        var dstRelApi = reverse ? "api/files/admin-images/" : "api/files/user-images/";
        var srcHost = reverse ? "/FileHost/user-images/" : "/FileHost/admins-images/";
        var dstHost = reverse ? "/FileHost/admins-images/" : "/FileHost/user-images/";
        var srcRelHost = reverse ? "FileHost/user-images/" : "FileHost/admins-images/";
        var dstRelHost = reverse ? "FileHost/admins-images/" : "FileHost/user-images/";

        migrationBuilder.Sql(
            $"""
            IF @@TRANCOUNT = 0 OR ISNULL(HAS_PERMS_BY_NAME(DB_NAME(), 'DATABASE', 'VIEW DEFINITION'), 0) <> 1
                THROW 51300, 'Profile image URL backfill requires a transaction and full policy metadata visibility', 1;

            DECLARE @locked bigint;
            SELECT @locked = COUNT_BIG(*) FROM [identity].[Users] WITH (TABLOCKX, HOLDLOCK);
            IF EXISTS (
                SELECT 1 FROM sys.security_predicates AS p
                JOIN sys.security_policies AS s ON s.object_id = p.object_id
                WHERE p.target_object_id = OBJECT_ID(N'[identity].[Users]')
                  AND (s.is_enabled = 1 OR s.is_schema_bound = 1)
            )
                THROW 51301, 'Profile image URL backfill requires unfiltered access to all rows', 1;

            UPDATE [identity].[Users]
            SET [ProfileImageUrl] = CASE
                WHEN [ProfileImageUrl] LIKE N'{srcApi}%'
                    THEN N'{dstApi}' + SUBSTRING([ProfileImageUrl], LEN(N'{srcApi}') + 1, LEN([ProfileImageUrl]))
                WHEN [ProfileImageUrl] LIKE N'{srcRelApi}%'
                    THEN N'{dstRelApi}' + SUBSTRING([ProfileImageUrl], LEN(N'{srcRelApi}') + 1, LEN([ProfileImageUrl]))
                WHEN [ProfileImageUrl] LIKE N'{srcHost}%'
                    THEN N'{dstHost}' + SUBSTRING([ProfileImageUrl], LEN(N'{srcHost}') + 1, LEN([ProfileImageUrl]))
                WHEN [ProfileImageUrl] LIKE N'{srcRelHost}%'
                    THEN N'{dstRelHost}' + SUBSTRING([ProfileImageUrl], LEN(N'{srcRelHost}') + 1, LEN([ProfileImageUrl]))
                ELSE [ProfileImageUrl]
            END
            WHERE [ProfileImageUrl] LIKE N'{srcApi}%'
               OR [ProfileImageUrl] LIKE N'{srcRelApi}%'
               OR [ProfileImageUrl] LIKE N'{srcHost}%'
               OR [ProfileImageUrl] LIKE N'{srcRelHost}%';
            """
        );
    }
}
