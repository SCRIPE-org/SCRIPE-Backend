using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Analytics.Infrastructure.Migrations.Oracle
{
    /// <inheritdoc />
    /// <summary>
    /// Represents the SnakeCaseNamingConventionCatchup type.
    /// </summary>
    public partial class SnakeCaseNamingConventionCatchup : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropPrimaryKey(
                name: "PK_AnalyticsEvents",
                table: "AnalyticsEvents");

            migrationBuilder.DropPrimaryKey(
                name: "PK_AnalyticsDailyMetrics",
                table: "AnalyticsDailyMetrics");

            migrationBuilder.DropIndex(
                name: "IX_AnalyticsDailyMetrics_TENANTID_EVENTNAME_BUCKETDATEUTC",
                table: "AnalyticsDailyMetrics");

            migrationBuilder.RenameTable(
                name: "AnalyticsEvents",
                newName: "ANALYTICS_EVENTS");

            migrationBuilder.RenameTable(
                name: "AnalyticsDailyMetrics",
                newName: "ANALYTICS_DAILY_METRICS");

            migrationBuilder.RenameColumn(
                name: "TENANTID",
                table: "ANALYTICS_EVENTS",
                newName: "TENANT_ID");

            migrationBuilder.RenameColumn(
                name: "SUBJECTENTITYTYPEKEY",
                table: "ANALYTICS_EVENTS",
                newName: "SUBJECT_ENTITY_TYPE_KEY");

            migrationBuilder.RenameColumn(
                name: "SUBJECTENTITYID",
                table: "ANALYTICS_EVENTS",
                newName: "SUBJECT_ENTITY_ID");

            migrationBuilder.RenameColumn(
                name: "SOURCEMODULE",
                table: "ANALYTICS_EVENTS",
                newName: "SOURCE_MODULE");

            migrationBuilder.RenameColumn(
                name: "SCHEMAVERSION",
                table: "ANALYTICS_EVENTS",
                newName: "SCHEMA_VERSION");

            migrationBuilder.RenameColumn(
                name: "PAYLOADJSON",
                table: "ANALYTICS_EVENTS",
                newName: "PAYLOAD_JSON");

            migrationBuilder.RenameColumn(
                name: "OCCURREDAT",
                table: "ANALYTICS_EVENTS",
                newName: "OCCURRED_AT");

            migrationBuilder.RenameColumn(
                name: "MODIFIEDBY",
                table: "ANALYTICS_EVENTS",
                newName: "MODIFIED_BY");

            migrationBuilder.RenameColumn(
                name: "MODIFIEDAT",
                table: "ANALYTICS_EVENTS",
                newName: "MODIFIED_AT");

            migrationBuilder.RenameColumn(
                name: "ISDELETED",
                table: "ANALYTICS_EVENTS",
                newName: "IS_DELETED");

            migrationBuilder.RenameColumn(
                name: "ISACTIVE",
                table: "ANALYTICS_EVENTS",
                newName: "IS_ACTIVE");

            migrationBuilder.RenameColumn(
                name: "IDEMPOTENCYKEY",
                table: "ANALYTICS_EVENTS",
                newName: "IDEMPOTENCY_KEY");

            migrationBuilder.RenameColumn(
                name: "EVENTNAME",
                table: "ANALYTICS_EVENTS",
                newName: "EVENT_NAME");

            migrationBuilder.RenameColumn(
                name: "DELETEDBY",
                table: "ANALYTICS_EVENTS",
                newName: "DELETED_BY");

            migrationBuilder.RenameColumn(
                name: "DELETEDAT",
                table: "ANALYTICS_EVENTS",
                newName: "DELETED_AT");

            migrationBuilder.RenameColumn(
                name: "CREATEDBY",
                table: "ANALYTICS_EVENTS",
                newName: "CREATED_BY");

            migrationBuilder.RenameColumn(
                name: "CREATEDAT",
                table: "ANALYTICS_EVENTS",
                newName: "CREATED_AT");

            migrationBuilder.RenameColumn(
                name: "CORRELATIONID",
                table: "ANALYTICS_EVENTS",
                newName: "CORRELATION_ID");

            migrationBuilder.RenameColumn(
                name: "ACTORID",
                table: "ANALYTICS_EVENTS",
                newName: "ACTOR_ID");

            migrationBuilder.RenameIndex(
                name: "IX_AnalyticsEvents_TENANTID_IDEMPOTENCYKEY",
                table: "ANALYTICS_EVENTS",
                newName: "IX_ANALYTICS_EVENTS_TENANT_ID_IDEMPOTENCY_KEY");

            migrationBuilder.RenameIndex(
                name: "IX_AnalyticsEvents_TENANTID_EVENTNAME_OCCURREDAT",
                table: "ANALYTICS_EVENTS",
                newName: "IX_ANALYTICS_EVENTS_TENANT_ID_EVENT_NAME_OCCURRED_AT");

            migrationBuilder.RenameIndex(
                name: "IX_AnalyticsEvents_TENANTID",
                table: "ANALYTICS_EVENTS",
                newName: "IX_ANALYTICS_EVENTS_TENANT_ID");

            migrationBuilder.RenameIndex(
                name: "IX_AnalyticsEvents_SUBJECTENTITYTYPEKEY_SUBJECTENTITYID",
                table: "ANALYTICS_EVENTS",
                newName: "IX_ANALYTICS_EVENTS_SUBJECT_ENTITY_TYPE_KEY_SUBJECT_ENTITY_ID");

            migrationBuilder.RenameColumn(
                name: "VALUESUM",
                table: "ANALYTICS_DAILY_METRICS",
                newName: "VALUE_SUM");

            migrationBuilder.RenameColumn(
                name: "VALUEMIN",
                table: "ANALYTICS_DAILY_METRICS",
                newName: "VALUE_MIN");

            migrationBuilder.RenameColumn(
                name: "VALUEMAX",
                table: "ANALYTICS_DAILY_METRICS",
                newName: "VALUE_MAX");

            migrationBuilder.RenameColumn(
                name: "TENANTID",
                table: "ANALYTICS_DAILY_METRICS",
                newName: "TENANT_ID");

            migrationBuilder.RenameColumn(
                name: "MODIFIEDBY",
                table: "ANALYTICS_DAILY_METRICS",
                newName: "MODIFIED_BY");

            migrationBuilder.RenameColumn(
                name: "MODIFIEDAT",
                table: "ANALYTICS_DAILY_METRICS",
                newName: "MODIFIED_AT");

            migrationBuilder.RenameColumn(
                name: "LASTEVENTAT",
                table: "ANALYTICS_DAILY_METRICS",
                newName: "LAST_EVENT_AT");

            migrationBuilder.RenameColumn(
                name: "ISDELETED",
                table: "ANALYTICS_DAILY_METRICS",
                newName: "IS_DELETED");

            migrationBuilder.RenameColumn(
                name: "ISACTIVE",
                table: "ANALYTICS_DAILY_METRICS",
                newName: "IS_ACTIVE");

            migrationBuilder.RenameColumn(
                name: "EVENTNAME",
                table: "ANALYTICS_DAILY_METRICS",
                newName: "EVENT_NAME");

            migrationBuilder.RenameColumn(
                name: "DELETEDBY",
                table: "ANALYTICS_DAILY_METRICS",
                newName: "DELETED_BY");

            migrationBuilder.RenameColumn(
                name: "DELETEDAT",
                table: "ANALYTICS_DAILY_METRICS",
                newName: "DELETED_AT");

            migrationBuilder.RenameColumn(
                name: "CREATEDBY",
                table: "ANALYTICS_DAILY_METRICS",
                newName: "CREATED_BY");

            migrationBuilder.RenameColumn(
                name: "CREATEDAT",
                table: "ANALYTICS_DAILY_METRICS",
                newName: "CREATED_AT");

            migrationBuilder.RenameColumn(
                name: "BUCKETDATEUTC",
                table: "ANALYTICS_DAILY_METRICS",
                newName: "BUCKET_DATE_UTC");

            migrationBuilder.RenameIndex(
                name: "IX_AnalyticsDailyMetrics_TENANTID",
                table: "ANALYTICS_DAILY_METRICS",
                newName: "IX_ANALYTICS_DAILY_METRICS_TENANT_ID");

            migrationBuilder.AddPrimaryKey(
                name: "PK_ANALYTICS_EVENTS",
                table: "ANALYTICS_EVENTS",
                column: "ID");

            migrationBuilder.AddPrimaryKey(
                name: "PK_ANALYTICS_DAILY_METRICS",
                table: "ANALYTICS_DAILY_METRICS",
                column: "ID");

            migrationBuilder.CreateIndex(
                name: "IX_ANALYTICS_DAILY_METRICS_TENANT_ID_EVENT_NAME_BUCKET_DATE_UTC",
                table: "ANALYTICS_DAILY_METRICS",
                columns: new[] { "TENANT_ID", "EVENT_NAME", "BUCKET_DATE_UTC" },
                unique: true,
                filter: "\"TENANT_ID\" IS NOT NULL");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropPrimaryKey(
                name: "PK_ANALYTICS_EVENTS",
                table: "ANALYTICS_EVENTS");

            migrationBuilder.DropPrimaryKey(
                name: "PK_ANALYTICS_DAILY_METRICS",
                table: "ANALYTICS_DAILY_METRICS");

            migrationBuilder.DropIndex(
                name: "IX_ANALYTICS_DAILY_METRICS_TENANT_ID_EVENT_NAME_BUCKET_DATE_UTC",
                table: "ANALYTICS_DAILY_METRICS");

            migrationBuilder.RenameTable(
                name: "ANALYTICS_EVENTS",
                newName: "AnalyticsEvents");

            migrationBuilder.RenameTable(
                name: "ANALYTICS_DAILY_METRICS",
                newName: "AnalyticsDailyMetrics");

            migrationBuilder.RenameColumn(
                name: "TENANT_ID",
                table: "AnalyticsEvents",
                newName: "TENANTID");

            migrationBuilder.RenameColumn(
                name: "SUBJECT_ENTITY_TYPE_KEY",
                table: "AnalyticsEvents",
                newName: "SUBJECTENTITYTYPEKEY");

            migrationBuilder.RenameColumn(
                name: "SUBJECT_ENTITY_ID",
                table: "AnalyticsEvents",
                newName: "SUBJECTENTITYID");

            migrationBuilder.RenameColumn(
                name: "SOURCE_MODULE",
                table: "AnalyticsEvents",
                newName: "SOURCEMODULE");

            migrationBuilder.RenameColumn(
                name: "SCHEMA_VERSION",
                table: "AnalyticsEvents",
                newName: "SCHEMAVERSION");

            migrationBuilder.RenameColumn(
                name: "PAYLOAD_JSON",
                table: "AnalyticsEvents",
                newName: "PAYLOADJSON");

            migrationBuilder.RenameColumn(
                name: "OCCURRED_AT",
                table: "AnalyticsEvents",
                newName: "OCCURREDAT");

            migrationBuilder.RenameColumn(
                name: "MODIFIED_BY",
                table: "AnalyticsEvents",
                newName: "MODIFIEDBY");

            migrationBuilder.RenameColumn(
                name: "MODIFIED_AT",
                table: "AnalyticsEvents",
                newName: "MODIFIEDAT");

            migrationBuilder.RenameColumn(
                name: "IS_DELETED",
                table: "AnalyticsEvents",
                newName: "ISDELETED");

            migrationBuilder.RenameColumn(
                name: "IS_ACTIVE",
                table: "AnalyticsEvents",
                newName: "ISACTIVE");

            migrationBuilder.RenameColumn(
                name: "IDEMPOTENCY_KEY",
                table: "AnalyticsEvents",
                newName: "IDEMPOTENCYKEY");

            migrationBuilder.RenameColumn(
                name: "EVENT_NAME",
                table: "AnalyticsEvents",
                newName: "EVENTNAME");

            migrationBuilder.RenameColumn(
                name: "DELETED_BY",
                table: "AnalyticsEvents",
                newName: "DELETEDBY");

            migrationBuilder.RenameColumn(
                name: "DELETED_AT",
                table: "AnalyticsEvents",
                newName: "DELETEDAT");

            migrationBuilder.RenameColumn(
                name: "CREATED_BY",
                table: "AnalyticsEvents",
                newName: "CREATEDBY");

            migrationBuilder.RenameColumn(
                name: "CREATED_AT",
                table: "AnalyticsEvents",
                newName: "CREATEDAT");

            migrationBuilder.RenameColumn(
                name: "CORRELATION_ID",
                table: "AnalyticsEvents",
                newName: "CORRELATIONID");

            migrationBuilder.RenameColumn(
                name: "ACTOR_ID",
                table: "AnalyticsEvents",
                newName: "ACTORID");

            migrationBuilder.RenameIndex(
                name: "IX_ANALYTICS_EVENTS_TENANT_ID_IDEMPOTENCY_KEY",
                table: "AnalyticsEvents",
                newName: "IX_AnalyticsEvents_TENANTID_IDEMPOTENCYKEY");

            migrationBuilder.RenameIndex(
                name: "IX_ANALYTICS_EVENTS_TENANT_ID_EVENT_NAME_OCCURRED_AT",
                table: "AnalyticsEvents",
                newName: "IX_AnalyticsEvents_TENANTID_EVENTNAME_OCCURREDAT");

            migrationBuilder.RenameIndex(
                name: "IX_ANALYTICS_EVENTS_TENANT_ID",
                table: "AnalyticsEvents",
                newName: "IX_AnalyticsEvents_TENANTID");

            migrationBuilder.RenameIndex(
                name: "IX_ANALYTICS_EVENTS_SUBJECT_ENTITY_TYPE_KEY_SUBJECT_ENTITY_ID",
                table: "AnalyticsEvents",
                newName: "IX_AnalyticsEvents_SUBJECTENTITYTYPEKEY_SUBJECTENTITYID");

            migrationBuilder.RenameColumn(
                name: "VALUE_SUM",
                table: "AnalyticsDailyMetrics",
                newName: "VALUESUM");

            migrationBuilder.RenameColumn(
                name: "VALUE_MIN",
                table: "AnalyticsDailyMetrics",
                newName: "VALUEMIN");

            migrationBuilder.RenameColumn(
                name: "VALUE_MAX",
                table: "AnalyticsDailyMetrics",
                newName: "VALUEMAX");

            migrationBuilder.RenameColumn(
                name: "TENANT_ID",
                table: "AnalyticsDailyMetrics",
                newName: "TENANTID");

            migrationBuilder.RenameColumn(
                name: "MODIFIED_BY",
                table: "AnalyticsDailyMetrics",
                newName: "MODIFIEDBY");

            migrationBuilder.RenameColumn(
                name: "MODIFIED_AT",
                table: "AnalyticsDailyMetrics",
                newName: "MODIFIEDAT");

            migrationBuilder.RenameColumn(
                name: "LAST_EVENT_AT",
                table: "AnalyticsDailyMetrics",
                newName: "LASTEVENTAT");

            migrationBuilder.RenameColumn(
                name: "IS_DELETED",
                table: "AnalyticsDailyMetrics",
                newName: "ISDELETED");

            migrationBuilder.RenameColumn(
                name: "IS_ACTIVE",
                table: "AnalyticsDailyMetrics",
                newName: "ISACTIVE");

            migrationBuilder.RenameColumn(
                name: "EVENT_NAME",
                table: "AnalyticsDailyMetrics",
                newName: "EVENTNAME");

            migrationBuilder.RenameColumn(
                name: "DELETED_BY",
                table: "AnalyticsDailyMetrics",
                newName: "DELETEDBY");

            migrationBuilder.RenameColumn(
                name: "DELETED_AT",
                table: "AnalyticsDailyMetrics",
                newName: "DELETEDAT");

            migrationBuilder.RenameColumn(
                name: "CREATED_BY",
                table: "AnalyticsDailyMetrics",
                newName: "CREATEDBY");

            migrationBuilder.RenameColumn(
                name: "CREATED_AT",
                table: "AnalyticsDailyMetrics",
                newName: "CREATEDAT");

            migrationBuilder.RenameColumn(
                name: "BUCKET_DATE_UTC",
                table: "AnalyticsDailyMetrics",
                newName: "BUCKETDATEUTC");

            migrationBuilder.RenameIndex(
                name: "IX_ANALYTICS_DAILY_METRICS_TENANT_ID",
                table: "AnalyticsDailyMetrics",
                newName: "IX_AnalyticsDailyMetrics_TENANTID");

            migrationBuilder.AddPrimaryKey(
                name: "PK_AnalyticsEvents",
                table: "AnalyticsEvents",
                column: "ID");

            migrationBuilder.AddPrimaryKey(
                name: "PK_AnalyticsDailyMetrics",
                table: "AnalyticsDailyMetrics",
                column: "ID");

            migrationBuilder.CreateIndex(
                name: "IX_AnalyticsDailyMetrics_TENANTID_EVENTNAME_BUCKETDATEUTC",
                table: "AnalyticsDailyMetrics",
                columns: new[] { "TENANTID", "EVENTNAME", "BUCKETDATEUTC" },
                unique: true,
                filter: "\"TENANTID\" IS NOT NULL");
        }
    }
}
