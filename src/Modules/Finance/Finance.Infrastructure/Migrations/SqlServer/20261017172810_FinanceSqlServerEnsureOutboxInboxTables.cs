using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Finance.Infrastructure.Migrations.SqlServer
{
    /// <inheritdoc />
    public partial class FinanceSqlServerEnsureOutboxInboxTables : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                IF SCHEMA_ID(N'finance') IS NULL
                    EXEC(N'CREATE SCHEMA [finance]');

                IF OBJECT_ID(N'[finance].[OutboxMessages]', N'U') IS NULL
                BEGIN
                    CREATE TABLE [finance].[OutboxMessages]
                    (
                        [Id] UNIQUEIDENTIFIER NOT NULL,
                        [Type] NVARCHAR(500) NOT NULL,
                        [Content] NVARCHAR(MAX) NOT NULL,
                        [OccurredOn] DATETIME2 NOT NULL,
                        [ProcessedOn] DATETIME2 NULL,
                        [RetryCount] INT NOT NULL,
                        [Error] NVARCHAR(MAX) NULL,
                        CONSTRAINT [PK_OutboxMessages] PRIMARY KEY ([Id])
                    );
                END
                ELSE IF EXISTS
                (
                    SELECT required.ColumnName, required.TypeName, required.IsNullable, required.MaxLength
                    FROM (VALUES
                        (N'Id', N'uniqueidentifier', CONVERT(bit, 0), CONVERT(smallint, 16)),
                        (N'Type', N'nvarchar', CONVERT(bit, 0), CONVERT(smallint, 1000)),
                        (N'Content', N'nvarchar', CONVERT(bit, 0), CONVERT(smallint, -1)),
                        (N'OccurredOn', N'datetime2', CONVERT(bit, 0), CONVERT(smallint, 8)),
                        (N'ProcessedOn', N'datetime2', CONVERT(bit, 1), CONVERT(smallint, 8)),
                        (N'RetryCount', N'int', CONVERT(bit, 0), CONVERT(smallint, 4)),
                        (N'Error', N'nvarchar', CONVERT(bit, 1), CONVERT(smallint, -1))
                    ) AS required(ColumnName, TypeName, IsNullable, MaxLength)
                    WHERE NOT EXISTS
                    (
                        SELECT 1
                        FROM sys.columns AS columnInfo
                        INNER JOIN sys.types AS typeInfo ON typeInfo.user_type_id = columnInfo.user_type_id
                        WHERE columnInfo.object_id = OBJECT_ID(N'[finance].[OutboxMessages]', N'U')
                          AND columnInfo.name = required.ColumnName
                          AND typeInfo.name = required.TypeName
                          AND columnInfo.is_nullable = required.IsNullable
                          AND columnInfo.max_length = required.MaxLength
                    )
                )
                BEGIN
                    THROW 51001, 'Finance OutboxMessages exists with an incompatible schema; migration stopped without changing its rows.', 1;
                END;

                IF OBJECT_ID(N'[finance].[InboxMessages]', N'U') IS NULL
                BEGIN
                    CREATE TABLE [finance].[InboxMessages]
                    (
                        [EventId] UNIQUEIDENTIFIER NOT NULL,
                        [HandlerName] NVARCHAR(500) NOT NULL,
                        [ProcessedOn] DATETIME2 NOT NULL,
                        CONSTRAINT [PK_InboxMessages] PRIMARY KEY ([EventId], [HandlerName])
                    );
                END
                ELSE IF EXISTS
                (
                    SELECT required.ColumnName, required.TypeName, required.IsNullable, required.MaxLength
                    FROM (VALUES
                        (N'EventId', N'uniqueidentifier', CONVERT(bit, 0), CONVERT(smallint, 16)),
                        (N'HandlerName', N'nvarchar', CONVERT(bit, 0), CONVERT(smallint, 1000)),
                        (N'ProcessedOn', N'datetime2', CONVERT(bit, 0), CONVERT(smallint, 8))
                    ) AS required(ColumnName, TypeName, IsNullable, MaxLength)
                    WHERE NOT EXISTS
                    (
                        SELECT 1
                        FROM sys.columns AS columnInfo
                        INNER JOIN sys.types AS typeInfo ON typeInfo.user_type_id = columnInfo.user_type_id
                        WHERE columnInfo.object_id = OBJECT_ID(N'[finance].[InboxMessages]', N'U')
                          AND columnInfo.name = required.ColumnName
                          AND typeInfo.name = required.TypeName
                          AND columnInfo.is_nullable = required.IsNullable
                          AND columnInfo.max_length = required.MaxLength
                    )
                )
                BEGIN
                    THROW 51002, 'Finance InboxMessages exists with an incompatible schema; migration stopped without changing its rows.', 1;
                END;

                IF EXISTS
                (
                    SELECT 1
                    FROM sys.indexes AS indexInfo
                    WHERE indexInfo.object_id = OBJECT_ID(N'[finance].[OutboxMessages]', N'U')
                      AND indexInfo.name = N'IX_finance_OutboxMessages_ProcessedOn'
                      AND NOT EXISTS
                      (
                          SELECT 1
                          FROM sys.index_columns AS indexColumn
                          INNER JOIN sys.columns AS columnInfo
                              ON columnInfo.object_id = indexColumn.object_id
                             AND columnInfo.column_id = indexColumn.column_id
                          WHERE indexColumn.object_id = indexInfo.object_id
                            AND indexColumn.index_id = indexInfo.index_id
                            AND indexColumn.key_ordinal = 1
                            AND columnInfo.name = N'ProcessedOn'
                            AND (SELECT COUNT(*) FROM sys.index_columns AS keyColumns
                                 WHERE keyColumns.object_id = indexInfo.object_id
                                   AND keyColumns.index_id = indexInfo.index_id
                                   AND keyColumns.key_ordinal > 0) = 1
                      )
                )
                    THROW 51005, 'Finance OutboxMessages has an incompatible ProcessedOn index; migration stopped.', 1;

                IF EXISTS
                (
                    SELECT 1
                    FROM sys.indexes AS indexInfo
                    WHERE indexInfo.object_id = OBJECT_ID(N'[finance].[InboxMessages]', N'U')
                      AND indexInfo.name = N'IX_finance_InboxMessages_ProcessedOn'
                      AND NOT EXISTS
                      (
                          SELECT 1
                          FROM sys.index_columns AS indexColumn
                          INNER JOIN sys.columns AS columnInfo
                              ON columnInfo.object_id = indexColumn.object_id
                             AND columnInfo.column_id = indexColumn.column_id
                          WHERE indexColumn.object_id = indexInfo.object_id
                            AND indexColumn.index_id = indexInfo.index_id
                            AND indexColumn.key_ordinal = 1
                            AND columnInfo.name = N'ProcessedOn'
                            AND (SELECT COUNT(*) FROM sys.index_columns AS keyColumns
                                 WHERE keyColumns.object_id = indexInfo.object_id
                                   AND keyColumns.index_id = indexInfo.index_id
                                   AND keyColumns.key_ordinal > 0) = 1
                      )
                )
                    THROW 51006, 'Finance InboxMessages has an incompatible ProcessedOn index; migration stopped.', 1;

                IF NOT EXISTS
                (
                    SELECT 1
                    FROM sys.key_constraints AS keyConstraint
                    INNER JOIN sys.index_columns AS keyColumn
                        ON keyColumn.object_id = keyConstraint.parent_object_id
                       AND keyColumn.index_id = keyConstraint.unique_index_id
                       AND keyColumn.key_ordinal = 1
                    INNER JOIN sys.columns AS columnInfo
                        ON columnInfo.object_id = keyColumn.object_id
                       AND columnInfo.column_id = keyColumn.column_id
                    WHERE keyConstraint.parent_object_id = OBJECT_ID(N'[finance].[OutboxMessages]', N'U')
                      AND keyConstraint.type = N'PK'
                      AND columnInfo.name = N'Id'
                      AND (SELECT COUNT(*) FROM sys.index_columns AS keyColumns
                           WHERE keyColumns.object_id = keyConstraint.parent_object_id
                             AND keyColumns.index_id = keyConstraint.unique_index_id
                             AND keyColumns.key_ordinal > 0) = 1
                )
                    THROW 51003, 'Finance OutboxMessages has no compatible primary key; migration stopped.', 1;

                IF NOT EXISTS
                (
                    SELECT 1
                    FROM sys.key_constraints AS keyConstraint
                    INNER JOIN sys.index_columns AS firstKeyColumn
                        ON firstKeyColumn.object_id = keyConstraint.parent_object_id
                       AND firstKeyColumn.index_id = keyConstraint.unique_index_id
                       AND firstKeyColumn.key_ordinal = 1
                    INNER JOIN sys.columns AS firstColumn
                        ON firstColumn.object_id = firstKeyColumn.object_id
                       AND firstColumn.column_id = firstKeyColumn.column_id
                    INNER JOIN sys.index_columns AS secondKeyColumn
                        ON secondKeyColumn.object_id = keyConstraint.parent_object_id
                       AND secondKeyColumn.index_id = keyConstraint.unique_index_id
                       AND secondKeyColumn.key_ordinal = 2
                    INNER JOIN sys.columns AS secondColumn
                        ON secondColumn.object_id = secondKeyColumn.object_id
                       AND secondColumn.column_id = secondKeyColumn.column_id
                    WHERE keyConstraint.parent_object_id = OBJECT_ID(N'[finance].[InboxMessages]', N'U')
                      AND keyConstraint.type = N'PK'
                      AND firstColumn.name = N'EventId'
                      AND secondColumn.name = N'HandlerName'
                      AND (SELECT COUNT(*) FROM sys.index_columns AS keyColumns
                           WHERE keyColumns.object_id = keyConstraint.parent_object_id
                             AND keyColumns.index_id = keyConstraint.unique_index_id
                             AND keyColumns.key_ordinal > 0) = 2
                )
                    THROW 51004, 'Finance InboxMessages has no compatible primary key; migration stopped.', 1;

                IF NOT EXISTS
                (
                    SELECT 1 FROM sys.indexes
                    WHERE object_id = OBJECT_ID(N'[finance].[OutboxMessages]', N'U')
                      AND name = N'IX_finance_OutboxMessages_ProcessedOn'
                )
                    CREATE INDEX [IX_finance_OutboxMessages_ProcessedOn]
                        ON [finance].[OutboxMessages] ([ProcessedOn]);

                IF NOT EXISTS
                (
                    SELECT 1 FROM sys.indexes
                    WHERE object_id = OBJECT_ID(N'[finance].[InboxMessages]', N'U')
                      AND name = N'IX_finance_InboxMessages_ProcessedOn'
                )
                    CREATE INDEX [IX_finance_InboxMessages_ProcessedOn]
                        ON [finance].[InboxMessages] ([ProcessedOn]);
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // Intentionally retain the queue tables. This migration may adopt tables
            // provisioned by the former Core initializer, so dropping them would risk
            // deleting pending outbox events or inbox deduplication history.
        }
    }
}
