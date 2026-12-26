using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Identity.Infrastructure.Migrations.PostgreSql;

/// <summary>
/// Backfills persisted <c>identity.users.profile_image_url</c> paths from legacy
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
        if (migrationBuilder.ActiveProvider != "Npgsql.EntityFrameworkCore.PostgreSQL")
            throw new NotSupportedException("This profile image backfill requires PostgreSQL.");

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
            LOCK TABLE identity.users IN SHARE ROW EXCLUSIVE MODE;
            DO $profile_img_backfill$
            BEGIN
                IF row_security_active('identity.users') THEN
                    RAISE EXCEPTION 'Profile image URL backfill requires complete row visibility';
                END IF;

                UPDATE identity.users
                SET profile_image_url = CASE
                    WHEN profile_image_url LIKE '{srcApi}%'
                        THEN '{dstApi}' || substr(profile_image_url, length('{srcApi}') + 1)
                    WHEN profile_image_url LIKE '{srcRelApi}%'
                        THEN '{dstRelApi}' || substr(profile_image_url, length('{srcRelApi}') + 1)
                    WHEN profile_image_url LIKE '{srcHost}%'
                        THEN '{dstHost}' || substr(profile_image_url, length('{srcHost}') + 1)
                    WHEN profile_image_url LIKE '{srcRelHost}%'
                        THEN '{dstRelHost}' || substr(profile_image_url, length('{srcRelHost}') + 1)
                    ELSE profile_image_url
                END
                WHERE profile_image_url LIKE '{srcApi}%'
                   OR profile_image_url LIKE '{srcRelApi}%'
                   OR profile_image_url LIKE '{srcHost}%'
                   OR profile_image_url LIKE '{srcRelHost}%';
            END
            $profile_img_backfill$;
            """
        );
    }
}
