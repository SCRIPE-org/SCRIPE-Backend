using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Identity.Infrastructure.Migrations.SqlServer;

/// <summary>
/// Reconciles PartyKernel workspace, menu, feature, renamed permission grants, and resource-scoped
/// FLS field tokens (<c>RestrictedFieldsJson</c> on <c>UserGroupRestrictions</c> and
/// <c>RolePermissions</c>) to Contacts in place.
/// Preserves row IDs, grant links, retained contact-points/merge-candidates permissions, and historical
/// AuditLogs.ModuleTag = 'PartyKernel' (D-XMOD).
/// </summary>
public partial class PreserveContactsIdentityGrants : Migration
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
        {
            throw new NotSupportedException("Contacts grant reconciliation requires SqlServer.");
        }

        var srcMod = reverse ? "Contacts" : "PartyKernel";
        var dstMod = reverse ? "PartyKernel" : "Contacts";
        var srcWs = reverse ? "contacts" : "party-kernel";
        var dstWs = reverse ? "party-kernel" : "contacts";
        var srcGroupSlug = reverse ? "contacts-group" : "party-kernel-group";
        var dstGroupSlug = reverse ? "party-kernel-group" : "contacts-group";
        var srcDirSlug = reverse ? "contacts-directory" : "parties";
        var dstDirSlug = reverse ? "parties" : "contacts-directory";
        var srcDirHref = reverse ? "/contacts/directory" : "/party-kernel/parties";
        var dstDirHref = reverse ? "/party-kernel/parties" : "/contacts/directory";

        var resValues = reverse
            ? """
                (N'contacts', N'parties'),
                (N'person-profiles', N'party-people'),
                (N'organization-profiles', N'party-organizations'),
                (N'contact-roles', N'party-roles'),
                (N'contact-relationships', N'party-relationships')
                """
            : """
                (N'parties', N'contacts'),
                (N'party-people', N'person-profiles'),
                (N'party-organizations', N'organization-profiles'),
                (N'party-roles', N'contact-roles'),
                (N'party-relationships', N'contact-relationships')
                """;

        var codeValues = reverse
            ? """
                (N'contacts.view', N'parties.view'),
                (N'contacts.create', N'parties.create'),
                (N'contacts.update', N'parties.update'),
                (N'contacts.delete', N'parties.delete'),
                (N'contacts.audit', N'parties.audit'),
                (N'contacts.import', N'parties.import'),
                (N'contacts.export', N'parties.export'),
                (N'person-profiles.view', N'party-people.view'),
                (N'person-profiles.create', N'party-people.create'),
                (N'person-profiles.update', N'party-people.update'),
                (N'person-profiles.delete', N'party-people.delete'),
                (N'person-profiles.import', N'party-people.import'),
                (N'person-profiles.export', N'party-people.export'),
                (N'organization-profiles.view', N'party-organizations.view'),
                (N'organization-profiles.create', N'party-organizations.create'),
                (N'organization-profiles.update', N'party-organizations.update'),
                (N'organization-profiles.delete', N'party-organizations.delete'),
                (N'organization-profiles.import', N'party-organizations.import'),
                (N'organization-profiles.export', N'party-organizations.export'),
                (N'contact-roles.view', N'party-roles.view'),
                (N'contact-roles.create', N'party-roles.create'),
                (N'contact-roles.update', N'party-roles.update'),
                (N'contact-roles.delete', N'party-roles.delete'),
                (N'contact-relationships.view', N'party-relationships.view'),
                (N'contact-relationships.create', N'party-relationships.create'),
                (N'contact-relationships.update', N'party-relationships.update'),
                (N'contact-relationships.delete', N'party-relationships.delete')
                """
            : """
                (N'parties.view', N'contacts.view'),
                (N'parties.create', N'contacts.create'),
                (N'parties.update', N'contacts.update'),
                (N'parties.delete', N'contacts.delete'),
                (N'parties.audit', N'contacts.audit'),
                (N'parties.import', N'contacts.import'),
                (N'parties.export', N'contacts.export'),
                (N'party-people.view', N'person-profiles.view'),
                (N'party-people.create', N'person-profiles.create'),
                (N'party-people.update', N'person-profiles.update'),
                (N'party-people.delete', N'person-profiles.delete'),
                (N'party-people.import', N'person-profiles.import'),
                (N'party-people.export', N'person-profiles.export'),
                (N'party-organizations.view', N'organization-profiles.view'),
                (N'party-organizations.create', N'organization-profiles.create'),
                (N'party-organizations.update', N'organization-profiles.update'),
                (N'party-organizations.delete', N'organization-profiles.delete'),
                (N'party-organizations.import', N'organization-profiles.import'),
                (N'party-organizations.export', N'organization-profiles.export'),
                (N'party-roles.view', N'contact-roles.view'),
                (N'party-roles.create', N'contact-roles.create'),
                (N'party-roles.update', N'contact-roles.update'),
                (N'party-roles.delete', N'contact-roles.delete'),
                (N'party-relationships.view', N'contact-relationships.view'),
                (N'party-relationships.create', N'contact-relationships.create'),
                (N'party-relationships.update', N'contact-relationships.update'),
                (N'party-relationships.delete', N'contact-relationships.delete')
                """;

        var featureValues = reverse
            ? """
                (N'Contacts.Access', N'PartyKernel.Access'),
                (N'Contacts.Enabled', N'PartyKernel.Enabled'),
                (N'Contacts.Contacts.MaxPerTenant', N'PartyKernel.Parties.MaxPerTenant'),
                (N'Contacts.DataImport', N'PartyKernel.DataImport')
                """
            : """
                (N'PartyKernel.Access', N'Contacts.Access'),
                (N'PartyKernel.Enabled', N'Contacts.Enabled'),
                (N'PartyKernel.Parties.MaxPerTenant', N'Contacts.Contacts.MaxPerTenant'),
                (N'PartyKernel.DataImport', N'Contacts.DataImport')
                """;

        var flsValues = reverse
            ? """
                (N'contacts', N'linkedUserId', N'linkedAdminId'),
                (N'person-profiles', N'contactId', N'partyId'),
                (N'organization-profiles', N'contactId', N'partyId'),
                (N'contact-points', N'contactId', N'partyId'),
                (N'contact-roles', N'contactId', N'partyId'),
                (N'contact-relationships', N'sourceContactId', N'sourcePartyId'),
                (N'contact-relationships', N'targetContactId', N'targetPartyId'),
                (N'merge-candidates', N'primaryContactId', N'primaryPartyId'),
                (N'merge-candidates', N'duplicateContactId', N'duplicatePartyId')
                """
            : """
                (N'parties', N'linkedAdminId', N'linkedUserId'),
                (N'party-people', N'partyId', N'contactId'),
                (N'party-organizations', N'partyId', N'contactId'),
                (N'contact-points', N'partyId', N'contactId'),
                (N'party-roles', N'partyId', N'contactId'),
                (N'party-relationships', N'sourcePartyId', N'sourceContactId'),
                (N'party-relationships', N'targetPartyId', N'targetContactId'),
                (N'merge-candidates', N'primaryPartyId', N'primaryContactId'),
                (N'merge-candidates', N'duplicatePartyId', N'duplicateContactId')
                """;

        migrationBuilder.Sql(
            $$"""
            IF @@TRANCOUNT = 0 OR ISNULL(HAS_PERMS_BY_NAME(DB_NAME(), 'DATABASE', 'VIEW DEFINITION'), 0) <> 1
                THROW 51100, 'Contacts grant migration requires a transaction and full policy metadata visibility', 1;

            DECLARE @locked bigint;
            SELECT @locked = COUNT_BIG(*) FROM [identity].[Permissions] WITH (TABLOCKX, HOLDLOCK);
            SELECT @locked = COUNT_BIG(*) FROM [identity].[RolePermissions] WITH (TABLOCKX, HOLDLOCK);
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
                WHERE (s.is_enabled = 1 OR s.is_schema_bound = 1) AND p.target_object_id IN (
                    OBJECT_ID(N'[identity].[Permissions]'), OBJECT_ID(N'[identity].[RolePermissions]'),
                    OBJECT_ID(N'[identity].[UserGroupRestrictions]'),
                    OBJECT_ID(N'[identity].[MenuItems]'), OBJECT_ID(N'[identity].[Roles]'),
                    OBJECT_ID(N'[identity].[Workspaces]'), OBJECT_ID(N'[identity].[PersonalAccessTokens]'),
                    OBJECT_ID(N'[identity].[UserDelegations]'), OBJECT_ID(N'[identity].[UserPreferences]')
                )
            )
                THROW 51101, 'Contacts grant migration requires unfiltered access to all rows', 1;

            DECLARE @srcMod nvarchar(50) = N'{{srcMod}}', @dstMod nvarchar(50) = N'{{dstMod}}';
            DECLARE @srcWs nvarchar(50) = N'{{srcWs}}', @dstWs nvarchar(50) = N'{{dstWs}}';
            DECLARE @srcGroup nvarchar(100) = N'{{srcGroupSlug}}', @dstGroup nvarchar(100) = N'{{dstGroupSlug}}';
            DECLARE @srcDir nvarchar(100) = N'{{srcDirSlug}}', @dstDir nvarchar(100) = N'{{dstDirSlug}}';
            DECLARE @srcDirHref nvarchar(500) = N'{{srcDirHref}}', @dstDirHref nvarchar(500) = N'{{dstDirHref}}';
            DECLARE @spaces nvarchar(32) = NCHAR(9)+NCHAR(10)+NCHAR(11)+NCHAR(12)+NCHAR(13)+NCHAR(160)
                +NCHAR(133)+NCHAR(5760)+NCHAR(8192)+NCHAR(8193)+NCHAR(8194)+NCHAR(8195)+NCHAR(8196)
                +NCHAR(8197)+NCHAR(8198)+NCHAR(8199)+NCHAR(8200)+NCHAR(8201)+NCHAR(8202)+NCHAR(8232)
                +NCHAR(8233)+NCHAR(8239)+NCHAR(8287)+NCHAR(12288);

            DECLARE @resMap TABLE (
                src nvarchar(100) COLLATE Latin1_General_100_BIN2 PRIMARY KEY,
                dst nvarchar(100) COLLATE Latin1_General_100_BIN2 NOT NULL
            );
            INSERT INTO @resMap VALUES
            {{resValues}};

            DECLARE @codeMap TABLE (
                src nvarchar(150) COLLATE Latin1_General_100_BIN2 PRIMARY KEY,
                dst nvarchar(150) COLLATE Latin1_General_100_BIN2 NOT NULL
            );
            INSERT INTO @codeMap VALUES
            {{codeValues}};

            DECLARE @retained TABLE (code nvarchar(150) COLLATE Latin1_General_100_BIN2 PRIMARY KEY);
            INSERT INTO @retained VALUES
                (N'contact-points.view'),(N'contact-points.create'),(N'contact-points.update'),
                (N'contact-points.delete'),(N'contact-points.import'),(N'contact-points.export'),
                (N'merge-candidates.view'),(N'merge-candidates.create'),(N'merge-candidates.update'),
                (N'merge-candidates.delete');

            DECLARE @retainedRes TABLE (res nvarchar(100) COLLATE Latin1_General_100_BIN2 PRIMARY KEY);
            INSERT INTO @retainedRes VALUES (N'contact-points'),(N'merge-candidates');

            DECLARE @legacyTails TABLE (tail nvarchar(100) COLLATE Latin1_General_100_BIN2 PRIMARY KEY);
            INSERT INTO @legacyTails VALUES
                (N'party-people'),(N'party-organizations'),(N'party-roles'),
                (N'party-relationships'),(N'contact-points'),(N'merge-candidates');

            DECLARE @features TABLE (
                oldCode nvarchar(100) COLLATE Latin1_General_100_BIN2 PRIMARY KEY,
                newCode nvarchar(100) COLLATE Latin1_General_100_BIN2 NOT NULL
            );
            INSERT INTO @features VALUES
            {{featureValues}};

            DECLARE @flsMap TABLE (
                res nvarchar(100) COLLATE Latin1_General_100_BIN2 NOT NULL,
                oldField nvarchar(100) COLLATE Latin1_General_100_BIN2 NOT NULL,
                newField nvarchar(100) COLLATE Latin1_General_100_BIN2 NOT NULL,
                PRIMARY KEY (res, oldField)
            );
            INSERT INTO @flsMap VALUES
            {{flsValues}};

            DECLARE @lists TABLE (kind char(1), id uniqueidentifier, payload nvarchar(max), PRIMARY KEY(kind,id));
            INSERT @lists
                SELECT 'P', Id, ScopesJson FROM [identity].[PersonalAccessTokens]
                UNION ALL SELECT 'D', Id, GrantedScopesJson FROM [identity].[UserDelegations];
            IF EXISTS (
                SELECT 1 FROM @lists WHERE ISNULL(ISJSON(payload),0) <> 1
                    OR LEFT(LTRIM(TRANSLATE(payload, NCHAR(9)+NCHAR(10)+NCHAR(13), N'   ')),1) <> N'['
            )
                THROW 51102, 'Malformed permission scope list', 1;

            DECLARE @entries TABLE (
                kind char(1), id uniqueidentifier, ordinal int, code nvarchar(max) COLLATE Latin1_General_100_BIN2,
                jsonType int, PRIMARY KEY(kind,id,ordinal)
            );
            INSERT @entries SELECT l.kind,l.id,CONVERT(int,j.[key]),j.[value],j.[type]
                FROM @lists l CROSS APPLY OPENJSON(l.payload) j;
            IF EXISTS (SELECT 1 FROM @entries WHERE jsonType <> 1)
                THROW 51103, 'Scopes must be strings', 1;

            -- SEC-P03-01: Collect & validate resource-scoped FLS restricted_fields_json BEFORE renaming resource/code.
            DECLARE @flsRows TABLE (
                kind char(1) NOT NULL,
                id uniqueidentifier NOT NULL,
                res nvarchar(100) COLLATE Latin1_General_100_BIN2 NOT NULL,
                payload nvarchar(max) NOT NULL,
                PRIMARY KEY (kind, id)
            );
            INSERT INTO @flsRows (kind, id, res, payload)
                SELECT 'G', ugr.Id,
                    LEFT(ugr.PermissionCode, CHARINDEX(N'.', ugr.PermissionCode + N'.') - 1),
                    ugr.RestrictedFieldsJson
                FROM [identity].[UserGroupRestrictions] ugr
                WHERE EXISTS (
                    SELECT 1 FROM @flsMap fm
                    WHERE fm.res+N'!' = LEFT(ugr.PermissionCode, CHARINDEX(N'.', ugr.PermissionCode + N'.') - 1) COLLATE Latin1_General_100_BIN2+N'!'
                )
                  AND LEN(REPLACE(TRANSLATE(ISNULL(ugr.RestrictedFieldsJson, N''), @spaces, REPLICATE(N' ', LEN(@spaces))), N' ', N'')) > 0
                UNION ALL
                SELECT 'R', rp.Id, p.Resource, rp.RestrictedFieldsJson
                FROM [identity].[RolePermissions] rp
                INNER JOIN [identity].[Permissions] p ON p.Id = rp.PermissionId
                WHERE EXISTS (
                    SELECT 1 FROM @flsMap fm
                    WHERE fm.res+N'!' = p.Resource COLLATE Latin1_General_100_BIN2+N'!'
                )
                  AND LEN(REPLACE(TRANSLATE(ISNULL(rp.RestrictedFieldsJson, N''), @spaces, REPLICATE(N' ', LEN(@spaces))), N' ', N'')) > 0;

            IF EXISTS (
                SELECT 1 FROM @flsRows WHERE ISNULL(ISJSON(payload), 0) <> 1
                    OR LEFT(LTRIM(TRANSLATE(payload, NCHAR(9)+NCHAR(10)+NCHAR(13), N'   ')), 1) <> N'['
            )
                THROW 51110, 'Malformed Contacts RestrictedFieldsJson (expected JSON array)', 1;

            DECLARE @flsEntries TABLE (
                kind char(1) NOT NULL,
                id uniqueidentifier NOT NULL,
                res nvarchar(100) COLLATE Latin1_General_100_BIN2 NOT NULL,
                ordinal int NOT NULL,
                fieldName nvarchar(max) COLLATE Latin1_General_100_BIN2,
                jsonType int NOT NULL,
                PRIMARY KEY (kind, id, ordinal)
            );
            INSERT INTO @flsEntries
                SELECT r.kind, r.id, r.res, CONVERT(int, j.[key]), j.[value], j.[type]
                FROM @flsRows r CROSS APPLY OPENJSON(r.payload) j;

            IF EXISTS (SELECT 1 FROM @flsEntries WHERE jsonType <> 1)
                THROW 51111, 'Contacts RestrictedFieldsJson entries must be strings', 1;

            IF EXISTS (
                SELECT 1 FROM @flsEntries e
                INNER JOIN @flsMap fm ON fm.res+N'!' = e.res+N'!'
                CROSS APPLY (SELECT LOWER(REPLACE(TRANSLATE(ISNULL(e.fieldName, N''), @spaces, REPLICATE(N' ', LEN(@spaces))), N' ', N''))) nf(t)
                WHERE nf.t = LOWER(fm.newField COLLATE Latin1_General_100_BIN2)
                   OR (nf.t = LOWER(fm.oldField COLLATE Latin1_General_100_BIN2)
                       AND e.fieldName+N'!' <> fm.oldField+N'!')
            )
                THROW 51112, 'Occupied destination or noncanonical field in Contacts RestrictedFieldsJson', 1;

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

            IF EXISTS (
                SELECT 1 FROM [identity].[Permissions] p
                CROSS APPLY (SELECT LOWER(REPLACE(TRANSLATE(ISNULL(p.Resource COLLATE Latin1_General_100_BIN2,N''),@spaces,REPLICATE(N' ',LEN(@spaces))),N' ',N''))) nr(t)
                CROSS APPLY (SELECT LOWER(REPLACE(TRANSLATE(ISNULL(p.RequiredModule COLLATE Latin1_General_100_BIN2,N''),@spaces,REPLICATE(N' ',LEN(@spaces))),N' ',N''))) nm(t)
                WHERE ((EXISTS (SELECT 1 FROM @resMap m WHERE LOWER(m.src COLLATE Latin1_General_100_BIN2) = nr.t OR LOWER(m.dst COLLATE Latin1_General_100_BIN2) = nr.t))
                       AND NOT (EXISTS (SELECT 1 FROM @codeMap c WHERE c.src+N'!' = p.Resource COLLATE Latin1_General_100_BIN2+N'.'+p.[Action] COLLATE Latin1_General_100_BIN2+N'!')
                                AND p.RequiredModule COLLATE Latin1_General_100_BIN2+N'!' = @srcMod+N'!'))
                   OR (nm.t IN (LOWER(@srcMod COLLATE Latin1_General_100_BIN2), LOWER(@dstMod COLLATE Latin1_General_100_BIN2))
                       AND NOT (p.RequiredModule COLLATE Latin1_General_100_BIN2+N'!' = @srcMod+N'!'
                                AND (EXISTS (SELECT 1 FROM @codeMap c WHERE c.src+N'!' = p.Resource COLLATE Latin1_General_100_BIN2+N'.'+p.[Action] COLLATE Latin1_General_100_BIN2+N'!')
                                     OR EXISTS (SELECT 1 FROM @retained r WHERE r.code+N'!' = p.Resource COLLATE Latin1_General_100_BIN2+N'.'+p.[Action] COLLATE Latin1_General_100_BIN2+N'!'))))
                   OR (EXISTS (SELECT 1 FROM @retainedRes rr WHERE rr.res = nr.t)
                       AND NOT (EXISTS (SELECT 1 FROM @retained r WHERE r.code+N'!' = p.Resource COLLATE Latin1_General_100_BIN2+N'.'+p.[Action] COLLATE Latin1_General_100_BIN2+N'!')
                                AND p.RequiredModule COLLATE Latin1_General_100_BIN2+N'!' = @srcMod+N'!'))
            )
                THROW 51107, 'Contacts permission destination occupied, wrong module, or unmapped action', 1;

            IF EXISTS (
                SELECT 1 FROM (
                    SELECT RequiredFeature AS code FROM [identity].[Permissions]
                    UNION ALL SELECT FeatureFlag FROM [identity].[MenuItems]
                    UNION ALL SELECT FeatureFlag FROM [identity].[Workspaces]
                ) f
                CROSS APPLY (SELECT LOWER(REPLACE(TRANSLATE(ISNULL(f.code,N''),@spaces,REPLICATE(N' ',LEN(@spaces))),N' ',N''))) norm(t)
                WHERE f.code IS NOT NULL
                  AND (norm.t LIKE LOWER(@srcMod+N'.%' COLLATE Latin1_General_100_BIN2)
                       OR norm.t LIKE LOWER(@dstMod+N'.%' COLLATE Latin1_General_100_BIN2))
                  AND NOT EXISTS (SELECT 1 FROM @features fm WHERE fm.oldCode+N'!' = f.code COLLATE Latin1_General_100_BIN2+N'!')
            )
                THROW 51107, 'Contacts feature destination occupied or noncanonical source', 1;

            IF EXISTS (
                SELECT 1 FROM [identity].[Workspaces] w
                CROSS APPLY (SELECT LOWER(REPLACE(TRANSLATE(ISNULL(w.[Key],N''),@spaces,REPLICATE(N' ',LEN(@spaces))),N' ',N''))) nk(t)
                WHERE nk.t IN (LOWER(@srcWs COLLATE Latin1_General_100_BIN2), LOWER(@dstWs COLLATE Latin1_General_100_BIN2))
                  AND w.[Key] COLLATE Latin1_General_100_BIN2+N'!' <> @srcWs+N'!'
            )
                THROW 51107, 'Contacts workspace destination occupied or noncanonical key', 1;

            IF EXISTS (
                SELECT 1 FROM (
                    SELECT HomeRoute AS route FROM [identity].[Workspaces]
                    UNION ALL SELECT PlatformHomeRoute FROM [identity].[Workspaces]
                ) wr
                CROSS APPLY (SELECT LOWER(REPLACE(TRANSLATE(ISNULL(wr.route,N''),@spaces,REPLICATE(N' ',LEN(@spaces))),N' ',N''))) norm(t)
                CROSS APPLY (SELECT LEFT(norm.t,LEN(norm.t)+1-PATINDEX(N'%[^/]%',REVERSE(norm.t)+N'!'))) parts(route)
                WHERE wr.route IS NOT NULL
                  AND parts.route IN (N'/'+LOWER(@srcWs COLLATE Latin1_General_100_BIN2), N'/'+LOWER(@dstWs COLLATE Latin1_General_100_BIN2))
                  AND wr.route COLLATE Latin1_General_100_BIN2+N'!' <> N'/'+@srcWs+N'!'
            )
                THROW 51107, 'Contacts workspace route destination occupied or noncanonical', 1;

            IF EXISTS (
                SELECT 1 FROM [identity].[MenuItems] m
                CROSS APPLY (SELECT LOWER(REPLACE(TRANSLATE(ISNULL(m.Slug,N''),@spaces,REPLICATE(N' ',LEN(@spaces))),N' ',N''))) ns(t)
                WHERE ns.t IN (
                    LOWER(@srcGroup COLLATE Latin1_General_100_BIN2), LOWER(@dstGroup COLLATE Latin1_General_100_BIN2),
                    LOWER(@srcDir COLLATE Latin1_General_100_BIN2), LOWER(@dstDir COLLATE Latin1_General_100_BIN2)
                )
                  AND m.Slug COLLATE Latin1_General_100_BIN2+N'!' NOT IN (@srcGroup+N'!', @srcDir+N'!')
            )
                THROW 51107, 'Contacts menu slug destination occupied or noncanonical', 1;

            IF EXISTS (
                SELECT 1 FROM [identity].[MenuItems] m
                CROSS APPLY (SELECT LOWER(REPLACE(TRANSLATE(ISNULL(m.Resource,N''),@spaces,REPLICATE(N' ',LEN(@spaces))),N' ',N''))) nr(t)
                WHERE m.Resource IS NOT NULL
                  AND EXISTS (SELECT 1 FROM @resMap rm WHERE LOWER(rm.src COLLATE Latin1_General_100_BIN2) = nr.t OR LOWER(rm.dst COLLATE Latin1_General_100_BIN2) = nr.t)
                  AND NOT EXISTS (SELECT 1 FROM @resMap rm WHERE rm.src+N'!' = m.Resource COLLATE Latin1_General_100_BIN2+N'!')
            )
                THROW 51107, 'Contacts menu resource destination occupied or noncanonical', 1;

            IF EXISTS (
                SELECT 1 FROM [identity].[MenuItems] m
                CROSS APPLY (SELECT LOWER(REPLACE(TRANSLATE(ISNULL(m.Href,N''),@spaces,REPLICATE(N' ',LEN(@spaces))),N' ',N''))) norm(t)
                CROSS APPLY (SELECT LEFT(norm.t,LEN(norm.t)+1-PATINDEX(N'%[^/]%',REVERSE(norm.t)+N'!'))) parts(route)
                WHERE m.Href IS NOT NULL
                  AND (parts.route IN (N'/'+LOWER(@srcWs COLLATE Latin1_General_100_BIN2), N'/'+LOWER(@dstWs COLLATE Latin1_General_100_BIN2))
                       OR parts.route LIKE N'/'+LOWER(@srcWs COLLATE Latin1_General_100_BIN2)+N'/%'
                       OR parts.route LIKE N'/'+LOWER(@dstWs COLLATE Latin1_General_100_BIN2)+N'/%')
                  AND m.Href COLLATE Latin1_General_100_BIN2+N'!' NOT IN (N'/'+@srcWs+N'!', @srcDirHref+N'!')
                  AND NOT EXISTS (SELECT 1 FROM @legacyTails lt WHERE N'/'+@srcWs+N'/'+lt.tail+N'!' = m.Href COLLATE Latin1_General_100_BIN2+N'!')
            )
                THROW 51107, 'Contacts menu href destination occupied or unrecognized route', 1;

            IF EXISTS (
                SELECT 1 FROM [identity].[Roles] r
                CROSS APPLY (SELECT LOWER(REPLACE(TRANSLATE(ISNULL(r.DefaultLandingTarget,N''),@spaces,REPLICATE(N' ',LEN(@spaces))),N' ',N''))) norm(t)
                CROSS APPLY (SELECT LEFT(norm.t,LEN(norm.t)+1-PATINDEX(N'%[^/]%',REVERSE(norm.t)+N'!'))) parts(route)
                WHERE r.DefaultLandingTarget IS NOT NULL
                  AND parts.route IN (N'menu:'+LOWER(@srcDir COLLATE Latin1_General_100_BIN2), N'menu:'+LOWER(@dstDir COLLATE Latin1_General_100_BIN2))
                  AND r.DefaultLandingTarget COLLATE Latin1_General_100_BIN2+N'!' <> N'menu:'+@srcDir+N'!'
            )
                THROW 51107, 'Contacts role DefaultLandingTarget destination occupied or noncanonical', 1;

            IF EXISTS (
                SELECT 1 FROM (
                    SELECT 'B' AS kind, PermissionCode COLLATE Latin1_General_100_BIN2 AS token FROM [identity].[UserGroupRestrictions]
                    UNION ALL SELECT 'C', RequiredPermission COLLATE Latin1_General_100_BIN2 FROM [identity].[Workspaces]
                    UNION ALL SELECT 'C', code COLLATE Latin1_General_100_BIN2 FROM @entries
                ) k
                CROSS APPLY (SELECT LOWER(REPLACE(TRANSLATE(ISNULL(k.token,N''),@spaces,REPLICATE(N' ',LEN(@spaces))),N' ',N''))) norm(t)
                CROSS APPLY (SELECT LEFT(norm.t,CHARINDEX(N'.',norm.t+N'.')-1)) parts(prefix)
                WHERE k.token IS NOT NULL
                  AND EXISTS (SELECT 1 FROM @resMap rm WHERE LOWER(rm.src COLLATE Latin1_General_100_BIN2) = parts.prefix OR LOWER(rm.dst COLLATE Latin1_General_100_BIN2) = parts.prefix)
                  AND NOT (k.kind = 'B' AND EXISTS (SELECT 1 FROM @resMap rm WHERE rm.src+N'!' = k.token COLLATE Latin1_General_100_BIN2+N'!'))
                  AND NOT EXISTS (SELECT 1 FROM @codeMap cm WHERE cm.src+N'!' = k.token COLLATE Latin1_General_100_BIN2+N'!')
            )
                THROW 51107, 'Contacts grant destination occupied or unrecognized scope', 1;

            IF EXISTS (
                SELECT 1 FROM @contexts c CROSS APPLY OPENJSON(c.entry) f
                CROSS APPLY (SELECT LOWER(REPLACE(TRANSLATE(ISNULL(f.[value],N''),@spaces,REPLICATE(N' ',LEN(@spaces))),N' ',N''))) norm(t)
                CROSS APPLY (SELECT LEFT(norm.t,LEN(norm.t)+1-PATINDEX(N'%[^/]%',REVERSE(norm.t)+N'!'))) parts(route)
                WHERE LOWER(REPLACE(TRANSLATE(f.[key] COLLATE Latin1_General_100_BIN2,@spaces,REPLICATE(N' ',LEN(@spaces))),N' ',N'')) = N'target'
                  AND parts.route IN (N'menu:'+LOWER(@srcDir COLLATE Latin1_General_100_BIN2), N'menu:'+LOWER(@dstDir COLLATE Latin1_General_100_BIN2))
                  AND (f.[key] COLLATE Latin1_General_100_BIN2+N'!' <> N'target!'
                       OR f.[value] COLLATE Latin1_General_100_BIN2+N'!' <> N'menu:'+@srcDir+N'!')
            )
                THROW 51107, 'Contacts startup preference destination occupied or noncanonical', 1;

            DECLARE @mapped TABLE (kind char(1), id uniqueidentifier, payload nvarchar(max), PRIMARY KEY(kind,id));
            INSERT @mapped
                SELECT e.kind, e.id,
                    N'['+STRING_AGG(CAST(N'"' AS nvarchar(max))+STRING_ESCAPE(COALESCE(cm.dst, e.code),'json')+N'"',N',')
                        WITHIN GROUP (ORDER BY e.ordinal)+N']'
                FROM @entries e
                LEFT JOIN @codeMap cm ON cm.src+N'!' = e.code+N'!'
                GROUP BY e.kind, e.id
                HAVING COUNT(cm.src) > 0;
            IF EXISTS (SELECT 1 FROM @mapped WHERE DATALENGTH(payload) > 4000)
                THROW 51108, 'Updated Contacts scopes exceed 2000 UTF-16 code units', 1;

            INSERT @mapped
                SELECT e.kind, e.id,
                    N'['+STRING_AGG(CAST(N'"' AS nvarchar(max))+STRING_ESCAPE(COALESCE(fm.newField, e.fieldName),'json')+N'"',N',')
                        WITHIN GROUP (ORDER BY e.ordinal)+N']'
                FROM @flsEntries e
                LEFT JOIN @flsMap fm ON fm.res+N'!' = e.res+N'!' AND fm.oldField+N'!' = e.fieldName+N'!'
                GROUP BY e.kind, e.id
                HAVING COUNT(fm.oldField) > 0;
            IF EXISTS (SELECT 1 FROM @mapped WHERE kind IN ('G', 'R') AND DATALENGTH(payload) > 4000)
                THROW 51113, 'Updated Contacts RestrictedFieldsJson exceeds 2000 UTF-16 code units', 1;

            INSERT @mapped
                SELECT 'S', id,
                    N'{'+STRING_AGG(CAST(N'"' AS nvarchar(max))+STRING_ESCAPE(contextKey,'json')+N'":'
                        +CASE WHEN JSON_VALUE(entry,'$.target') COLLATE Latin1_General_100_BIN2+N'!' = N'menu:'+@srcDir+N'!'
                              THEN JSON_MODIFY(entry,'strict $.target',N'menu:'+@dstDir) ELSE entry END,
                        N',') WITHIN GROUP (ORDER BY contextKey)+N'}'
                FROM @contexts GROUP BY id
                HAVING MAX(CASE WHEN JSON_VALUE(entry,'$.target') COLLATE Latin1_General_100_BIN2+N'!' = N'menu:'+@srcDir+N'!'
                                THEN 1 ELSE 0 END) = 1;
            IF EXISTS (
                SELECT 1 FROM @mapped WHERE kind='S' AND (
                    DATALENGTH(CONVERT(varchar(max),payload COLLATE Latin1_General_100_BIN2_UTF8)) > 4000
                    OR DATALENGTH(CONVERT(varchar(max),payload)) > 4000
                    OR CONVERT(nvarchar(max),CONVERT(varchar(max),payload)) COLLATE Latin1_General_100_BIN2
                       <> payload COLLATE Latin1_General_100_BIN2)
            )
                THROW 51109, 'Startup preference rewrite exceeds 4000 bytes or is lossy', 1;

            -- SEC-P03-01: Apply RestrictedFieldsJson rewrites BEFORE renaming Permission.Resource / PermissionCode.
            UPDATE ugr SET RestrictedFieldsJson = m.payload FROM [identity].[UserGroupRestrictions] ugr
            JOIN @mapped m ON m.kind = 'G' AND m.id = ugr.Id;
            UPDATE rp SET RestrictedFieldsJson = m.payload FROM [identity].[RolePermissions] rp
            JOIN @mapped m ON m.kind = 'R' AND m.id = rp.Id;

            UPDATE p
            SET Resource = CASE WHEN cm.src IS NOT NULL THEN rm.dst ELSE p.Resource END,
                RequiredModule = CASE WHEN p.RequiredModule COLLATE Latin1_General_100_BIN2+N'!' = @srcMod+N'!' THEN @dstMod ELSE p.RequiredModule END,
                RequiredFeature = COALESCE(fm.newCode, p.RequiredFeature)
            FROM [identity].[Permissions] p
            LEFT JOIN @codeMap cm ON cm.src+N'!' = p.Resource COLLATE Latin1_General_100_BIN2+N'.'+p.[Action] COLLATE Latin1_General_100_BIN2+N'!'
            LEFT JOIN @resMap rm ON rm.src+N'!' = p.Resource COLLATE Latin1_General_100_BIN2+N'!'
            LEFT JOIN @features fm ON fm.oldCode+N'!' = p.RequiredFeature COLLATE Latin1_General_100_BIN2+N'!'
            WHERE p.RequiredModule COLLATE Latin1_General_100_BIN2+N'!' = @srcMod+N'!'
               OR cm.src IS NOT NULL
               OR fm.oldCode IS NOT NULL;

            UPDATE r
            SET PermissionCode = COALESCE(rm.dst, cm.dst)
            FROM [identity].[UserGroupRestrictions] r
            LEFT JOIN @resMap rm ON rm.src+N'!' = r.PermissionCode COLLATE Latin1_General_100_BIN2+N'!'
            LEFT JOIN @codeMap cm ON cm.src+N'!' = r.PermissionCode COLLATE Latin1_General_100_BIN2+N'!'
            WHERE rm.src IS NOT NULL OR cm.src IS NOT NULL;

            UPDATE m
            SET Slug = CASE
                    WHEN m.Slug COLLATE Latin1_General_100_BIN2+N'!' = @srcGroup+N'!' THEN @dstGroup
                    WHEN m.Slug COLLATE Latin1_General_100_BIN2+N'!' = @srcDir+N'!' THEN @dstDir
                    ELSE m.Slug END,
                Resource = COALESCE(rm.dst, m.Resource),
                Href = CASE
                    WHEN m.Href COLLATE Latin1_General_100_BIN2+N'!' = N'/'+@srcWs+N'!' THEN N'/'+@dstWs
                    WHEN m.Href COLLATE Latin1_General_100_BIN2+N'!' = @srcDirHref+N'!' THEN @dstDirHref
                    WHEN lt.tail IS NOT NULL THEN N'/'+@dstWs+N'/'+lt.tail
                    ELSE m.Href END,
                FeatureFlag = COALESCE(fm.newCode, m.FeatureFlag)
            FROM [identity].[MenuItems] m
            LEFT JOIN @resMap rm ON rm.src+N'!' = m.Resource COLLATE Latin1_General_100_BIN2+N'!'
            LEFT JOIN @legacyTails lt ON N'/'+@srcWs+N'/'+lt.tail+N'!' = m.Href COLLATE Latin1_General_100_BIN2+N'!'
            LEFT JOIN @features fm ON fm.oldCode+N'!' = m.FeatureFlag COLLATE Latin1_General_100_BIN2+N'!'
            WHERE m.Slug COLLATE Latin1_General_100_BIN2+N'!' IN (@srcGroup+N'!', @srcDir+N'!')
               OR rm.src IS NOT NULL
               OR m.Href COLLATE Latin1_General_100_BIN2+N'!' IN (N'/'+@srcWs+N'!', @srcDirHref+N'!')
               OR lt.tail IS NOT NULL
               OR fm.oldCode IS NOT NULL;

            UPDATE w
            SET [Key] = CASE WHEN w.[Key] COLLATE Latin1_General_100_BIN2+N'!' = @srcWs+N'!' THEN @dstWs ELSE w.[Key] END,
                HomeRoute = CASE WHEN w.HomeRoute COLLATE Latin1_General_100_BIN2+N'!' = N'/'+@srcWs+N'!' THEN N'/'+@dstWs ELSE w.HomeRoute END,
                PlatformHomeRoute = CASE WHEN w.PlatformHomeRoute COLLATE Latin1_General_100_BIN2+N'!' = N'/'+@srcWs+N'!' THEN N'/'+@dstWs ELSE w.PlatformHomeRoute END,
                FeatureFlag = COALESCE(fm.newCode, w.FeatureFlag),
                RequiredPermission = COALESCE(cm.dst, w.RequiredPermission)
            FROM [identity].[Workspaces] w
            LEFT JOIN @features fm ON fm.oldCode+N'!' = w.FeatureFlag COLLATE Latin1_General_100_BIN2+N'!'
            LEFT JOIN @codeMap cm ON cm.src+N'!' = w.RequiredPermission COLLATE Latin1_General_100_BIN2+N'!'
            WHERE w.[Key] COLLATE Latin1_General_100_BIN2+N'!' = @srcWs+N'!'
               OR w.HomeRoute COLLATE Latin1_General_100_BIN2+N'!' = N'/'+@srcWs+N'!'
               OR w.PlatformHomeRoute COLLATE Latin1_General_100_BIN2+N'!' = N'/'+@srcWs+N'!'
               OR fm.oldCode IS NOT NULL
               OR cm.src IS NOT NULL;

            UPDATE [identity].[Roles]
            SET DefaultLandingTarget = N'menu:'+@dstDir
            WHERE DefaultLandingTarget COLLATE Latin1_General_100_BIN2+N'!' = N'menu:'+@srcDir+N'!';

            UPDATE p SET ScopesJson = m.payload FROM [identity].[PersonalAccessTokens] p
            JOIN @mapped m ON m.kind = 'P' AND m.id = p.Id;
            UPDATE d SET GrantedScopesJson = m.payload FROM [identity].[UserDelegations] d
            JOIN @mapped m ON m.kind = 'D' AND m.id = d.Id;
            UPDATE p SET StartupPreferencesJson = m.payload FROM [identity].[UserPreferences] p
            JOIN @mapped m ON m.kind = 'S' AND m.id = p.Id;
            """
        );
    }
}
