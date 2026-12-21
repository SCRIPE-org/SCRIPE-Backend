using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CustomFields.Infrastructure.Migrations.SqlServer
{
    /// <inheritdoc />
    public partial class PreserveCustomerAccountCustomFieldsKeys : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder) =>
            Move(
                migrationBuilder,
                "identity.user",
                "identity.customer-account",
                "users",
                "customer-accounts"
            );

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder) =>
            Move(
                migrationBuilder,
                "identity.customer-account",
                "identity.user",
                "customer-accounts",
                "users"
            );

        // Even binary SQL Server comparisons pad trailing spaces, so compare lengths too.
        private static string Exact(string column, string key) =>
            $"({column} COLLATE Latin1_General_100_BIN2 = N'{key}' AND DATALENGTH({column}) = DATALENGTH(N'{key}'))";

        private static string Reserved(string column, string source, string target)
        {
            var normalized =
                $"LOWER(TRIM(@whitespace FROM {column}) COLLATE Latin1_General_100_BIN2)";
            return $"({normalized} = LOWER(N'{target}' COLLATE Latin1_General_100_BIN2) OR "
                + $"({normalized} = LOWER(N'{source}' COLLATE Latin1_General_100_BIN2) AND NOT {Exact(column, source)}))";
        }

        private static void Move(
            MigrationBuilder migrationBuilder,
            string source,
            string target,
            string oldResource,
            string newResource
        )
        {
            if (migrationBuilder.ActiveProvider != "Microsoft.EntityFrameworkCore.SqlServer")
            {
                throw new System.NotSupportedException("This key migration requires SqlServer.");
            }

            // Reserve the entire destination namespace before moving any rows. Otherwise
            // a reverse migration could silently reassign unrelated pre-existing values.
            migrationBuilder.Sql(
                $"""
                IF @@TRANCOUNT = 0 THROW 51000, 'Key migration requires an active transaction', 1;
                DECLARE @whitespace nvarchar(6) = N' ' + NCHAR(9) + NCHAR(10) + NCHAR(11) + NCHAR(12) + NCHAR(13);
                DECLARE @locked int;
                SELECT TOP (1) @locked = 1 FROM [customfields].[CustomFields] WITH (TABLOCKX, HOLDLOCK);
                SELECT TOP (1) @locked = 1 FROM [customfields].[CustomFieldValues] WITH (TABLOCKX, HOLDLOCK);
                SELECT TOP (1) @locked = 1 FROM [customfields].[EntityFieldValues] WITH (TABLOCKX, HOLDLOCK);
                SELECT TOP (1) @locked = 1 FROM [customfields].[ExtensibleEntityTypes] WITH (TABLOCKX, HOLDLOCK);
                SELECT TOP (1) @locked = 1 FROM [customfields].[FieldDefinitions] WITH (TABLOCKX, HOLDLOCK);
                SELECT TOP (1) @locked = 1 FROM [customfields].[FieldGroups] WITH (TABLOCKX, HOLDLOCK);
                IF COALESCE(HAS_PERMS_BY_NAME(DB_NAME(), 'DATABASE', 'VIEW DEFINITION'), 0) <> 1
                   OR EXISTS (
                       SELECT 1 FROM sys.security_predicates AS predicateInfo
                       INNER JOIN sys.security_policies AS policyInfo ON policyInfo.object_id = predicateInfo.object_id
                       WHERE policyInfo.is_enabled = 1 AND predicateInfo.target_object_id IN (
                           OBJECT_ID(N'[customfields].[CustomFields]'),
                           OBJECT_ID(N'[customfields].[CustomFieldValues]'),
                           OBJECT_ID(N'[customfields].[EntityFieldValues]'),
                           OBJECT_ID(N'[customfields].[ExtensibleEntityTypes]'),
                           OBJECT_ID(N'[customfields].[FieldDefinitions]'),
                           OBJECT_ID(N'[customfields].[FieldGroups]')
                       )
                   )
                    THROW 51001, 'CustomFields key migration requires complete row visibility', 1;

                IF EXISTS (
                    SELECT 1 FROM [customfields].[CustomFields]
                    WHERE {Reserved("[EntityTypeKey]", source, target)}
                       OR {Reserved("[ReferenceTargetEntityTypeKey]", source, target)}
                )
                    THROW 51002, 'Occupied destination or invalid source in customfields.custom_fields', 1;

                IF EXISTS (
                    SELECT 1 FROM [customfields].[CustomFieldValues]
                    WHERE {Reserved("[EntityTypeKey]", source, target)}
                       OR {Reserved("[ValueTargetEntityTypeKey]", source, target)}
                       OR ({Exact("[EntityTypeKey]", source)} AND [OwnerEntityId] IS NULL)
                       OR ({Exact(
                    "[ValueTargetEntityTypeKey]",
                    source
                )} AND [ValueTargetEntityId] IS NULL)
                )
                    THROW 51002, 'Occupied destination or invalid source in customfields.custom_field_values', 1;

                IF EXISTS (
                    SELECT 1 FROM [customfields].[EntityFieldValues]
                    WHERE {Reserved("[EntityTypeKey]", source, target)}
                       OR {Reserved("[ValueTargetEntityTypeKey]", source, target)}
                       OR ({Exact("[EntityTypeKey]", source)} AND [OwnerEntityId] IS NULL)
                       OR ({Exact(
                    "[ValueTargetEntityTypeKey]",
                    source
                )} AND [ValueTargetEntityId] IS NULL)
                )
                    THROW 51002, 'Occupied destination or invalid source in customfields.entity_field_values', 1;

                IF EXISTS (
                    SELECT 1 FROM [customfields].[ExtensibleEntityTypes]
                    WHERE {Reserved("[Key]", source, target)}
                       OR {Reserved("[PermissionResource]", oldResource, newResource)}
                       OR ({Exact("[Key]", source)} AND (([OwningModule] IS NULL OR NOT ({Exact(
                    "[OwningModule]",
                    "Identity"
                )})) OR ([PermissionResource] IS NULL OR NOT ({Exact(
                    "[PermissionResource]",
                    oldResource
                )}))))
                       OR ({Exact(
                    "[PermissionResource]",
                    oldResource
                )} AND ([Key] IS NULL OR NOT ({Exact("[Key]", source)})))
                )
                    THROW 51002, 'Occupied destination or invalid source in customfields.extensible_entity_types', 1;

                IF EXISTS (
                    SELECT 1 FROM [customfields].[FieldDefinitions]
                    WHERE {Reserved("[EntityTypeKey]", source, target)}
                )
                    THROW 51002, 'Occupied destination or invalid source in customfields.field_definitions', 1;

                IF EXISTS (
                    SELECT 1 FROM [customfields].[FieldGroups]
                    WHERE {Reserved("[EntityTypeKey]", source, target)}
                )
                    THROW 51002, 'Occupied destination or invalid source in customfields.field_groups', 1;

                UPDATE [customfields].[CustomFields]
                SET [EntityTypeKey] = CASE WHEN {Exact(
                    "[EntityTypeKey]",
                    source
                )} THEN '{target}' ELSE [EntityTypeKey] END,
                    [ReferenceTargetEntityTypeKey] = CASE WHEN {Exact(
                    "[ReferenceTargetEntityTypeKey]",
                    source
                )} THEN '{target}' ELSE [ReferenceTargetEntityTypeKey] END
                WHERE {Exact("[EntityTypeKey]", source)} OR {Exact(
                    "[ReferenceTargetEntityTypeKey]",
                    source
                )};
                UPDATE [customfields].[CustomFieldValues]
                SET [EntityTypeKey] = CASE WHEN {Exact(
                    "[EntityTypeKey]",
                    source
                )} THEN '{target}' ELSE [EntityTypeKey] END,
                    [ValueTargetEntityTypeKey] = CASE WHEN {Exact(
                    "[ValueTargetEntityTypeKey]",
                    source
                )} THEN '{target}' ELSE [ValueTargetEntityTypeKey] END
                WHERE {Exact("[EntityTypeKey]", source)} OR {Exact(
                    "[ValueTargetEntityTypeKey]",
                    source
                )};
                UPDATE [customfields].[EntityFieldValues]
                SET [EntityTypeKey] = CASE WHEN {Exact(
                    "[EntityTypeKey]",
                    source
                )} THEN '{target}' ELSE [EntityTypeKey] END,
                    [ValueTargetEntityTypeKey] = CASE WHEN {Exact(
                    "[ValueTargetEntityTypeKey]",
                    source
                )} THEN '{target}' ELSE [ValueTargetEntityTypeKey] END
                WHERE {Exact("[EntityTypeKey]", source)} OR {Exact(
                    "[ValueTargetEntityTypeKey]",
                    source
                )};
                UPDATE [customfields].[ExtensibleEntityTypes]
                SET [Key] = '{target}', [PermissionResource] = '{newResource}'
                WHERE {Exact("[Key]", source)} AND {Exact("[PermissionResource]", oldResource)};
                UPDATE [customfields].[FieldDefinitions]
                SET [EntityTypeKey] = '{target}'
                WHERE {Exact("[EntityTypeKey]", source)};
                UPDATE [customfields].[FieldGroups]
                SET [EntityTypeKey] = '{target}'
                WHERE {Exact("[EntityTypeKey]", source)};
                """
            );
        }
    }
}
