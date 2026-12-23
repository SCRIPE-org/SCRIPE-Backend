using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Identity.Infrastructure.Migrations.SqlServer;

/// <summary>Move operational user grants in place, preserving IDs, grants, scope order and unrelated preferences.</summary>
public partial class PreserveOperationalUserGrants : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder) =>
        Move(
            migrationBuilder,
            "admins",
            "users",
            "Identity.Admins",
            "Identity.Users"
        );

    protected override void Down(MigrationBuilder migrationBuilder) =>
        Move(
            migrationBuilder,
            "users",
            "admins",
            "Identity.Users",
            "Identity.Admins"
        );

    private static void Move(
        MigrationBuilder migrationBuilder,
        string source,
        string destination,
        string oldFeature,
        string newFeature
    )
    {
        if (migrationBuilder.ActiveProvider != "Microsoft.EntityFrameworkCore.SqlServer")
            throw new NotSupportedException("Operational user grant reconciliation requires SqlServer.");

        // Only the four frozen literals above are substituted. The EF transaction owns all locks.
        migrationBuilder.Sql(
            $$"""
            IF @@TRANCOUNT = 0 OR ISNULL(HAS_PERMS_BY_NAME(DB_NAME(), 'DATABASE', 'VIEW DEFINITION'), 0) <> 1
                THROW 51100, 'Operational user grant migration requires a transaction and full policy metadata visibility', 1;

            DECLARE @locked bigint;
            SELECT @locked = COUNT_BIG(*) FROM [identity].[Permissions] WITH (TABLOCKX, HOLDLOCK);
            SELECT @locked = COUNT_BIG(*) FROM [identity].[UserGroupRestrictions] WITH (TABLOCKX, HOLDLOCK);
            SELECT @locked = COUNT_BIG(*) FROM [identity].[MenuItems] WITH (TABLOCKX, HOLDLOCK);
            SELECT @locked = COUNT_BIG(*) FROM [identity].[Roles] WITH (TABLOCKX, HOLDLOCK);
            SELECT @locked = COUNT_BIG(*) FROM [identity].[Workspaces] WITH (TABLOCKX, HOLDLOCK);
            SELECT @locked = COUNT_BIG(*) FROM [identity].[PersonalAccessTokens] WITH (TABLOCKX, HOLDLOCK);
            SELECT @locked = COUNT_BIG(*) FROM [identity].[UserDelegations] WITH (TABLOCKX, HOLDLOCK);
            SELECT @locked = COUNT_BIG(*) FROM [identity].[UserPreferences] WITH (TABLOCKX, HOLDLOCK);
            IF EXISTS (
                SELECT 1 FROM sys.security_predicates AS p
                JOIN sys.security_policies AS s ON s.object_id = p.object_id
                WHERE s.is_enabled = 1 AND p.target_object_id IN (
                    OBJECT_ID(N'[identity].[Permissions]'), OBJECT_ID(N'[identity].[UserGroupRestrictions]'),
                    OBJECT_ID(N'[identity].[MenuItems]'), OBJECT_ID(N'[identity].[Roles]'),
                    OBJECT_ID(N'[identity].[Workspaces]'), OBJECT_ID(N'[identity].[PersonalAccessTokens]'),
                    OBJECT_ID(N'[identity].[UserDelegations]'), OBJECT_ID(N'[identity].[UserPreferences]')
                )
            )
                THROW 51101, 'Grant migration requires unfiltered access to all rows', 1;

            DECLARE @src nvarchar(32) = N'{{source}}', @dst nvarchar(32) = N'{{destination}}';
            DECLARE @spaces nvarchar(32) = NCHAR(9)+NCHAR(10)+NCHAR(11)+NCHAR(12)+NCHAR(13)+NCHAR(160)
                +NCHAR(133)+NCHAR(5760)+NCHAR(8192)+NCHAR(8193)+NCHAR(8194)+NCHAR(8195)+NCHAR(8196)
                +NCHAR(8197)+NCHAR(8198)+NCHAR(8199)+NCHAR(8200)+NCHAR(8201)+NCHAR(8202)+NCHAR(8232)
                +NCHAR(8233)+NCHAR(8239)+NCHAR(8287)+NCHAR(12288);
            DECLARE @actions TABLE (name nvarchar(50) COLLATE Latin1_General_100_BIN2 PRIMARY KEY);
            INSERT @actions VALUES (N'view'),(N'view_details'),(N'create'),(N'update'),(N'delete'),
                (N'assign_roles'),(N'reset_password'),(N'bulk_activate'),(N'bulk_deactivate'),
                (N'bulk_delete'),(N'impersonate'),(N'transfer'),(N'import'),(N'export');
            DECLARE @retained TABLE (code nvarchar(100) COLLATE Latin1_General_100_BIN2 PRIMARY KEY);
            INSERT @retained VALUES (N'admins.read'),(N'admins.break_glass');
            DECLARE @features TABLE (
                oldCode nvarchar(100) COLLATE Latin1_General_100_BIN2 PRIMARY KEY,
                newCode nvarchar(100) COLLATE Latin1_General_100_BIN2 NOT NULL
            );
            INSERT @features
                SELECT N'{{oldFeature}}.'+suffix, N'{{newFeature}}.'+suffix
                FROM (VALUES (N'Enabled'),(N'MaxPerTenant'),(N'Transfer.Enabled'),
                    (N'ResetPassword.Enabled')) AS suffixes(suffix);

            DECLARE @lists TABLE (kind char(1), id uniqueidentifier, payload nvarchar(max), PRIMARY KEY(kind,id));
            INSERT @lists
                SELECT 'P', Id, ScopesJson FROM [identity].[PersonalAccessTokens]
                UNION ALL SELECT 'D', Id, GrantedScopesJson FROM [identity].[UserDelegations];
            IF EXISTS (
                SELECT 1 FROM @lists WHERE ISNULL(ISJSON(payload),0) <> 1
                    OR LEFT(LTRIM(TRANSLATE(payload, NCHAR(9)+NCHAR(10)+NCHAR(13), N'   ')),1) <> N'['
            )
                THROW 51102, 'Malformed operational scope list', 1;

            DECLARE @entries TABLE (
                kind char(1), id uniqueidentifier, ordinal int, code nvarchar(max) COLLATE Latin1_General_100_BIN2,
                jsonType int, PRIMARY KEY(kind,id,ordinal)
            );
            INSERT @entries SELECT l.kind,l.id,CONVERT(int,j.[key]),j.[value],j.[type]
                FROM @lists l CROSS APPLY OPENJSON(l.payload) j;
            IF EXISTS (SELECT 1 FROM @entries WHERE jsonType <> 1)
                THROW 51103, 'Scopes must be strings', 1;

            DECLARE @prefs TABLE (id uniqueidentifier PRIMARY KEY, payload nvarchar(max));
            INSERT @prefs SELECT Id, StartupPreferencesJson FROM [identity].[UserPreferences]
                WHERE LEN(StartupPreferencesJson) > 0;
            IF EXISTS (
                SELECT 1 FROM @prefs WHERE ISJSON(payload) <> 1
                    OR LEFT(LTRIM(TRANSLATE(payload, NCHAR(9)+NCHAR(10)+NCHAR(13), N'   ')),1) <> N'{'
            )
                THROW 51104, 'Malformed startup preferences', 1;

            DECLARE @contexts TABLE (
                id uniqueidentifier, contextKey nvarchar(4000) COLLATE Latin1_General_100_BIN2,
                entry nvarchar(max) COLLATE Latin1_General_100_BIN2, jsonType int
            );
            INSERT @contexts SELECT p.id,j.[key],j.[value],j.[type] FROM @prefs p CROSS APPLY OPENJSON(p.payload) j;
            IF EXISTS (SELECT 1 FROM @contexts WHERE jsonType <> 5)
                OR EXISTS (SELECT 1 FROM @contexts GROUP BY id,contextKey+N'!' HAVING COUNT(*) > 1)
                THROW 51105, 'Malformed or duplicate startup context', 1;
            IF EXISTS (
                SELECT 1 FROM @contexts c CROSS APPLY OPENJSON(c.entry) f
                GROUP BY c.id,c.contextKey+N'!',f.[key] COLLATE Latin1_General_100_BIN2+N'!' HAVING COUNT(*) > 1
            )
                THROW 51106, 'Duplicate startup preference field', 1;

            -- Check every affected key using ordinal comparisons. A sentinel also distinguishes trailing spaces.
            DECLARE @keys TABLE (
                kind char(1), token nvarchar(max) COLLATE Latin1_General_100_BIN2,
                detail nvarchar(4000) COLLATE Latin1_General_100_BIN2 NULL
            );
            INSERT @keys
                SELECT 'P',Resource,[Action] FROM [identity].[Permissions]
                UNION ALL SELECT 'F',RequiredFeature,NULL FROM [identity].[Permissions]
                UNION ALL SELECT 'F',FeatureFlag,NULL FROM [identity].[MenuItems]
                UNION ALL SELECT 'F',FeatureFlag,NULL FROM [identity].[Workspaces]
                UNION ALL SELECT 'B',PermissionCode,NULL FROM [identity].[UserGroupRestrictions]
                UNION ALL SELECT 'C',RequiredPermission,NULL FROM [identity].[Workspaces]
                UNION ALL SELECT 'N',Slug,N'' FROM [identity].[MenuItems]
                UNION ALL SELECT 'N',Resource,N'' FROM [identity].[MenuItems]
                UNION ALL SELECT 'N',Href,N'/' FROM [identity].[MenuItems]
                UNION ALL SELECT 'N',DefaultLandingTarget,N'menu:' FROM [identity].[Roles]
                UNION ALL SELECT 'N',HomeRoute,N'/' FROM [identity].[Workspaces]
                UNION ALL SELECT 'N',PlatformHomeRoute,N'/' FROM [identity].[Workspaces];
            INSERT @keys SELECT 'C',code,NULL FROM @entries;
            INSERT @keys SELECT 'T', f.[value], f.[key] FROM @contexts c CROSS APPLY OPENJSON(c.entry) f
                WHERE LOWER(REPLACE(TRANSLATE(f.[key] COLLATE Latin1_General_100_BIN2, @spaces,
                    REPLICATE(N' ', LEN(@spaces))), N' ', N'')) = N'target';

            IF EXISTS (
                SELECT 1 FROM @keys k
                CROSS APPLY (SELECT LOWER(REPLACE(TRANSLATE(ISNULL(k.token,N''),@spaces,
                    REPLICATE(N' ',LEN(@spaces))),N' ',N''))) norm(t)
                CROSS APPLY (SELECT LEFT(norm.t,CHARINDEX(N'.',norm.t+N'.')-1),
                    LEFT(norm.t,LEN(norm.t)+1-PATINDEX(N'%[^/]%',REVERSE(norm.t)+N'!'))) parts(prefix,route)
                WHERE (kind='P' AND norm.t IN (@src,@dst)
                       AND NOT EXISTS (SELECT 1 FROM @retained r WHERE r.code+N'!'=token+N'.'+detail+N'!')
                       AND NOT (token+N'!'=@src+N'!'
                           AND EXISTS (SELECT 1 FROM @actions a WHERE a.name+N'!'=detail+N'!')))
                   OR (kind='F' AND (norm.t LIKE LOWER(N'{{oldFeature}}.%' COLLATE Latin1_General_100_BIN2)
                       OR norm.t LIKE LOWER(N'{{newFeature}}.%' COLLATE Latin1_General_100_BIN2))
                       AND NOT EXISTS (SELECT 1 FROM @features f WHERE f.oldCode+N'!'=token+N'!'))
                   OR (kind IN ('B','C') AND parts.prefix IN (@src,@dst)
                       AND NOT EXISTS (SELECT 1 FROM @retained r WHERE r.code+N'!'=token+N'!')
                       AND NOT (kind='B' AND token+N'!'=@src+N'!')
                       AND NOT EXISTS (SELECT 1 FROM @actions a WHERE token+N'!'=@src+N'.'+a.name+N'!'))
                   OR (kind='N' AND parts.route IN (detail+@src,detail+@dst) AND token+N'!'<>detail+@src+N'!')
                   OR (kind='T' AND parts.route IN (N'menu:'+@src,N'menu:'+@dst)
                       AND (detail+N'!'<>N'target!' OR token+N'!'<>N'menu:'+@src+N'!'))
            )
                THROW 51107, 'Occupied operational destination, unknown action or noncanonical source', 1;

            DECLARE @mapped TABLE (kind char(1), id uniqueidentifier, payload nvarchar(max), PRIMARY KEY(kind,id));
            INSERT @mapped
                SELECT kind,id,N'['+STRING_AGG(CAST(N'"' AS nvarchar(max))+STRING_ESCAPE(
                    CASE WHEN a.name IS NOT NULL THEN @dst+N'.'+a.name ELSE code END,
                    'json')+N'"',N',') WITHIN GROUP (ORDER BY ordinal)+N']'
                FROM @entries e
                LEFT JOIN @actions a ON e.code+N'!'=@src+N'.'+a.name+N'!'
                GROUP BY kind,id
                HAVING COUNT(a.name)>0;
            IF EXISTS (SELECT 1 FROM @mapped WHERE DATALENGTH(payload)>4000)
                THROW 51108, 'Updated operational scopes exceed 2000 UTF-16 code units', 1;

            INSERT @mapped
                SELECT 'S',id,N'{'+STRING_AGG(CAST(N'"' AS nvarchar(max))+STRING_ESCAPE(contextKey,'json')+N'":'
                    +CASE WHEN JSON_VALUE(entry,'$.target') COLLATE Latin1_General_100_BIN2+N'!'=N'menu:'+@src+N'!'
                        THEN JSON_MODIFY(entry,'strict $.target',N'menu:'+@dst) ELSE entry END,
                    N',') WITHIN GROUP (ORDER BY contextKey)+N'}'
                FROM @contexts GROUP BY id
                HAVING MAX(CASE WHEN JSON_VALUE(entry,'$.target') COLLATE Latin1_General_100_BIN2+N'!'=N'menu:'+@src+N'!'
                    THEN 1 ELSE 0 END)=1;
            IF EXISTS (
                SELECT 1 FROM @mapped WHERE kind='S' AND (
                    DATALENGTH(CONVERT(varchar(max),payload COLLATE Latin1_General_100_BIN2_UTF8))>4000
                    OR DATALENGTH(CONVERT(varchar(max),payload))>4000
                    OR CONVERT(nvarchar(max),CONVERT(varchar(max),payload)) COLLATE Latin1_General_100_BIN2
                        <> payload COLLATE Latin1_General_100_BIN2)
            )
                THROW 51109, 'Startup preference rewrite exceeds 4000 bytes or is lossy', 1;

            UPDATE p
            SET Resource=CASE WHEN a.name IS NOT NULL THEN @dst ELSE p.Resource END,
                RequiredFeature=COALESCE(f.newCode,p.RequiredFeature)
            FROM [identity].[Permissions] p
            LEFT JOIN @actions a ON p.Resource COLLATE Latin1_General_100_BIN2+N'!'=@src+N'!'
                AND p.[Action] COLLATE Latin1_General_100_BIN2+N'!'=a.name+N'!'
            LEFT JOIN @features f ON p.RequiredFeature COLLATE Latin1_General_100_BIN2+N'!'=f.oldCode+N'!'
            WHERE a.name IS NOT NULL OR f.oldCode IS NOT NULL;

            UPDATE r
            SET PermissionCode=STUFF(r.PermissionCode,1,LEN(@src),@dst)
            FROM [identity].[UserGroupRestrictions] r
            WHERE r.PermissionCode COLLATE Latin1_General_100_BIN2+N'!'=@src+N'!'
                OR EXISTS (SELECT 1 FROM @actions a
                    WHERE r.PermissionCode COLLATE Latin1_General_100_BIN2+N'!'=@src+N'.'+a.name+N'!');

            UPDATE m
            SET FeatureFlag=COALESCE(f.newCode,m.FeatureFlag),
                Slug=CASE WHEN m.Slug COLLATE Latin1_General_100_BIN2+N'!'=@src+N'!' THEN @dst ELSE m.Slug END,
                Resource=CASE WHEN m.Resource COLLATE Latin1_General_100_BIN2+N'!'=@src+N'!' THEN @dst ELSE m.Resource END,
                Href=CASE WHEN m.Href COLLATE Latin1_General_100_BIN2+N'!'=N'/'+@src+N'!' THEN N'/'+@dst ELSE m.Href END
            FROM [identity].[MenuItems] m
            LEFT JOIN @features f ON m.FeatureFlag COLLATE Latin1_General_100_BIN2+N'!'=f.oldCode+N'!'
            WHERE m.Slug COLLATE Latin1_General_100_BIN2+N'!'=@src+N'!'
                OR m.Resource COLLATE Latin1_General_100_BIN2+N'!'=@src+N'!'
                OR m.Href COLLATE Latin1_General_100_BIN2+N'!'=N'/'+@src+N'!'
                OR f.oldCode IS NOT NULL;

            UPDATE w
            SET FeatureFlag=COALESCE(f.newCode,w.FeatureFlag),
                HomeRoute=CASE WHEN w.HomeRoute COLLATE Latin1_General_100_BIN2+N'!'=N'/'+@src+N'!'
                    THEN N'/'+@dst ELSE w.HomeRoute END,
                PlatformHomeRoute=CASE WHEN w.PlatformHomeRoute COLLATE Latin1_General_100_BIN2+N'!'=N'/'+@src+N'!'
                    THEN N'/'+@dst ELSE w.PlatformHomeRoute END,
                RequiredPermission=CASE WHEN a.name IS NOT NULL THEN @dst+N'.'+a.name ELSE w.RequiredPermission END
            FROM [identity].[Workspaces] w
            LEFT JOIN @actions a ON w.RequiredPermission COLLATE Latin1_General_100_BIN2+N'!'=@src+N'.'+a.name+N'!'
            LEFT JOIN @features f ON w.FeatureFlag COLLATE Latin1_General_100_BIN2+N'!'=f.oldCode+N'!'
            WHERE w.HomeRoute COLLATE Latin1_General_100_BIN2+N'!'=N'/'+@src+N'!'
                OR w.PlatformHomeRoute COLLATE Latin1_General_100_BIN2+N'!'=N'/'+@src+N'!'
                OR a.name IS NOT NULL OR f.oldCode IS NOT NULL;

            UPDATE [identity].[Roles] SET DefaultLandingTarget=N'menu:'+@dst
            WHERE DefaultLandingTarget COLLATE Latin1_General_100_BIN2+N'!'=N'menu:'+@src+N'!';
            UPDATE p SET ScopesJson=m.payload FROM [identity].[PersonalAccessTokens] p
            JOIN @mapped m ON m.kind='P' AND m.id=p.Id;
            UPDATE d SET GrantedScopesJson=m.payload FROM [identity].[UserDelegations] d
            JOIN @mapped m ON m.kind='D' AND m.id=d.Id;
            UPDATE p SET StartupPreferencesJson=m.payload FROM [identity].[UserPreferences] p
            JOIN @mapped m ON m.kind='S' AND m.id=p.Id;
            """
        );
    }
}
