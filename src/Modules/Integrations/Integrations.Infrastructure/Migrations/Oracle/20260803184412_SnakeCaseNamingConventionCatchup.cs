using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Integrations.Infrastructure.Migrations.Oracle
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
            migrationBuilder.DropForeignKey(
                name: "FK_ApiKeyDailyStats_ApiKeys_APIKEYID",
                table: "ApiKeyDailyStats");

            migrationBuilder.DropForeignKey(
                name: "FK_ApiKeyScopeChangeLogs_ApiKeys_APIKEYID",
                table: "ApiKeyScopeChangeLogs");

            migrationBuilder.DropForeignKey(
                name: "FK_ApiKeyUsageLogs_ApiKeys_APIKEYID",
                table: "ApiKeyUsageLogs");

            migrationBuilder.DropForeignKey(
                name: "FK_WebhookDeliveryLogs_WebhookSubscriptions_SUBSCRIPTIONID",
                table: "WebhookDeliveryLogs");

            migrationBuilder.DropPrimaryKey(
                name: "PK_Integrations",
                table: "Integrations");

            migrationBuilder.DropPrimaryKey(
                name: "PK_WebhookSubscriptions",
                table: "WebhookSubscriptions");

            migrationBuilder.DropPrimaryKey(
                name: "PK_WebhookDeliveryLogs",
                table: "WebhookDeliveryLogs");

            migrationBuilder.DropPrimaryKey(
                name: "PK_ApiKeyUsageLogs",
                table: "ApiKeyUsageLogs");

            migrationBuilder.DropPrimaryKey(
                name: "PK_ApiKeyScopeChangeLogs",
                table: "ApiKeyScopeChangeLogs");

            migrationBuilder.DropPrimaryKey(
                name: "PK_ApiKeys",
                table: "ApiKeys");

            migrationBuilder.DropPrimaryKey(
                name: "PK_ApiKeyDailyStats",
                table: "ApiKeyDailyStats");

            migrationBuilder.RenameTable(
                name: "Integrations",
                newName: "INTEGRATIONS");

            migrationBuilder.RenameTable(
                name: "WebhookSubscriptions",
                newName: "WEBHOOK_SUBSCRIPTIONS");

            migrationBuilder.RenameTable(
                name: "WebhookDeliveryLogs",
                newName: "WEBHOOK_DELIVERY_LOGS");

            migrationBuilder.RenameTable(
                name: "ApiKeyUsageLogs",
                newName: "API_KEY_USAGE_LOGS");

            migrationBuilder.RenameTable(
                name: "ApiKeyScopeChangeLogs",
                newName: "API_KEY_SCOPE_CHANGE_LOGS");

            migrationBuilder.RenameTable(
                name: "ApiKeys",
                newName: "API_KEYS");

            migrationBuilder.RenameTable(
                name: "ApiKeyDailyStats",
                newName: "API_KEY_DAILY_STATS");

            migrationBuilder.RenameColumn(
                name: "MODIFIEDBY",
                table: "INTEGRATIONS",
                newName: "MODIFIED_BY");

            migrationBuilder.RenameColumn(
                name: "MODIFIEDAT",
                table: "INTEGRATIONS",
                newName: "MODIFIED_AT");

            migrationBuilder.RenameColumn(
                name: "ISDELETED",
                table: "INTEGRATIONS",
                newName: "IS_DELETED");

            migrationBuilder.RenameColumn(
                name: "ISACTIVE",
                table: "INTEGRATIONS",
                newName: "IS_ACTIVE");

            migrationBuilder.RenameColumn(
                name: "DELETEDBY",
                table: "INTEGRATIONS",
                newName: "DELETED_BY");

            migrationBuilder.RenameColumn(
                name: "DELETEDAT",
                table: "INTEGRATIONS",
                newName: "DELETED_AT");

            migrationBuilder.RenameColumn(
                name: "CREATEDBY",
                table: "INTEGRATIONS",
                newName: "CREATED_BY");

            migrationBuilder.RenameColumn(
                name: "CREATEDAT",
                table: "INTEGRATIONS",
                newName: "CREATED_AT");

            migrationBuilder.RenameColumn(
                name: "TOTALDELIVERIES",
                table: "WEBHOOK_SUBSCRIPTIONS",
                newName: "TOTAL_DELIVERIES");

            migrationBuilder.RenameColumn(
                name: "TENANTID",
                table: "WEBHOOK_SUBSCRIPTIONS",
                newName: "TENANT_ID");

            migrationBuilder.RenameColumn(
                name: "SUCCESSFULDELIVERIES",
                table: "WEBHOOK_SUBSCRIPTIONS",
                newName: "SUCCESSFUL_DELIVERIES");

            migrationBuilder.RenameColumn(
                name: "PREVIOUSSECRETEXPIRESAT",
                table: "WEBHOOK_SUBSCRIPTIONS",
                newName: "PREVIOUS_SECRET_EXPIRES_AT");

            migrationBuilder.RenameColumn(
                name: "PREVIOUSSECRET",
                table: "WEBHOOK_SUBSCRIPTIONS",
                newName: "PREVIOUS_SECRET");

            migrationBuilder.RenameColumn(
                name: "MODIFIEDBY",
                table: "WEBHOOK_SUBSCRIPTIONS",
                newName: "MODIFIED_BY");

            migrationBuilder.RenameColumn(
                name: "MODIFIEDAT",
                table: "WEBHOOK_SUBSCRIPTIONS",
                newName: "MODIFIED_AT");

            migrationBuilder.RenameColumn(
                name: "MAXRETRIES",
                table: "WEBHOOK_SUBSCRIPTIONS",
                newName: "MAX_RETRIES");

            migrationBuilder.RenameColumn(
                name: "MAXCONSECUTIVEFAILURES",
                table: "WEBHOOK_SUBSCRIPTIONS",
                newName: "MAX_CONSECUTIVE_FAILURES");

            migrationBuilder.RenameColumn(
                name: "LASTDELIVERYSTATUS",
                table: "WEBHOOK_SUBSCRIPTIONS",
                newName: "LAST_DELIVERY_STATUS");

            migrationBuilder.RenameColumn(
                name: "LASTDELIVERYAT",
                table: "WEBHOOK_SUBSCRIPTIONS",
                newName: "LAST_DELIVERY_AT");

            migrationBuilder.RenameColumn(
                name: "ISDELETED",
                table: "WEBHOOK_SUBSCRIPTIONS",
                newName: "IS_DELETED");

            migrationBuilder.RenameColumn(
                name: "ISACTIVE",
                table: "WEBHOOK_SUBSCRIPTIONS",
                newName: "IS_ACTIVE");

            migrationBuilder.RenameColumn(
                name: "FAILEDDELIVERIES",
                table: "WEBHOOK_SUBSCRIPTIONS",
                newName: "FAILED_DELIVERIES");

            migrationBuilder.RenameColumn(
                name: "DELETEDBY",
                table: "WEBHOOK_SUBSCRIPTIONS",
                newName: "DELETED_BY");

            migrationBuilder.RenameColumn(
                name: "DELETEDAT",
                table: "WEBHOOK_SUBSCRIPTIONS",
                newName: "DELETED_AT");

            migrationBuilder.RenameColumn(
                name: "CREATEDBY",
                table: "WEBHOOK_SUBSCRIPTIONS",
                newName: "CREATED_BY");

            migrationBuilder.RenameColumn(
                name: "CREATEDAT",
                table: "WEBHOOK_SUBSCRIPTIONS",
                newName: "CREATED_AT");

            migrationBuilder.RenameColumn(
                name: "CONSECUTIVEFAILURES",
                table: "WEBHOOK_SUBSCRIPTIONS",
                newName: "CONSECUTIVE_FAILURES");

            migrationBuilder.RenameIndex(
                name: "IX_WebhookSubscriptions_TENANTID",
                table: "WEBHOOK_SUBSCRIPTIONS",
                newName: "IX_WEBHOOK_SUBSCRIPTIONS_TENANT_ID");

            migrationBuilder.RenameIndex(
                name: "IX_WebhookSubscriptions_ISACTIVE_TENANTID",
                table: "WEBHOOK_SUBSCRIPTIONS",
                newName: "IX_WEBHOOK_SUBSCRIPTIONS_IS_ACTIVE_TENANT_ID");

            migrationBuilder.RenameIndex(
                name: "IX_WebhookSubscriptions_ISACTIVE",
                table: "WEBHOOK_SUBSCRIPTIONS",
                newName: "IX_WEBHOOK_SUBSCRIPTIONS_IS_ACTIVE");

            migrationBuilder.RenameColumn(
                name: "SUBSCRIPTIONID",
                table: "WEBHOOK_DELIVERY_LOGS",
                newName: "SUBSCRIPTION_ID");

            migrationBuilder.RenameColumn(
                name: "RESPONSEBODY",
                table: "WEBHOOK_DELIVERY_LOGS",
                newName: "RESPONSE_BODY");

            migrationBuilder.RenameColumn(
                name: "REQUESTURL",
                table: "WEBHOOK_DELIVERY_LOGS",
                newName: "REQUEST_URL");

            migrationBuilder.RenameColumn(
                name: "REQUESTHEADERS",
                table: "WEBHOOK_DELIVERY_LOGS",
                newName: "REQUEST_HEADERS");

            migrationBuilder.RenameColumn(
                name: "PAYLOADJSON",
                table: "WEBHOOK_DELIVERY_LOGS",
                newName: "PAYLOAD_JSON");

            migrationBuilder.RenameColumn(
                name: "NEXTRETRYAT",
                table: "WEBHOOK_DELIVERY_LOGS",
                newName: "NEXT_RETRY_AT");

            migrationBuilder.RenameColumn(
                name: "MAXATTEMPTS",
                table: "WEBHOOK_DELIVERY_LOGS",
                newName: "MAX_ATTEMPTS");

            migrationBuilder.RenameColumn(
                name: "LATENCYMS",
                table: "WEBHOOK_DELIVERY_LOGS",
                newName: "LATENCY_MS");

            migrationBuilder.RenameColumn(
                name: "ISSUCCESS",
                table: "WEBHOOK_DELIVERY_LOGS",
                newName: "IS_SUCCESS");

            migrationBuilder.RenameColumn(
                name: "HTTPSTATUSCODE",
                table: "WEBHOOK_DELIVERY_LOGS",
                newName: "HTTP_STATUS_CODE");

            migrationBuilder.RenameColumn(
                name: "EVENTTYPE",
                table: "WEBHOOK_DELIVERY_LOGS",
                newName: "EVENT_TYPE");

            migrationBuilder.RenameColumn(
                name: "EVENTTENANTID",
                table: "WEBHOOK_DELIVERY_LOGS",
                newName: "EVENT_TENANT_ID");

            migrationBuilder.RenameColumn(
                name: "EVENTDELIVERYID",
                table: "WEBHOOK_DELIVERY_LOGS",
                newName: "EVENT_DELIVERY_ID");

            migrationBuilder.RenameColumn(
                name: "ERRORMESSAGE",
                table: "WEBHOOK_DELIVERY_LOGS",
                newName: "ERROR_MESSAGE");

            migrationBuilder.RenameColumn(
                name: "CREATEDAT",
                table: "WEBHOOK_DELIVERY_LOGS",
                newName: "CREATED_AT");

            migrationBuilder.RenameColumn(
                name: "ATTEMPTNUMBER",
                table: "WEBHOOK_DELIVERY_LOGS",
                newName: "ATTEMPT_NUMBER");

            migrationBuilder.RenameIndex(
                name: "IX_WebhookDeliveryLogs_SUBSCRIPTIONID_CREATEDAT",
                table: "WEBHOOK_DELIVERY_LOGS",
                newName: "IX_WEBHOOK_DELIVERY_LOGS_SUBSCRIPTION_ID_CREATED_AT");

            migrationBuilder.RenameIndex(
                name: "IX_WebhookDeliveryLogs_SUBSCRIPTIONID",
                table: "WEBHOOK_DELIVERY_LOGS",
                newName: "IX_WEBHOOK_DELIVERY_LOGS_SUBSCRIPTION_ID");

            migrationBuilder.RenameIndex(
                name: "IX_WebhookDeliveryLogs_STATUS_NEXTRETRYAT",
                table: "WEBHOOK_DELIVERY_LOGS",
                newName: "IX_WEBHOOK_DELIVERY_LOGS_STATUS_NEXT_RETRY_AT");

            migrationBuilder.RenameIndex(
                name: "IX_WebhookDeliveryLogs_EVENTTENANTID",
                table: "WEBHOOK_DELIVERY_LOGS",
                newName: "IX_WEBHOOK_DELIVERY_LOGS_EVENT_TENANT_ID");

            migrationBuilder.RenameIndex(
                name: "IX_WebhookDeliveryLogs_EVENTDELIVERYID",
                table: "WEBHOOK_DELIVERY_LOGS",
                newName: "IX_WEBHOOK_DELIVERY_LOGS_EVENT_DELIVERY_ID");

            migrationBuilder.RenameIndex(
                name: "IX_WebhookDeliveryLogs_CREATEDAT",
                table: "WEBHOOK_DELIVERY_LOGS",
                newName: "IX_WEBHOOK_DELIVERY_LOGS_CREATED_AT");

            migrationBuilder.RenameColumn(
                name: "STATUSCODE",
                table: "API_KEY_USAGE_LOGS",
                newName: "STATUS_CODE");

            migrationBuilder.RenameColumn(
                name: "RESPONSETIMEMS",
                table: "API_KEY_USAGE_LOGS",
                newName: "RESPONSE_TIME_MS");

            migrationBuilder.RenameColumn(
                name: "REQUESTEDAT",
                table: "API_KEY_USAGE_LOGS",
                newName: "REQUESTED_AT");

            migrationBuilder.RenameColumn(
                name: "ISDELETED",
                table: "API_KEY_USAGE_LOGS",
                newName: "IS_DELETED");

            migrationBuilder.RenameColumn(
                name: "ISACTIVE",
                table: "API_KEY_USAGE_LOGS",
                newName: "IS_ACTIVE");

            migrationBuilder.RenameColumn(
                name: "IPADDRESS",
                table: "API_KEY_USAGE_LOGS",
                newName: "IP_ADDRESS");

            migrationBuilder.RenameColumn(
                name: "DELETEDBY",
                table: "API_KEY_USAGE_LOGS",
                newName: "DELETED_BY");

            migrationBuilder.RenameColumn(
                name: "DELETEDAT",
                table: "API_KEY_USAGE_LOGS",
                newName: "DELETED_AT");

            migrationBuilder.RenameColumn(
                name: "APIKEYID",
                table: "API_KEY_USAGE_LOGS",
                newName: "API_KEY_ID");

            migrationBuilder.RenameIndex(
                name: "IX_ApiKeyUsageLogs_REQUESTEDAT",
                table: "API_KEY_USAGE_LOGS",
                newName: "IX_API_KEY_USAGE_LOGS_REQUESTED_AT");

            migrationBuilder.RenameIndex(
                name: "IX_ApiKeyUsageLogs_APIKEYID_REQUESTEDAT",
                table: "API_KEY_USAGE_LOGS",
                newName: "IX_API_KEY_USAGE_LOGS_API_KEY_ID_REQUESTED_AT");

            migrationBuilder.RenameColumn(
                name: "PREVIOUSSCOPES",
                table: "API_KEY_SCOPE_CHANGE_LOGS",
                newName: "PREVIOUS_SCOPES");

            migrationBuilder.RenameColumn(
                name: "NEWSCOPES",
                table: "API_KEY_SCOPE_CHANGE_LOGS",
                newName: "NEW_SCOPES");

            migrationBuilder.RenameColumn(
                name: "ISDELETED",
                table: "API_KEY_SCOPE_CHANGE_LOGS",
                newName: "IS_DELETED");

            migrationBuilder.RenameColumn(
                name: "ISACTIVE",
                table: "API_KEY_SCOPE_CHANGE_LOGS",
                newName: "IS_ACTIVE");

            migrationBuilder.RenameColumn(
                name: "DELETEDBY",
                table: "API_KEY_SCOPE_CHANGE_LOGS",
                newName: "DELETED_BY");

            migrationBuilder.RenameColumn(
                name: "DELETEDAT",
                table: "API_KEY_SCOPE_CHANGE_LOGS",
                newName: "DELETED_AT");

            migrationBuilder.RenameColumn(
                name: "CHANGEDBYUSERNAME",
                table: "API_KEY_SCOPE_CHANGE_LOGS",
                newName: "CHANGED_BY_USER_NAME");

            migrationBuilder.RenameColumn(
                name: "CHANGEDBYUSERID",
                table: "API_KEY_SCOPE_CHANGE_LOGS",
                newName: "CHANGED_BY_USER_ID");

            migrationBuilder.RenameColumn(
                name: "CHANGEDAT",
                table: "API_KEY_SCOPE_CHANGE_LOGS",
                newName: "CHANGED_AT");

            migrationBuilder.RenameColumn(
                name: "APIKEYID",
                table: "API_KEY_SCOPE_CHANGE_LOGS",
                newName: "API_KEY_ID");

            migrationBuilder.RenameIndex(
                name: "IX_ApiKeyScopeChangeLogs_APIKEYID_CHANGEDAT",
                table: "API_KEY_SCOPE_CHANGE_LOGS",
                newName: "IX_API_KEY_SCOPE_CHANGE_LOGS_API_KEY_ID_CHANGED_AT");

            migrationBuilder.RenameColumn(
                name: "TOTALSUCCESSHITS",
                table: "API_KEYS",
                newName: "TOTAL_SUCCESS_HITS");

            migrationBuilder.RenameColumn(
                name: "TOTALHITS",
                table: "API_KEYS",
                newName: "TOTAL_HITS");

            migrationBuilder.RenameColumn(
                name: "TOTALFAILUREHITS",
                table: "API_KEYS",
                newName: "TOTAL_FAILURE_HITS");

            migrationBuilder.RenameColumn(
                name: "TENANTID",
                table: "API_KEYS",
                newName: "TENANT_ID");

            migrationBuilder.RenameColumn(
                name: "REVOKEDAT",
                table: "API_KEYS",
                newName: "REVOKED_AT");

            migrationBuilder.RenameColumn(
                name: "RATELIMITPERMINUTE",
                table: "API_KEYS",
                newName: "RATE_LIMIT_PER_MINUTE");

            migrationBuilder.RenameColumn(
                name: "QUOTARESETDAY",
                table: "API_KEYS",
                newName: "QUOTA_RESET_DAY");

            migrationBuilder.RenameColumn(
                name: "MONTHLYQUOTA",
                table: "API_KEYS",
                newName: "MONTHLY_QUOTA");

            migrationBuilder.RenameColumn(
                name: "MODIFIEDBY",
                table: "API_KEYS",
                newName: "MODIFIED_BY");

            migrationBuilder.RenameColumn(
                name: "MODIFIEDAT",
                table: "API_KEYS",
                newName: "MODIFIED_AT");

            migrationBuilder.RenameColumn(
                name: "LASTUSEDFROMIP",
                table: "API_KEYS",
                newName: "LAST_USED_FROM_IP");

            migrationBuilder.RenameColumn(
                name: "LASTUSEDAT",
                table: "API_KEYS",
                newName: "LAST_USED_AT");

            migrationBuilder.RenameColumn(
                name: "KEYHASH",
                table: "API_KEYS",
                newName: "KEY_HASH");

            migrationBuilder.RenameColumn(
                name: "ISDELETED",
                table: "API_KEYS",
                newName: "IS_DELETED");

            migrationBuilder.RenameColumn(
                name: "ISACTIVE",
                table: "API_KEYS",
                newName: "IS_ACTIVE");

            migrationBuilder.RenameColumn(
                name: "IPWHITELIST",
                table: "API_KEYS",
                newName: "IP_WHITELIST");

            migrationBuilder.RenameColumn(
                name: "EXPIRESAT",
                table: "API_KEYS",
                newName: "EXPIRES_AT");

            migrationBuilder.RenameColumn(
                name: "DELETEDBY",
                table: "API_KEYS",
                newName: "DELETED_BY");

            migrationBuilder.RenameColumn(
                name: "DELETEDAT",
                table: "API_KEYS",
                newName: "DELETED_AT");

            migrationBuilder.RenameColumn(
                name: "CREATEDBY",
                table: "API_KEYS",
                newName: "CREATED_BY");

            migrationBuilder.RenameColumn(
                name: "CREATEDAT",
                table: "API_KEYS",
                newName: "CREATED_AT");

            migrationBuilder.RenameColumn(
                name: "BURSTALLOWANCEPERCENT",
                table: "API_KEYS",
                newName: "BURST_ALLOWANCE_PERCENT");

            migrationBuilder.RenameColumn(
                name: "ALERTTHRESHOLDPERCENT",
                table: "API_KEYS",
                newName: "ALERT_THRESHOLD_PERCENT");

            migrationBuilder.RenameIndex(
                name: "IX_ApiKeys_TENANTID_PREFIX",
                table: "API_KEYS",
                newName: "IX_API_KEYS_TENANT_ID_PREFIX");

            migrationBuilder.RenameIndex(
                name: "IX_ApiKeys_TENANTID",
                table: "API_KEYS",
                newName: "IX_API_KEYS_TENANT_ID");

            migrationBuilder.RenameIndex(
                name: "IX_ApiKeys_KEYHASH",
                table: "API_KEYS",
                newName: "IX_API_KEYS_KEY_HASH");

            migrationBuilder.RenameColumn(
                name: "TOTALHITS",
                table: "API_KEY_DAILY_STATS",
                newName: "TOTAL_HITS");

            migrationBuilder.RenameColumn(
                name: "SUCCESSHITS",
                table: "API_KEY_DAILY_STATS",
                newName: "SUCCESS_HITS");

            migrationBuilder.RenameColumn(
                name: "PEAKHITSINHOUR",
                table: "API_KEY_DAILY_STATS",
                newName: "PEAK_HITS_IN_HOUR");

            migrationBuilder.RenameColumn(
                name: "ISDELETED",
                table: "API_KEY_DAILY_STATS",
                newName: "IS_DELETED");

            migrationBuilder.RenameColumn(
                name: "ISACTIVE",
                table: "API_KEY_DAILY_STATS",
                newName: "IS_ACTIVE");

            migrationBuilder.RenameColumn(
                name: "FAILUREHITS",
                table: "API_KEY_DAILY_STATS",
                newName: "FAILURE_HITS");

            migrationBuilder.RenameColumn(
                name: "DELETEDBY",
                table: "API_KEY_DAILY_STATS",
                newName: "DELETED_BY");

            migrationBuilder.RenameColumn(
                name: "DELETEDAT",
                table: "API_KEY_DAILY_STATS",
                newName: "DELETED_AT");

            migrationBuilder.RenameColumn(
                name: "AVGRESPONSETIMEMS",
                table: "API_KEY_DAILY_STATS",
                newName: "AVG_RESPONSE_TIME_MS");

            migrationBuilder.RenameColumn(
                name: "APIKEYID",
                table: "API_KEY_DAILY_STATS",
                newName: "API_KEY_ID");

            migrationBuilder.RenameIndex(
                name: "IX_ApiKeyDailyStats_DATE",
                table: "API_KEY_DAILY_STATS",
                newName: "IX_API_KEY_DAILY_STATS_DATE");

            migrationBuilder.RenameIndex(
                name: "IX_ApiKeyDailyStats_APIKEYID_DATE",
                table: "API_KEY_DAILY_STATS",
                newName: "IX_API_KEY_DAILY_STATS_API_KEY_ID_DATE");

            migrationBuilder.AddPrimaryKey(
                name: "PK_INTEGRATIONS",
                table: "INTEGRATIONS",
                column: "ID");

            migrationBuilder.AddPrimaryKey(
                name: "PK_WEBHOOK_SUBSCRIPTIONS",
                table: "WEBHOOK_SUBSCRIPTIONS",
                column: "ID");

            migrationBuilder.AddPrimaryKey(
                name: "PK_WEBHOOK_DELIVERY_LOGS",
                table: "WEBHOOK_DELIVERY_LOGS",
                column: "ID");

            migrationBuilder.AddPrimaryKey(
                name: "PK_API_KEY_USAGE_LOGS",
                table: "API_KEY_USAGE_LOGS",
                column: "ID");

            migrationBuilder.AddPrimaryKey(
                name: "PK_API_KEY_SCOPE_CHANGE_LOGS",
                table: "API_KEY_SCOPE_CHANGE_LOGS",
                column: "ID");

            migrationBuilder.AddPrimaryKey(
                name: "PK_API_KEYS",
                table: "API_KEYS",
                column: "ID");

            migrationBuilder.AddPrimaryKey(
                name: "PK_API_KEY_DAILY_STATS",
                table: "API_KEY_DAILY_STATS",
                column: "ID");

            migrationBuilder.AddForeignKey(
                name: "FK_API_KEY_DAILY_STATS_API_KEYS_API_KEY_ID",
                table: "API_KEY_DAILY_STATS",
                column: "API_KEY_ID",
                principalTable: "API_KEYS",
                principalColumn: "ID",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_API_KEY_SCOPE_CHANGE_LOGS_API_KEYS_API_KEY_ID",
                table: "API_KEY_SCOPE_CHANGE_LOGS",
                column: "API_KEY_ID",
                principalTable: "API_KEYS",
                principalColumn: "ID",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_API_KEY_USAGE_LOGS_API_KEYS_API_KEY_ID",
                table: "API_KEY_USAGE_LOGS",
                column: "API_KEY_ID",
                principalTable: "API_KEYS",
                principalColumn: "ID",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_WEBHOOK_DELIVERY_LOGS_WEBHOOK_SUBSCRIPTIONS_SUBSCRIPTION_ID",
                table: "WEBHOOK_DELIVERY_LOGS",
                column: "SUBSCRIPTION_ID",
                principalTable: "WEBHOOK_SUBSCRIPTIONS",
                principalColumn: "ID",
                onDelete: ReferentialAction.Cascade);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_API_KEY_DAILY_STATS_API_KEYS_API_KEY_ID",
                table: "API_KEY_DAILY_STATS");

            migrationBuilder.DropForeignKey(
                name: "FK_API_KEY_SCOPE_CHANGE_LOGS_API_KEYS_API_KEY_ID",
                table: "API_KEY_SCOPE_CHANGE_LOGS");

            migrationBuilder.DropForeignKey(
                name: "FK_API_KEY_USAGE_LOGS_API_KEYS_API_KEY_ID",
                table: "API_KEY_USAGE_LOGS");

            migrationBuilder.DropForeignKey(
                name: "FK_WEBHOOK_DELIVERY_LOGS_WEBHOOK_SUBSCRIPTIONS_SUBSCRIPTION_ID",
                table: "WEBHOOK_DELIVERY_LOGS");

            migrationBuilder.DropPrimaryKey(
                name: "PK_INTEGRATIONS",
                table: "INTEGRATIONS");

            migrationBuilder.DropPrimaryKey(
                name: "PK_WEBHOOK_SUBSCRIPTIONS",
                table: "WEBHOOK_SUBSCRIPTIONS");

            migrationBuilder.DropPrimaryKey(
                name: "PK_WEBHOOK_DELIVERY_LOGS",
                table: "WEBHOOK_DELIVERY_LOGS");

            migrationBuilder.DropPrimaryKey(
                name: "PK_API_KEYS",
                table: "API_KEYS");

            migrationBuilder.DropPrimaryKey(
                name: "PK_API_KEY_USAGE_LOGS",
                table: "API_KEY_USAGE_LOGS");

            migrationBuilder.DropPrimaryKey(
                name: "PK_API_KEY_SCOPE_CHANGE_LOGS",
                table: "API_KEY_SCOPE_CHANGE_LOGS");

            migrationBuilder.DropPrimaryKey(
                name: "PK_API_KEY_DAILY_STATS",
                table: "API_KEY_DAILY_STATS");

            migrationBuilder.RenameTable(
                name: "INTEGRATIONS",
                newName: "Integrations");

            migrationBuilder.RenameTable(
                name: "WEBHOOK_SUBSCRIPTIONS",
                newName: "WebhookSubscriptions");

            migrationBuilder.RenameTable(
                name: "WEBHOOK_DELIVERY_LOGS",
                newName: "WebhookDeliveryLogs");

            migrationBuilder.RenameTable(
                name: "API_KEYS",
                newName: "ApiKeys");

            migrationBuilder.RenameTable(
                name: "API_KEY_USAGE_LOGS",
                newName: "ApiKeyUsageLogs");

            migrationBuilder.RenameTable(
                name: "API_KEY_SCOPE_CHANGE_LOGS",
                newName: "ApiKeyScopeChangeLogs");

            migrationBuilder.RenameTable(
                name: "API_KEY_DAILY_STATS",
                newName: "ApiKeyDailyStats");

            migrationBuilder.RenameColumn(
                name: "MODIFIED_BY",
                table: "Integrations",
                newName: "MODIFIEDBY");

            migrationBuilder.RenameColumn(
                name: "MODIFIED_AT",
                table: "Integrations",
                newName: "MODIFIEDAT");

            migrationBuilder.RenameColumn(
                name: "IS_DELETED",
                table: "Integrations",
                newName: "ISDELETED");

            migrationBuilder.RenameColumn(
                name: "IS_ACTIVE",
                table: "Integrations",
                newName: "ISACTIVE");

            migrationBuilder.RenameColumn(
                name: "DELETED_BY",
                table: "Integrations",
                newName: "DELETEDBY");

            migrationBuilder.RenameColumn(
                name: "DELETED_AT",
                table: "Integrations",
                newName: "DELETEDAT");

            migrationBuilder.RenameColumn(
                name: "CREATED_BY",
                table: "Integrations",
                newName: "CREATEDBY");

            migrationBuilder.RenameColumn(
                name: "CREATED_AT",
                table: "Integrations",
                newName: "CREATEDAT");

            migrationBuilder.RenameColumn(
                name: "TOTAL_DELIVERIES",
                table: "WebhookSubscriptions",
                newName: "TOTALDELIVERIES");

            migrationBuilder.RenameColumn(
                name: "TENANT_ID",
                table: "WebhookSubscriptions",
                newName: "TENANTID");

            migrationBuilder.RenameColumn(
                name: "SUCCESSFUL_DELIVERIES",
                table: "WebhookSubscriptions",
                newName: "SUCCESSFULDELIVERIES");

            migrationBuilder.RenameColumn(
                name: "PREVIOUS_SECRET_EXPIRES_AT",
                table: "WebhookSubscriptions",
                newName: "PREVIOUSSECRETEXPIRESAT");

            migrationBuilder.RenameColumn(
                name: "PREVIOUS_SECRET",
                table: "WebhookSubscriptions",
                newName: "PREVIOUSSECRET");

            migrationBuilder.RenameColumn(
                name: "MODIFIED_BY",
                table: "WebhookSubscriptions",
                newName: "MODIFIEDBY");

            migrationBuilder.RenameColumn(
                name: "MODIFIED_AT",
                table: "WebhookSubscriptions",
                newName: "MODIFIEDAT");

            migrationBuilder.RenameColumn(
                name: "MAX_RETRIES",
                table: "WebhookSubscriptions",
                newName: "MAXRETRIES");

            migrationBuilder.RenameColumn(
                name: "MAX_CONSECUTIVE_FAILURES",
                table: "WebhookSubscriptions",
                newName: "MAXCONSECUTIVEFAILURES");

            migrationBuilder.RenameColumn(
                name: "LAST_DELIVERY_STATUS",
                table: "WebhookSubscriptions",
                newName: "LASTDELIVERYSTATUS");

            migrationBuilder.RenameColumn(
                name: "LAST_DELIVERY_AT",
                table: "WebhookSubscriptions",
                newName: "LASTDELIVERYAT");

            migrationBuilder.RenameColumn(
                name: "IS_DELETED",
                table: "WebhookSubscriptions",
                newName: "ISDELETED");

            migrationBuilder.RenameColumn(
                name: "IS_ACTIVE",
                table: "WebhookSubscriptions",
                newName: "ISACTIVE");

            migrationBuilder.RenameColumn(
                name: "FAILED_DELIVERIES",
                table: "WebhookSubscriptions",
                newName: "FAILEDDELIVERIES");

            migrationBuilder.RenameColumn(
                name: "DELETED_BY",
                table: "WebhookSubscriptions",
                newName: "DELETEDBY");

            migrationBuilder.RenameColumn(
                name: "DELETED_AT",
                table: "WebhookSubscriptions",
                newName: "DELETEDAT");

            migrationBuilder.RenameColumn(
                name: "CREATED_BY",
                table: "WebhookSubscriptions",
                newName: "CREATEDBY");

            migrationBuilder.RenameColumn(
                name: "CREATED_AT",
                table: "WebhookSubscriptions",
                newName: "CREATEDAT");

            migrationBuilder.RenameColumn(
                name: "CONSECUTIVE_FAILURES",
                table: "WebhookSubscriptions",
                newName: "CONSECUTIVEFAILURES");

            migrationBuilder.RenameIndex(
                name: "IX_WEBHOOK_SUBSCRIPTIONS_TENANT_ID",
                table: "WebhookSubscriptions",
                newName: "IX_WebhookSubscriptions_TENANTID");

            migrationBuilder.RenameIndex(
                name: "IX_WEBHOOK_SUBSCRIPTIONS_IS_ACTIVE_TENANT_ID",
                table: "WebhookSubscriptions",
                newName: "IX_WebhookSubscriptions_ISACTIVE_TENANTID");

            migrationBuilder.RenameIndex(
                name: "IX_WEBHOOK_SUBSCRIPTIONS_IS_ACTIVE",
                table: "WebhookSubscriptions",
                newName: "IX_WebhookSubscriptions_ISACTIVE");

            migrationBuilder.RenameColumn(
                name: "SUBSCRIPTION_ID",
                table: "WebhookDeliveryLogs",
                newName: "SUBSCRIPTIONID");

            migrationBuilder.RenameColumn(
                name: "RESPONSE_BODY",
                table: "WebhookDeliveryLogs",
                newName: "RESPONSEBODY");

            migrationBuilder.RenameColumn(
                name: "REQUEST_URL",
                table: "WebhookDeliveryLogs",
                newName: "REQUESTURL");

            migrationBuilder.RenameColumn(
                name: "REQUEST_HEADERS",
                table: "WebhookDeliveryLogs",
                newName: "REQUESTHEADERS");

            migrationBuilder.RenameColumn(
                name: "PAYLOAD_JSON",
                table: "WebhookDeliveryLogs",
                newName: "PAYLOADJSON");

            migrationBuilder.RenameColumn(
                name: "NEXT_RETRY_AT",
                table: "WebhookDeliveryLogs",
                newName: "NEXTRETRYAT");

            migrationBuilder.RenameColumn(
                name: "MAX_ATTEMPTS",
                table: "WebhookDeliveryLogs",
                newName: "MAXATTEMPTS");

            migrationBuilder.RenameColumn(
                name: "LATENCY_MS",
                table: "WebhookDeliveryLogs",
                newName: "LATENCYMS");

            migrationBuilder.RenameColumn(
                name: "IS_SUCCESS",
                table: "WebhookDeliveryLogs",
                newName: "ISSUCCESS");

            migrationBuilder.RenameColumn(
                name: "HTTP_STATUS_CODE",
                table: "WebhookDeliveryLogs",
                newName: "HTTPSTATUSCODE");

            migrationBuilder.RenameColumn(
                name: "EVENT_TYPE",
                table: "WebhookDeliveryLogs",
                newName: "EVENTTYPE");

            migrationBuilder.RenameColumn(
                name: "EVENT_TENANT_ID",
                table: "WebhookDeliveryLogs",
                newName: "EVENTTENANTID");

            migrationBuilder.RenameColumn(
                name: "EVENT_DELIVERY_ID",
                table: "WebhookDeliveryLogs",
                newName: "EVENTDELIVERYID");

            migrationBuilder.RenameColumn(
                name: "ERROR_MESSAGE",
                table: "WebhookDeliveryLogs",
                newName: "ERRORMESSAGE");

            migrationBuilder.RenameColumn(
                name: "CREATED_AT",
                table: "WebhookDeliveryLogs",
                newName: "CREATEDAT");

            migrationBuilder.RenameColumn(
                name: "ATTEMPT_NUMBER",
                table: "WebhookDeliveryLogs",
                newName: "ATTEMPTNUMBER");

            migrationBuilder.RenameIndex(
                name: "IX_WEBHOOK_DELIVERY_LOGS_SUBSCRIPTION_ID_CREATED_AT",
                table: "WebhookDeliveryLogs",
                newName: "IX_WebhookDeliveryLogs_SUBSCRIPTIONID_CREATEDAT");

            migrationBuilder.RenameIndex(
                name: "IX_WEBHOOK_DELIVERY_LOGS_SUBSCRIPTION_ID",
                table: "WebhookDeliveryLogs",
                newName: "IX_WebhookDeliveryLogs_SUBSCRIPTIONID");

            migrationBuilder.RenameIndex(
                name: "IX_WEBHOOK_DELIVERY_LOGS_STATUS_NEXT_RETRY_AT",
                table: "WebhookDeliveryLogs",
                newName: "IX_WebhookDeliveryLogs_STATUS_NEXTRETRYAT");

            migrationBuilder.RenameIndex(
                name: "IX_WEBHOOK_DELIVERY_LOGS_EVENT_TENANT_ID",
                table: "WebhookDeliveryLogs",
                newName: "IX_WebhookDeliveryLogs_EVENTTENANTID");

            migrationBuilder.RenameIndex(
                name: "IX_WEBHOOK_DELIVERY_LOGS_EVENT_DELIVERY_ID",
                table: "WebhookDeliveryLogs",
                newName: "IX_WebhookDeliveryLogs_EVENTDELIVERYID");

            migrationBuilder.RenameIndex(
                name: "IX_WEBHOOK_DELIVERY_LOGS_CREATED_AT",
                table: "WebhookDeliveryLogs",
                newName: "IX_WebhookDeliveryLogs_CREATEDAT");

            migrationBuilder.RenameColumn(
                name: "TOTAL_SUCCESS_HITS",
                table: "ApiKeys",
                newName: "TOTALSUCCESSHITS");

            migrationBuilder.RenameColumn(
                name: "TOTAL_HITS",
                table: "ApiKeys",
                newName: "TOTALHITS");

            migrationBuilder.RenameColumn(
                name: "TOTAL_FAILURE_HITS",
                table: "ApiKeys",
                newName: "TOTALFAILUREHITS");

            migrationBuilder.RenameColumn(
                name: "TENANT_ID",
                table: "ApiKeys",
                newName: "TENANTID");

            migrationBuilder.RenameColumn(
                name: "REVOKED_AT",
                table: "ApiKeys",
                newName: "REVOKEDAT");

            migrationBuilder.RenameColumn(
                name: "RATE_LIMIT_PER_MINUTE",
                table: "ApiKeys",
                newName: "RATELIMITPERMINUTE");

            migrationBuilder.RenameColumn(
                name: "QUOTA_RESET_DAY",
                table: "ApiKeys",
                newName: "QUOTARESETDAY");

            migrationBuilder.RenameColumn(
                name: "MONTHLY_QUOTA",
                table: "ApiKeys",
                newName: "MONTHLYQUOTA");

            migrationBuilder.RenameColumn(
                name: "MODIFIED_BY",
                table: "ApiKeys",
                newName: "MODIFIEDBY");

            migrationBuilder.RenameColumn(
                name: "MODIFIED_AT",
                table: "ApiKeys",
                newName: "MODIFIEDAT");

            migrationBuilder.RenameColumn(
                name: "LAST_USED_FROM_IP",
                table: "ApiKeys",
                newName: "LASTUSEDFROMIP");

            migrationBuilder.RenameColumn(
                name: "LAST_USED_AT",
                table: "ApiKeys",
                newName: "LASTUSEDAT");

            migrationBuilder.RenameColumn(
                name: "KEY_HASH",
                table: "ApiKeys",
                newName: "KEYHASH");

            migrationBuilder.RenameColumn(
                name: "IS_DELETED",
                table: "ApiKeys",
                newName: "ISDELETED");

            migrationBuilder.RenameColumn(
                name: "IS_ACTIVE",
                table: "ApiKeys",
                newName: "ISACTIVE");

            migrationBuilder.RenameColumn(
                name: "IP_WHITELIST",
                table: "ApiKeys",
                newName: "IPWHITELIST");

            migrationBuilder.RenameColumn(
                name: "EXPIRES_AT",
                table: "ApiKeys",
                newName: "EXPIRESAT");

            migrationBuilder.RenameColumn(
                name: "DELETED_BY",
                table: "ApiKeys",
                newName: "DELETEDBY");

            migrationBuilder.RenameColumn(
                name: "DELETED_AT",
                table: "ApiKeys",
                newName: "DELETEDAT");

            migrationBuilder.RenameColumn(
                name: "CREATED_BY",
                table: "ApiKeys",
                newName: "CREATEDBY");

            migrationBuilder.RenameColumn(
                name: "CREATED_AT",
                table: "ApiKeys",
                newName: "CREATEDAT");

            migrationBuilder.RenameColumn(
                name: "BURST_ALLOWANCE_PERCENT",
                table: "ApiKeys",
                newName: "BURSTALLOWANCEPERCENT");

            migrationBuilder.RenameColumn(
                name: "ALERT_THRESHOLD_PERCENT",
                table: "ApiKeys",
                newName: "ALERTTHRESHOLDPERCENT");

            migrationBuilder.RenameIndex(
                name: "IX_API_KEYS_TENANT_ID_PREFIX",
                table: "ApiKeys",
                newName: "IX_ApiKeys_TENANTID_PREFIX");

            migrationBuilder.RenameIndex(
                name: "IX_API_KEYS_TENANT_ID",
                table: "ApiKeys",
                newName: "IX_ApiKeys_TENANTID");

            migrationBuilder.RenameIndex(
                name: "IX_API_KEYS_KEY_HASH",
                table: "ApiKeys",
                newName: "IX_ApiKeys_KEYHASH");

            migrationBuilder.RenameColumn(
                name: "STATUS_CODE",
                table: "ApiKeyUsageLogs",
                newName: "STATUSCODE");

            migrationBuilder.RenameColumn(
                name: "RESPONSE_TIME_MS",
                table: "ApiKeyUsageLogs",
                newName: "RESPONSETIMEMS");

            migrationBuilder.RenameColumn(
                name: "REQUESTED_AT",
                table: "ApiKeyUsageLogs",
                newName: "REQUESTEDAT");

            migrationBuilder.RenameColumn(
                name: "IS_DELETED",
                table: "ApiKeyUsageLogs",
                newName: "ISDELETED");

            migrationBuilder.RenameColumn(
                name: "IS_ACTIVE",
                table: "ApiKeyUsageLogs",
                newName: "ISACTIVE");

            migrationBuilder.RenameColumn(
                name: "IP_ADDRESS",
                table: "ApiKeyUsageLogs",
                newName: "IPADDRESS");

            migrationBuilder.RenameColumn(
                name: "DELETED_BY",
                table: "ApiKeyUsageLogs",
                newName: "DELETEDBY");

            migrationBuilder.RenameColumn(
                name: "DELETED_AT",
                table: "ApiKeyUsageLogs",
                newName: "DELETEDAT");

            migrationBuilder.RenameColumn(
                name: "API_KEY_ID",
                table: "ApiKeyUsageLogs",
                newName: "APIKEYID");

            migrationBuilder.RenameIndex(
                name: "IX_API_KEY_USAGE_LOGS_REQUESTED_AT",
                table: "ApiKeyUsageLogs",
                newName: "IX_ApiKeyUsageLogs_REQUESTEDAT");

            migrationBuilder.RenameIndex(
                name: "IX_API_KEY_USAGE_LOGS_API_KEY_ID_REQUESTED_AT",
                table: "ApiKeyUsageLogs",
                newName: "IX_ApiKeyUsageLogs_APIKEYID_REQUESTEDAT");

            migrationBuilder.RenameColumn(
                name: "PREVIOUS_SCOPES",
                table: "ApiKeyScopeChangeLogs",
                newName: "PREVIOUSSCOPES");

            migrationBuilder.RenameColumn(
                name: "NEW_SCOPES",
                table: "ApiKeyScopeChangeLogs",
                newName: "NEWSCOPES");

            migrationBuilder.RenameColumn(
                name: "IS_DELETED",
                table: "ApiKeyScopeChangeLogs",
                newName: "ISDELETED");

            migrationBuilder.RenameColumn(
                name: "IS_ACTIVE",
                table: "ApiKeyScopeChangeLogs",
                newName: "ISACTIVE");

            migrationBuilder.RenameColumn(
                name: "DELETED_BY",
                table: "ApiKeyScopeChangeLogs",
                newName: "DELETEDBY");

            migrationBuilder.RenameColumn(
                name: "DELETED_AT",
                table: "ApiKeyScopeChangeLogs",
                newName: "DELETEDAT");

            migrationBuilder.RenameColumn(
                name: "CHANGED_BY_USER_NAME",
                table: "ApiKeyScopeChangeLogs",
                newName: "CHANGEDBYUSERNAME");

            migrationBuilder.RenameColumn(
                name: "CHANGED_BY_USER_ID",
                table: "ApiKeyScopeChangeLogs",
                newName: "CHANGEDBYUSERID");

            migrationBuilder.RenameColumn(
                name: "CHANGED_AT",
                table: "ApiKeyScopeChangeLogs",
                newName: "CHANGEDAT");

            migrationBuilder.RenameColumn(
                name: "API_KEY_ID",
                table: "ApiKeyScopeChangeLogs",
                newName: "APIKEYID");

            migrationBuilder.RenameIndex(
                name: "IX_API_KEY_SCOPE_CHANGE_LOGS_API_KEY_ID_CHANGED_AT",
                table: "ApiKeyScopeChangeLogs",
                newName: "IX_ApiKeyScopeChangeLogs_APIKEYID_CHANGEDAT");

            migrationBuilder.RenameColumn(
                name: "TOTAL_HITS",
                table: "ApiKeyDailyStats",
                newName: "TOTALHITS");

            migrationBuilder.RenameColumn(
                name: "SUCCESS_HITS",
                table: "ApiKeyDailyStats",
                newName: "SUCCESSHITS");

            migrationBuilder.RenameColumn(
                name: "PEAK_HITS_IN_HOUR",
                table: "ApiKeyDailyStats",
                newName: "PEAKHITSINHOUR");

            migrationBuilder.RenameColumn(
                name: "IS_DELETED",
                table: "ApiKeyDailyStats",
                newName: "ISDELETED");

            migrationBuilder.RenameColumn(
                name: "IS_ACTIVE",
                table: "ApiKeyDailyStats",
                newName: "ISACTIVE");

            migrationBuilder.RenameColumn(
                name: "FAILURE_HITS",
                table: "ApiKeyDailyStats",
                newName: "FAILUREHITS");

            migrationBuilder.RenameColumn(
                name: "DELETED_BY",
                table: "ApiKeyDailyStats",
                newName: "DELETEDBY");

            migrationBuilder.RenameColumn(
                name: "DELETED_AT",
                table: "ApiKeyDailyStats",
                newName: "DELETEDAT");

            migrationBuilder.RenameColumn(
                name: "AVG_RESPONSE_TIME_MS",
                table: "ApiKeyDailyStats",
                newName: "AVGRESPONSETIMEMS");

            migrationBuilder.RenameColumn(
                name: "API_KEY_ID",
                table: "ApiKeyDailyStats",
                newName: "APIKEYID");

            migrationBuilder.RenameIndex(
                name: "IX_API_KEY_DAILY_STATS_DATE",
                table: "ApiKeyDailyStats",
                newName: "IX_ApiKeyDailyStats_DATE");

            migrationBuilder.RenameIndex(
                name: "IX_API_KEY_DAILY_STATS_API_KEY_ID_DATE",
                table: "ApiKeyDailyStats",
                newName: "IX_ApiKeyDailyStats_APIKEYID_DATE");

            migrationBuilder.AddPrimaryKey(
                name: "PK_Integrations",
                table: "Integrations",
                column: "ID");

            migrationBuilder.AddPrimaryKey(
                name: "PK_WebhookSubscriptions",
                table: "WebhookSubscriptions",
                column: "ID");

            migrationBuilder.AddPrimaryKey(
                name: "PK_WebhookDeliveryLogs",
                table: "WebhookDeliveryLogs",
                column: "ID");

            migrationBuilder.AddPrimaryKey(
                name: "PK_ApiKeys",
                table: "ApiKeys",
                column: "ID");

            migrationBuilder.AddPrimaryKey(
                name: "PK_ApiKeyUsageLogs",
                table: "ApiKeyUsageLogs",
                column: "ID");

            migrationBuilder.AddPrimaryKey(
                name: "PK_ApiKeyScopeChangeLogs",
                table: "ApiKeyScopeChangeLogs",
                column: "ID");

            migrationBuilder.AddPrimaryKey(
                name: "PK_ApiKeyDailyStats",
                table: "ApiKeyDailyStats",
                column: "ID");

            migrationBuilder.AddForeignKey(
                name: "FK_ApiKeyDailyStats_ApiKeys_APIKEYID",
                table: "ApiKeyDailyStats",
                column: "APIKEYID",
                principalTable: "ApiKeys",
                principalColumn: "ID",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_ApiKeyScopeChangeLogs_ApiKeys_APIKEYID",
                table: "ApiKeyScopeChangeLogs",
                column: "APIKEYID",
                principalTable: "ApiKeys",
                principalColumn: "ID",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_ApiKeyUsageLogs_ApiKeys_APIKEYID",
                table: "ApiKeyUsageLogs",
                column: "APIKEYID",
                principalTable: "ApiKeys",
                principalColumn: "ID",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_WebhookDeliveryLogs_WebhookSubscriptions_SUBSCRIPTIONID",
                table: "WebhookDeliveryLogs",
                column: "SUBSCRIPTIONID",
                principalTable: "WebhookSubscriptions",
                principalColumn: "ID",
                onDelete: ReferentialAction.Cascade);
        }
    }
}
