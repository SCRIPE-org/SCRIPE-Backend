using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Identity.Infrastructure.Migrations.SqlServer;

/// <summary>Move customer grants in place, preserving IDs, grants, scope order and unrelated preferences.</summary>
public partial class PreserveCustomerAccountGrants : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder) =>
        Move(
            migrationBuilder,
            "users",
            "customer-accounts",
            "Identity.Users",
            "Identity.CustomerAccounts"
        );

    protected override void Down(MigrationBuilder migrationBuilder) =>
        Move(
            migrationBuilder,
            "customer-accounts",
            "users",
            "Identity.CustomerAccounts",
            "Identity.Users"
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
            throw new NotSupportedException("Customer grant reconciliation requires SqlServer.");

        // Only the four frozen literals above are substituted. The EF transaction owns all locks.
        migrationBuilder.Sql(
            $$"""
            IF @@TRANCOUNT = 0 OR ISNULL(HAS_PERMS_BY_NAME(DB_NAME(), 'DATABASE', 'VIEW DEFINITION'), 0) <> 1
                THROW 51100, 'Customer grant migration requires a transaction and full policy metadata visibility', 1;

            DECLARE @locked bigint;
            SELECT @locked = COUNT_BIG(*) FROM [identity].[Permissions] WITH (TABLOCKX, HOLDLOCK);
            SELECT @locked = COUNT_BIG(*) FROM [identity].[UserGroupRestrictions] WITH (TABLOCKX, HOLDLOCK);
            SELECT @locked = COUNT_BIG(*) FROM [identity].[MenuItems] WITH (TABLOCKX, HOLDLOCK);
            SELECT @locked = COUNT_BIG(*) FROM [identity].[Roles] WITH (TABLOCKX, HOLDLOCK);
            SELECT @locked = COUNT_BIG(*) FROM [identity].[Workspaces] WITH (TABLOCKX, HOLDLOCK);
            SELECT @locked = COUNT_BIG(*) FROM [identity].[PersonalAccessTokens] WITH (TABLOCKX, HOLDLOCK);
            SELECT @locked = COUNT_BIG(*) FROM [identity].[AdminDelegations] WITH (TABLOCKX, HOLDLOCK);
            SELECT @locked = COUNT_BIG(*) FROM [identity].[AdminPreferences] WITH (TABLOCKX, HOLDLOCK);
            IF EXISTS (
                SELECT 1 FROM sys.security_predicates AS p
                JOIN sys.security_policies AS s ON s.object_id = p.object_id
                WHERE s.is_enabled = 1 AND p.target_object_id IN (
                    OBJECT_ID(N'[identity].[Permissions]'), OBJECT_ID(N'[identity].[UserGroupRestrictions]'),
                    OBJECT_ID(N'[identity].[MenuItems]'), OBJECT_ID(N'[identity].[Roles]'),
                    OBJECT_ID(N'[identity].[Workspaces]'), OBJECT_ID(N'[identity].[PersonalAccessTokens]'),
                    OBJECT_ID(N'[identity].[AdminDelegations]'), OBJECT_ID(N'[identity].[AdminPreferences]')
                )
            )
                THROW 51101, 'Grant migration requires unfiltered access to all rows', 1;

            DECLARE @src nvarchar(32) = N'{{source}}', @dst nvarchar(32) = N'{{destination}}';
            DECLARE @enabled nvarchar(100) = N'{{oldFeature}}.Enabled', @unlock nvarchar(100) = N'{{oldFeature}}.Unlock.Enabled';
            DECLARE @nextEnabled nvarchar(100) = N'{{newFeature}}.Enabled', @nextUnlock nvarchar(100) = N'{{newFeature}}.Unlock.Enabled';
            DECLARE @spaces nvarchar(32) = NCHAR(9)+NCHAR(10)+NCHAR(11)+NCHAR(12)+NCHAR(13)+NCHAR(160)
                +NCHAR(133)+NCHAR(5760)+NCHAR(8192)+NCHAR(8193)+NCHAR(8194)+NCHAR(8195)+NCHAR(8196)
                +NCHAR(8197)+NCHAR(8198)+NCHAR(8199)+NCHAR(8200)+NCHAR(8201)+NCHAR(8202)+NCHAR(8232)
                +NCHAR(8233)+NCHAR(8239)+NCHAR(8287)+NCHAR(12288);
            DECLARE @actions TABLE (name nvarchar(50) COLLATE Latin1_General_100_BIN2 PRIMARY KEY);
            INSERT @actions VALUES (N'view'),(N'create'),(N'import'),(N'export'),(N'update'),(N'delete'),
                (N'unlock'),(N'reset_password'),(N'impersonate'),(N'assign_group');

            DECLARE @lists TABLE (kind char(1), id uniqueidentifier, payload nvarchar(max), PRIMARY KEY(kind,id));
            INSERT @lists
                SELECT 'P', Id, ScopesJson FROM [identity].[PersonalAccessTokens]
                UNION ALL SELECT 'D', Id, GrantedScopesJson FROM [identity].[AdminDelegations];
            IF EXISTS (
                SELECT 1 FROM @lists WHERE ISNULL(ISJSON(payload),0) <> 1
                    OR LEFT(LTRIM(TRANSLATE(payload, NCHAR(9)+NCHAR(10)+NCHAR(13), N'   ')),1) <> N'['
            )
                THROW 51102, 'Malformed customer scope list', 1;

            DECLARE @entries TABLE (
                kind char(1), id uniqueidentifier, ordinal int, code nvarchar(max) COLLATE Latin1_General_100_BIN2,
                jsonType int, PRIMARY KEY(kind,id,ordinal)
            );
            INSERT @entries SELECT l.kind,l.id,CONVERT(int,j.[key]),j.[value],j.[type]
                FROM @lists l CROSS APPLY OPENJSON(l.payload) j;
            IF EXISTS (SELECT 1 FROM @entries WHERE jsonType <> 1)
                THROW 51103, 'Scopes must be strings', 1;

            DECLARE @prefs TABLE (id uniqueidentifier PRIMARY KEY, payload nvarchar(max));
            INSERT @prefs SELECT Id, StartupPreferencesJson FROM [identity].[AdminPreferences]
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
                OR EXISTS (SELECT 1 FROM @contexts GROUP BY id,contextKey HAVING COUNT(*) > 1)
                THROW 51105, 'Malformed or duplicate startup context', 1;
            IF EXISTS (
                SELECT 1 FROM @contexts c CROSS APPLY OPENJSON(c.entry) f
                GROUP BY c.id,c.contextKey,f.[key] HAVING COUNT(*) > 1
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
                WHERE (kind='P' AND (norm.t=@dst OR (norm.t=@src AND (
                    token+N'!'<>@src+N'!' OR NOT EXISTS (SELECT 1 FROM @actions a WHERE a.name+N'!'=k.detail+N'!')))))
                   OR (kind='F' AND (norm.t LIKE LOWER(N'{{oldFeature}}.%' COLLATE Latin1_General_100_BIN2)
                       OR norm.t LIKE LOWER(N'{{newFeature}}.%' COLLATE Latin1_General_100_BIN2))
                       AND token+N'!' NOT IN (@enabled+N'!',@unlock+N'!'))
                   OR (kind IN ('B','C') AND (parts.prefix=@dst OR (parts.prefix=@src
                       AND NOT (kind='B' AND token+N'!'=@src+N'!')
                       AND NOT EXISTS (SELECT 1 FROM @actions a WHERE token+N'!'=@src+N'.'+a.name+N'!'))))
                   OR (kind='N' AND parts.route IN (detail+@src,detail+@dst) AND token+N'!'<>detail+@src+N'!')
                   OR (kind='T' AND parts.route IN (N'menu:'+@src,N'menu:'+@dst)
                       AND (detail+N'!'<>N'target!' OR token+N'!'<>N'menu:'+@src+N'!'))
            )
                THROW 51107, 'Occupied customer destination, unknown action or noncanonical source', 1;

            DECLARE @mapped TABLE (kind char(1), id uniqueidentifier, payload nvarchar(max), PRIMARY KEY(kind,id));
            INSERT @mapped
                SELECT kind,id,N'['+STRING_AGG(CAST(N'"' AS nvarchar(max))+STRING_ESCAPE(
                    CASE WHEN LEFT(code,LEN(@src)+1)=@src+N'.' THEN STUFF(code,1,LEN(@src),@dst) ELSE code END,
                    'json')+N'"',N',') WITHIN GROUP (ORDER BY ordinal)+N']'
                FROM @entries GROUP BY kind,id
                HAVING MAX(CASE WHEN LEFT(code,LEN(@src)+1)=@src+N'.' THEN 1 ELSE 0 END)=1;
            IF EXISTS (SELECT 1 FROM @mapped WHERE DATALENGTH(payload)>4000)
                THROW 51108, 'Updated customer scopes exceed 2000 UTF-16 code units', 1;

            INSERT @mapped
                SELECT 'S',id,N'{'+STRING_AGG(CAST(N'"' AS nvarchar(max))+STRING_ESCAPE(contextKey,'json')+N'":'
                    +CASE WHEN JSON_VALUE(entry,'$.target') COLLATE Latin1_General_100_BIN2=N'menu:'+@src
                        THEN JSON_MODIFY(entry,'strict $.target',N'menu:'+@dst) ELSE entry END,
                    N',') WITHIN GROUP (ORDER BY contextKey)+N'}'
                FROM @contexts GROUP BY id
                HAVING MAX(CASE WHEN JSON_VALUE(entry,'$.target') COLLATE Latin1_General_100_BIN2=N'menu:'+@src
                    THEN 1 ELSE 0 END)=1;
            IF EXISTS (
                SELECT 1 FROM @mapped WHERE kind='S' AND (
                    DATALENGTH(CONVERT(varchar(max),payload COLLATE Latin1_General_100_BIN2_UTF8))>4000
                    OR DATALENGTH(CONVERT(varchar(max),payload))>4000
                    OR CONVERT(nvarchar(max),CONVERT(varchar(max),payload)) COLLATE Latin1_General_100_BIN2
                        <> payload COLLATE Latin1_General_100_BIN2)
            )
                THROW 51109, 'Startup preference rewrite exceeds 4000 bytes or is lossy', 1;

            UPDATE [identity].[Permissions]
            SET Resource=CASE WHEN Resource COLLATE Latin1_General_100_BIN2=@src THEN @dst ELSE Resource END,
                RequiredFeature=CASE RequiredFeature COLLATE Latin1_General_100_BIN2
                    WHEN @enabled THEN @nextEnabled WHEN @unlock THEN @nextUnlock ELSE RequiredFeature END
            WHERE Resource COLLATE Latin1_General_100_BIN2=@src
                OR RequiredFeature COLLATE Latin1_General_100_BIN2 IN (@enabled,@unlock);

            UPDATE [identity].[UserGroupRestrictions]
            SET PermissionCode=STUFF(PermissionCode,1,LEN(@src),@dst)
            WHERE PermissionCode COLLATE Latin1_General_100_BIN2=@src
                OR LEFT(PermissionCode,LEN(@src)+1) COLLATE Latin1_General_100_BIN2=@src+N'.';

            UPDATE [identity].[MenuItems]
            SET FeatureFlag=CASE FeatureFlag COLLATE Latin1_General_100_BIN2
                    WHEN @enabled THEN @nextEnabled WHEN @unlock THEN @nextUnlock ELSE FeatureFlag END,
                Slug=CASE WHEN Slug COLLATE Latin1_General_100_BIN2=@src THEN @dst ELSE Slug END,
                Resource=CASE WHEN Resource COLLATE Latin1_General_100_BIN2=@src THEN @dst ELSE Resource END,
                Href=CASE WHEN Href COLLATE Latin1_General_100_BIN2=N'/'+@src THEN N'/'+@dst ELSE Href END
            WHERE Slug COLLATE Latin1_General_100_BIN2=@src OR Resource COLLATE Latin1_General_100_BIN2=@src
                OR Href COLLATE Latin1_General_100_BIN2=N'/'+@src
                OR FeatureFlag COLLATE Latin1_General_100_BIN2 IN (@enabled,@unlock);

            UPDATE [identity].[Workspaces]
            SET FeatureFlag=CASE FeatureFlag COLLATE Latin1_General_100_BIN2
                    WHEN @enabled THEN @nextEnabled WHEN @unlock THEN @nextUnlock ELSE FeatureFlag END,
                HomeRoute=CASE WHEN HomeRoute COLLATE Latin1_General_100_BIN2=N'/'+@src THEN N'/'+@dst ELSE HomeRoute END,
                PlatformHomeRoute=CASE WHEN PlatformHomeRoute COLLATE Latin1_General_100_BIN2=N'/'+@src
                    THEN N'/'+@dst ELSE PlatformHomeRoute END,
                RequiredPermission=CASE WHEN LEFT(RequiredPermission,LEN(@src)+1) COLLATE Latin1_General_100_BIN2=@src+N'.'
                    THEN STUFF(RequiredPermission,1,LEN(@src),@dst) ELSE RequiredPermission END
            WHERE HomeRoute COLLATE Latin1_General_100_BIN2=N'/'+@src
                OR PlatformHomeRoute COLLATE Latin1_General_100_BIN2=N'/'+@src
                OR LEFT(RequiredPermission,LEN(@src)+1) COLLATE Latin1_General_100_BIN2=@src+N'.'
                OR FeatureFlag COLLATE Latin1_General_100_BIN2 IN (@enabled,@unlock);

            UPDATE [identity].[Roles] SET DefaultLandingTarget=N'menu:'+@dst
            WHERE DefaultLandingTarget COLLATE Latin1_General_100_BIN2=N'menu:'+@src;
            UPDATE p SET ScopesJson=m.payload FROM [identity].[PersonalAccessTokens] p
            JOIN @mapped m ON m.kind='P' AND m.id=p.Id;
            UPDATE d SET GrantedScopesJson=m.payload FROM [identity].[AdminDelegations] d
            JOIN @mapped m ON m.kind='D' AND m.id=d.Id;
            UPDATE p SET StartupPreferencesJson=m.payload FROM [identity].[AdminPreferences] p
            JOIN @mapped m ON m.kind='S' AND m.id=p.Id;
            """
        );
    }
}
