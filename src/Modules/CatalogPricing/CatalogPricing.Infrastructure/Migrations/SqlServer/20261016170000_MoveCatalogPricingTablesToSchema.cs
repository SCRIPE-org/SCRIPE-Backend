using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CatalogPricing.Infrastructure.Migrations.SqlServer
{
    /// <inheritdoc />
    /// <summary>
    /// Moves CatalogPricing-owned tables from the legacy dbo schema into the module-owned schema.
    /// Optional queue tables are marked only when this migration transfers them, so rollback leaves
    /// queues that already belonged to the module schema unchanged.
    /// </summary>
    public partial class MoveCatalogPricingTablesToSchema : Migration
    {
        private static readonly string[] CatalogPricingTables =
        [
            "CatalogItems",
            "CustomerAgreementRates",
            "DiscountRules",
            "Offerings",
            "PriceBooks",
            "PriceBookVersions",
            "PriceEntries",
            "PriceQuotes",
            "PriceQuoteLines",
            "PriceQuoteOverrides",
            "PriceSnapshots",
            "PriceSnapshotLines",
            "PricingRules",
            "ResourceRentalOfferings",
            "TaxCategories"
        ];

        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.EnsureSchema(name: "catalogpricing");

            foreach (var table in CatalogPricingTables)
            {
                migrationBuilder.RenameTable(
                    name: table,
                    schema: "dbo",
                    newName: table,
                    newSchema: "catalogpricing");
            }

            // Queue tables are provisioned outside EF migrations. Transfer only a legacy dbo
            // table with no module-schema counterpart, and record provenance for safe rollback.
            migrationBuilder.Sql("""
                DECLARE @outboxOriginalIndex sysname = N'';
                IF OBJECT_ID(N'[dbo].[OutboxMessages]', N'U') IS NOT NULL
                BEGIN
                    IF OBJECT_ID(N'[catalogpricing].[OutboxMessages]', N'U') IS NOT NULL
                    BEGIN
                        ;THROW 51000, N'Both dbo and catalogpricing OutboxMessages exist; reconcile queue data before migrating.', 1;
                    END;

                    IF EXISTS (SELECT 1 FROM sys.indexes WHERE object_id = OBJECT_ID(N'[dbo].[OutboxMessages]') AND name = N'IX_dbo_OutboxMessages_ProcessedOn')
                        SET @outboxOriginalIndex = N'IX_dbo_OutboxMessages_ProcessedOn';
                    ELSE IF EXISTS (SELECT 1 FROM sys.indexes WHERE object_id = OBJECT_ID(N'[dbo].[OutboxMessages]') AND name = N'IX_OutboxMessages_ProcessedOn')
                        SET @outboxOriginalIndex = N'IX_OutboxMessages_ProcessedOn';

                    ALTER SCHEMA [catalogpricing] TRANSFER [dbo].[OutboxMessages];
                    EXEC sys.sp_addextendedproperty @name=N'SCRIPE_CatalogPricingSchemaTransfer', @value=N'20261016170000_MoveCatalogPricingTablesToSchema', @level0type=N'SCHEMA', @level0name=N'catalogpricing', @level1type=N'TABLE', @level1name=N'OutboxMessages';
                    EXEC sys.sp_addextendedproperty @name=N'SCRIPE_CatalogPricingSchemaTransferIndex', @value=@outboxOriginalIndex, @level0type=N'SCHEMA', @level0name=N'catalogpricing', @level1type=N'TABLE', @level1name=N'OutboxMessages';

                    IF @outboxOriginalIndex <> N'' AND @outboxOriginalIndex <> N'IX_catalogpricing_OutboxMessages_ProcessedOn'
                    BEGIN
                        DECLARE @outboxSourceIndex nvarchar(776) = N'[catalogpricing].[OutboxMessages].[' + @outboxOriginalIndex + N']';
                        EXEC sys.sp_rename @objname=@outboxSourceIndex, @newname=N'IX_catalogpricing_OutboxMessages_ProcessedOn', @objtype=N'INDEX';
                    END;
                END;

                DECLARE @inboxOriginalIndex sysname = N'';
                IF OBJECT_ID(N'[dbo].[InboxMessages]', N'U') IS NOT NULL
                BEGIN
                    IF OBJECT_ID(N'[catalogpricing].[InboxMessages]', N'U') IS NOT NULL
                    BEGIN
                        ;THROW 51001, N'Both dbo and catalogpricing InboxMessages exist; reconcile queue data before migrating.', 1;
                    END;

                    IF EXISTS (SELECT 1 FROM sys.indexes WHERE object_id = OBJECT_ID(N'[dbo].[InboxMessages]') AND name = N'IX_dbo_InboxMessages_ProcessedOn')
                        SET @inboxOriginalIndex = N'IX_dbo_InboxMessages_ProcessedOn';
                    ELSE IF EXISTS (SELECT 1 FROM sys.indexes WHERE object_id = OBJECT_ID(N'[dbo].[InboxMessages]') AND name = N'IX_InboxMessages_ProcessedOn')
                        SET @inboxOriginalIndex = N'IX_InboxMessages_ProcessedOn';

                    ALTER SCHEMA [catalogpricing] TRANSFER [dbo].[InboxMessages];
                    EXEC sys.sp_addextendedproperty @name=N'SCRIPE_CatalogPricingSchemaTransfer', @value=N'20261016170000_MoveCatalogPricingTablesToSchema', @level0type=N'SCHEMA', @level0name=N'catalogpricing', @level1type=N'TABLE', @level1name=N'InboxMessages';
                    EXEC sys.sp_addextendedproperty @name=N'SCRIPE_CatalogPricingSchemaTransferIndex', @value=@inboxOriginalIndex, @level0type=N'SCHEMA', @level0name=N'catalogpricing', @level1type=N'TABLE', @level1name=N'InboxMessages';

                    IF @inboxOriginalIndex <> N'' AND @inboxOriginalIndex <> N'IX_catalogpricing_InboxMessages_ProcessedOn'
                    BEGIN
                        DECLARE @inboxSourceIndex nvarchar(776) = N'[catalogpricing].[InboxMessages].[' + @inboxOriginalIndex + N']';
                        EXEC sys.sp_rename @objname=@inboxSourceIndex, @newname=N'IX_catalogpricing_InboxMessages_ProcessedOn', @objtype=N'INDEX';
                    END;
                END;
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.EnsureSchema(name: "dbo");

            // Roll back only queue tables carrying this migration's provenance marker. This keeps
            // pre-existing catalogpricing queues in place and refuses ambiguous duplicate copies.
            migrationBuilder.Sql("""
                DECLARE @outboxObjectId int = OBJECT_ID(N'[catalogpricing].[OutboxMessages]', N'U');
                DECLARE @outboxMarker sql_variant;
                DECLARE @outboxOriginalIndex sysname;
                IF @outboxObjectId IS NOT NULL
                BEGIN
                    SELECT @outboxMarker = value FROM sys.extended_properties
                    WHERE major_id = @outboxObjectId AND minor_id = 0 AND name = N'SCRIPE_CatalogPricingSchemaTransfer';
                    IF CONVERT(nvarchar(256), @outboxMarker) = N'20261016170000_MoveCatalogPricingTablesToSchema'
                    BEGIN
                        IF OBJECT_ID(N'[dbo].[OutboxMessages]', N'U') IS NOT NULL
                        BEGIN
                            ;THROW 51002, N'Both catalogpricing and dbo OutboxMessages exist; reconcile queue data before rollback.', 1;
                        END;

                        SELECT @outboxOriginalIndex = CONVERT(sysname, value) FROM sys.extended_properties
                        WHERE major_id = @outboxObjectId AND minor_id = 0 AND name = N'SCRIPE_CatalogPricingSchemaTransferIndex';
                        EXEC sys.sp_dropextendedproperty @name=N'SCRIPE_CatalogPricingSchemaTransferIndex', @level0type=N'SCHEMA', @level0name=N'catalogpricing', @level1type=N'TABLE', @level1name=N'OutboxMessages';
                        EXEC sys.sp_dropextendedproperty @name=N'SCRIPE_CatalogPricingSchemaTransfer', @level0type=N'SCHEMA', @level0name=N'catalogpricing', @level1type=N'TABLE', @level1name=N'OutboxMessages';
                        ALTER SCHEMA [dbo] TRANSFER [catalogpricing].[OutboxMessages];

                        IF @outboxOriginalIndex IS NOT NULL AND @outboxOriginalIndex <> N'' AND @outboxOriginalIndex <> N'IX_catalogpricing_OutboxMessages_ProcessedOn'
                           AND EXISTS (SELECT 1 FROM sys.indexes WHERE object_id = OBJECT_ID(N'[dbo].[OutboxMessages]') AND name = N'IX_catalogpricing_OutboxMessages_ProcessedOn')
                            EXEC sys.sp_rename N'[dbo].[OutboxMessages].[IX_catalogpricing_OutboxMessages_ProcessedOn]', @outboxOriginalIndex, N'INDEX';
                    END;
                END;

                DECLARE @inboxObjectId int = OBJECT_ID(N'[catalogpricing].[InboxMessages]', N'U');
                DECLARE @inboxMarker sql_variant;
                DECLARE @inboxOriginalIndex sysname;
                IF @inboxObjectId IS NOT NULL
                BEGIN
                    SELECT @inboxMarker = value FROM sys.extended_properties
                    WHERE major_id = @inboxObjectId AND minor_id = 0 AND name = N'SCRIPE_CatalogPricingSchemaTransfer';
                    IF CONVERT(nvarchar(256), @inboxMarker) = N'20261016170000_MoveCatalogPricingTablesToSchema'
                    BEGIN
                        IF OBJECT_ID(N'[dbo].[InboxMessages]', N'U') IS NOT NULL
                        BEGIN
                            ;THROW 51003, N'Both catalogpricing and dbo InboxMessages exist; reconcile queue data before rollback.', 1;
                        END;

                        SELECT @inboxOriginalIndex = CONVERT(sysname, value) FROM sys.extended_properties
                        WHERE major_id = @inboxObjectId AND minor_id = 0 AND name = N'SCRIPE_CatalogPricingSchemaTransferIndex';
                        EXEC sys.sp_dropextendedproperty @name=N'SCRIPE_CatalogPricingSchemaTransferIndex', @level0type=N'SCHEMA', @level0name=N'catalogpricing', @level1type=N'TABLE', @level1name=N'InboxMessages';
                        EXEC sys.sp_dropextendedproperty @name=N'SCRIPE_CatalogPricingSchemaTransfer', @level0type=N'SCHEMA', @level0name=N'catalogpricing', @level1type=N'TABLE', @level1name=N'InboxMessages';
                        ALTER SCHEMA [dbo] TRANSFER [catalogpricing].[InboxMessages];

                        IF @inboxOriginalIndex IS NOT NULL AND @inboxOriginalIndex <> N'' AND @inboxOriginalIndex <> N'IX_catalogpricing_InboxMessages_ProcessedOn'
                           AND EXISTS (SELECT 1 FROM sys.indexes WHERE object_id = OBJECT_ID(N'[dbo].[InboxMessages]') AND name = N'IX_catalogpricing_InboxMessages_ProcessedOn')
                            EXEC sys.sp_rename N'[dbo].[InboxMessages].[IX_catalogpricing_InboxMessages_ProcessedOn]', @inboxOriginalIndex, N'INDEX';
                    END;
                END;
                """);

            foreach (var table in CatalogPricingTables)
            {
                migrationBuilder.RenameTable(
                    name: table,
                    schema: "catalogpricing",
                    newName: table,
                    newSchema: "dbo");
            }
        }
    }
}

