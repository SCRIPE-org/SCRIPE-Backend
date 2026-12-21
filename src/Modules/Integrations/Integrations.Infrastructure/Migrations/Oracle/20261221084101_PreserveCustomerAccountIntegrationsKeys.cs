using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Integrations.Infrastructure.Migrations.Oracle
{
    /// <inheritdoc />
    public partial class PreserveCustomerAccountIntegrationsKeys : Migration
    {
        // The application may already have saved canonical customer selectors before Up.
        // Count both spellings per action, but rewrite only the source. Down requires a vacant
        // legacy namespace and restores every customer selector for the old publisher.
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder) =>
            Move(migrationBuilder, "user", "customer_account");

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder) =>
            Move(migrationBuilder, "customer_account", "user");

        private static void Move(MigrationBuilder migrationBuilder, string source, string target)
        {
            if (migrationBuilder.ActiveProvider != "Oracle.EntityFrameworkCore")
                throw new System.NotSupportedException("This key migration requires Oracle.");

            migrationBuilder.Sql(
                $"""
                DECLARE
                    session_checks NUMBER;
                    v_policies PLS_INTEGER;
                    v_exempt PLS_INTEGER;
                    v_array JSON_ARRAY_T;
                    v_item JSON_ELEMENT_T;
                    v_value VARCHAR2(32767);
                    v_normalized VARCHAR2(32767);
                    v_action VARCHAR2(32767);
                    v_bit PLS_INTEGER;
                    v_seen PLS_INTEGER;
                    v_changed BOOLEAN;
                    v_result NCLOB;
                    v_space CONSTANT VARCHAR2(6) := ' ' || CHR(9) || CHR(10) || CHR(11) || CHR(12) || CHR(13);
                BEGIN
                    SELECT COUNT(*) INTO session_checks FROM NLS_SESSION_PARAMETERS
                    WHERE PARAMETER IN ('NLS_COMP', 'NLS_SORT') AND VALUE = 'BINARY';
                    IF session_checks <> 2 THEN
                        RAISE_APPLICATION_ERROR(-20009, 'Binary comparisons required for exact migration keys');
                    END IF;
                    SELECT COUNT(*) INTO session_checks FROM SESSION_PRIVS WHERE PRIVILEGE = 'EXEMPT ACCESS POLICY';
                    IF session_checks = 0 AND SYS_CONTEXT('USERENV', 'SESSION_USER') <> 'INTEGRATIONS' THEN
                        RAISE_APPLICATION_ERROR(-20010, 'Require schema owner or full row visibility');
                    END IF;

                    LOCK TABLE "INTEGRATIONS"."WEBHOOK_SUBSCRIPTIONS" IN EXCLUSIVE MODE;
                    SELECT COUNT(*) INTO v_policies FROM ALL_POLICIES
                    WHERE OBJECT_OWNER = 'INTEGRATIONS' AND OBJECT_NAME = 'WEBHOOK_SUBSCRIPTIONS' AND ENABLE = 'YES';
                    SELECT COUNT(*) INTO v_exempt FROM SESSION_PRIVS WHERE PRIVILEGE = 'EXEMPT ACCESS POLICY';
                    IF v_policies > 0 AND v_exempt = 0 THEN
                        RAISE_APPLICATION_ERROR(-20001, 'Webhook migration requires complete row visibility');
                    END IF;

                    -- Validate every row before the write pass. The lock keeps both passes consistent.
                    FOR pass_no IN 1 .. 2 LOOP
                        FOR sub IN (
                            SELECT "ID", "EVENTS", TO_CLOB("EVENTS") AS payload,
                                   CASE WHEN TO_CLOB("EVENTS") IS JSON STRICT THEN 1 ELSE 0 END AS valid_json
                            FROM "INTEGRATIONS"."WEBHOOK_SUBSCRIPTIONS"
                        ) LOOP
                            IF sub.valid_json = 0 OR DBMS_LOB.GETLENGTH(sub."EVENTS") > 4000
                                OR DBMS_LOB.COMPARE(sub."EVENTS", TO_NCLOB(sub.payload)) <> 0 THEN
                                RAISE_APPLICATION_ERROR(-20002, 'Invalid, oversized or lossy webhook selection');
                            END IF;

                            -- Oracle 19c JSON_ARRAY_T.parse rejects objects and other non-array documents.
                            v_array := JSON_ARRAY_T.parse(sub.payload);
                            v_array.on_error(1);
                            v_seen := 0;
                            v_changed := FALSE;
                            FOR i IN 0 .. v_array.get_size() - 1 LOOP
                                v_item := v_array.get(i);
                                IF NOT v_item.is_string() THEN
                                    RAISE_APPLICATION_ERROR(-20003, 'Webhook events must be strings');
                                END IF;
                                v_value := v_array.get_string(i);
                                v_normalized := LOWER(LTRIM(RTRIM(v_value, v_space), v_space));
                                IF SUBSTR(v_normalized, 1, INSTR(v_normalized, '.')) IN ('user.', 'customer_account.') THEN
                                    v_action := SUBSTR(v_normalized, INSTR(v_normalized, '.') + 1);
                                    v_bit := CASE v_action
                                        WHEN 'created' THEN 1 WHEN 'updated' THEN 2 WHEN 'deleted' THEN 4
                                        WHEN 'blocked' THEN 8 WHEN 'unblocked' THEN 16 WHEN 'invited' THEN 32
                                        ELSE 0 END;
                                    IF v_bit > 0 THEN
                                        IF BITAND(v_seen, v_bit) <> 0 THEN
                                            RAISE_APPLICATION_ERROR(-20004, 'Duplicate webhook action');
                                        END IF;
                                        v_seen := v_seen + v_bit;
                                        IF UTL_RAW.CAST_TO_RAW(v_value) = UTL_RAW.CAST_TO_RAW('{source}.' || v_action) THEN
                                            v_array.put(i, '{target}.' || v_action, TRUE);
                                            v_changed := TRUE;
                                        ELSIF UTL_RAW.CAST_TO_RAW(v_value) <> UTL_RAW.CAST_TO_RAW('customer_account.' || v_action) THEN
                                            RAISE_APPLICATION_ERROR(-20004, 'Occupied or noncanonical webhook selector');
                                        END IF;
                                    END IF;
                                END IF;
                            END LOOP;

                            IF v_changed THEN
                                v_result := TO_NCLOB(v_array.to_clob());
                                IF v_result IS NULL OR DBMS_LOB.GETLENGTH(v_result) > 4000 THEN
                                    RAISE_APPLICATION_ERROR(-20005, 'Oversized webhook selection');
                                END IF;
                                IF pass_no = 2 THEN
                                    UPDATE "INTEGRATIONS"."WEBHOOK_SUBSCRIPTIONS"
                                    SET "EVENTS" = v_result WHERE "ID" = sub."ID";
                                END IF;
                            END IF;
                        END LOOP;
                    END LOOP;
                END;
                """
            );
        }
    }
}
