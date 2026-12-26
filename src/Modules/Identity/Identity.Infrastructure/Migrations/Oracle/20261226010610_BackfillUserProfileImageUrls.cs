using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Identity.Infrastructure.Migrations.Oracle;

/// <summary>
/// Backfills persisted <c>IDENTITY.USERS.PROFILE_IMAGE_URL</c> paths from legacy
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
        if (migrationBuilder.ActiveProvider != "Oracle.EntityFrameworkCore")
            throw new NotSupportedException("This profile image backfill requires Oracle.");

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
            DECLARE
                v_checks NUMBER;
            BEGIN
                SELECT COUNT(*) INTO v_checks FROM NLS_SESSION_PARAMETERS
                WHERE PARAMETER IN ('NLS_COMP', 'NLS_SORT') AND VALUE = 'BINARY';
                IF v_checks <> 2 THEN
                    RAISE_APPLICATION_ERROR(-20309, 'Binary comparisons required for profile image backfill');
                END IF;
                SELECT COUNT(*) INTO v_checks FROM SESSION_PRIVS WHERE PRIVILEGE = 'EXEMPT ACCESS POLICY';
                IF v_checks = 0 THEN
                    SELECT COUNT(*) INTO v_checks FROM ALL_POLICIES
                    WHERE OBJECT_OWNER = 'IDENTITY' AND OBJECT_NAME = 'USERS';
                    IF v_checks > 0 OR SYS_CONTEXT('USERENV', 'SESSION_USER') <> 'IDENTITY' THEN
                        RAISE_APPLICATION_ERROR(-20301, 'Profile image backfill requires complete row visibility');
                    END IF;
                END IF;

                LOCK TABLE "IDENTITY"."USERS" IN EXCLUSIVE MODE;
                UPDATE "IDENTITY"."USERS"
                SET "PROFILE_IMAGE_URL" = CASE
                    WHEN SUBSTR("PROFILE_IMAGE_URL", 1, LENGTH('{srcApi}')) = '{srcApi}'
                        THEN '{dstApi}' || SUBSTR("PROFILE_IMAGE_URL", LENGTH('{srcApi}') + 1)
                    WHEN SUBSTR("PROFILE_IMAGE_URL", 1, LENGTH('{srcRelApi}')) = '{srcRelApi}'
                        THEN '{dstRelApi}' || SUBSTR("PROFILE_IMAGE_URL", LENGTH('{srcRelApi}') + 1)
                    WHEN SUBSTR("PROFILE_IMAGE_URL", 1, LENGTH('{srcHost}')) = '{srcHost}'
                        THEN '{dstHost}' || SUBSTR("PROFILE_IMAGE_URL", LENGTH('{srcHost}') + 1)
                    WHEN SUBSTR("PROFILE_IMAGE_URL", 1, LENGTH('{srcRelHost}')) = '{srcRelHost}'
                        THEN '{dstRelHost}' || SUBSTR("PROFILE_IMAGE_URL", LENGTH('{srcRelHost}') + 1)
                    ELSE "PROFILE_IMAGE_URL"
                END
                WHERE SUBSTR("PROFILE_IMAGE_URL", 1, LENGTH('{srcApi}')) = '{srcApi}'
                   OR SUBSTR("PROFILE_IMAGE_URL", 1, LENGTH('{srcRelApi}')) = '{srcRelApi}'
                   OR SUBSTR("PROFILE_IMAGE_URL", 1, LENGTH('{srcHost}')) = '{srcHost}'
                   OR SUBSTR("PROFILE_IMAGE_URL", 1, LENGTH('{srcRelHost}')) = '{srcRelHost}';
            END;
            """
        );
    }
}
