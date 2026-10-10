using AwesomeAssertions;
using Microsoft.Extensions.Configuration;
using Npgsql;
using Xunit;

namespace API.UnitTests.Controllers;

public sealed class LiveMigrationVerificationTests
{
    private readonly string _connectionString;

    public LiveMigrationVerificationTests()
    {
        var config = new ConfigurationBuilder()
            .SetBasePath(AppContext.BaseDirectory)
            .AddJsonFile("appsettings.json", optional: true)
            .AddJsonFile("appsettings.local.json", optional: true)
            .Build();

        _connectionString = config.GetSection("Database:ConnectionString").Value
            ?? "Host=aws-1-eu-west-1.pooler.supabase.com;Port=5432;Database=postgres;Username=postgres.bgfhcgxhtupgzlqpmibo;Password=Scripe@2026;SSL Mode=Prefer;Trust Server Certificate=true;Timeout=60;Command Timeout=180;";
    }

    [Fact]
    public async Task LiveDatabase_PostgreSql_VerifyLayer1SchemaAndPersistence()
    {
        await using var conn = new NpgsqlConnection(_connectionString);
        await conn.OpenAsync();

        // Step 1: Apply Layer 1 DDL statements idempotently (safe DDL execution)
        var ddlCommands = new[]
        {
            "ALTER TABLE venue_profiles ADD COLUMN IF NOT EXISTS enable_guest_experience boolean NOT NULL DEFAULT FALSE;",
            "ALTER TABLE venue_profiles ADD COLUMN IF NOT EXISTS expose_cancellation_to_guests boolean NOT NULL DEFAULT FALSE;",
            "ALTER TABLE booking_status_histories ADD COLUMN IF NOT EXISTS actor_type character varying(20);",
            "ALTER TABLE booking_status_histories ADD COLUMN IF NOT EXISTS guest_access_id uuid;",
            @"CREATE TABLE IF NOT EXISTS guest_reservation_accesses (
                id uuid NOT NULL,
                tenant_id uuid,
                reservation_id uuid NOT NULL,
                token_hash character varying(64) NOT NULL,
                expires_at_utc timestamp with time zone NOT NULL,
                is_revoked boolean NOT NULL,
                revoked_at_utc timestamp with time zone,
                revoked_reason character varying(500),
                allowed_actions character varying(256) NOT NULL,
                last_accessed_at_utc timestamp with time zone,
                access_count integer NOT NULL,
                is_deleted boolean NOT NULL,
                is_active boolean NOT NULL,
                deleted_at timestamp with time zone,
                deleted_by uuid,
                notes character varying(500),
                created_at timestamp with time zone NOT NULL,
                created_by uuid,
                modified_at timestamp with time zone,
                modified_by uuid,
                CONSTRAINT ""PK_guest_reservation_accesses"" PRIMARY KEY (id)
            );",
            @"CREATE UNIQUE INDEX IF NOT EXISTS ""IX_guest_reservation_accesses_token_hash"" ON guest_reservation_accesses (token_hash);",
            @"CREATE INDEX IF NOT EXISTS ""IX_guest_reservation_accesses_expires_at_utc_is_revoked"" ON guest_reservation_accesses (expires_at_utc, is_revoked);",
            @"CREATE INDEX IF NOT EXISTS ""IX_guest_reservation_accesses_reservation_id"" ON guest_reservation_accesses (reservation_id);",
            @"CREATE INDEX IF NOT EXISTS ""IX_guest_reservation_accesses_tenant_id"" ON guest_reservation_accesses (tenant_id);",
            @"CREATE INDEX IF NOT EXISTS ""IX_guest_reservation_accesses_tenant_id_reservation_id"" ON guest_reservation_accesses (tenant_id, reservation_id);"
        };

        foreach (var sql in ddlCommands)
        {
            await using var cmd = new NpgsqlCommand(sql, conn);
            await cmd.ExecuteNonQueryAsync();
        }

        // Step 2: Verify columns on venue_profiles
        await using (var checkCmd = new NpgsqlCommand(
            "SELECT column_name, data_type, column_default FROM information_schema.columns WHERE table_name = 'venue_profiles' AND column_name IN ('enable_guest_experience', 'expose_cancellation_to_guests');", conn))
        await using (var reader = await checkCmd.ExecuteReaderAsync())
        {
            var foundColumns = new List<string>();
            while (await reader.ReadAsync())
            {
                var colName = reader.GetString(0);
                var colDefault = reader.GetString(2);
                foundColumns.Add(colName);
                colDefault.ToLowerInvariant().Should().Contain("false", "Operational default must be false in DB");
            }
            foundColumns.Should().Contain("enable_guest_experience");
            foundColumns.Should().Contain("expose_cancellation_to_guests");
        }

        // Step 3: Verify columns on booking_status_histories
        await using (var checkCmd = new NpgsqlCommand(
            "SELECT column_name, data_type FROM information_schema.columns WHERE table_name = 'booking_status_histories' AND column_name IN ('actor_type', 'guest_access_id');", conn))
        await using (var reader = await checkCmd.ExecuteReaderAsync())
        {
            var foundColumns = new List<string>();
            while (await reader.ReadAsync())
            {
                foundColumns.Add(reader.GetString(0));
            }
            foundColumns.Should().Contain("actor_type");
            foundColumns.Should().Contain("guest_access_id");
        }

        // Step 4: Verify guest_reservation_accesses Read / Write and unique TokenHash constraint
        var testAccessId = Guid.NewGuid();
        var testTenantId = Guid.NewGuid();
        var testReservationId = Guid.NewGuid();
        var testTokenHash = "LIVE_TEST_HASH_" + Guid.NewGuid().ToString("N")[..32];

        try
        {
            // Insert
            await using (var insertCmd = new NpgsqlCommand(
                @"INSERT INTO guest_reservation_accesses (
                    id, tenant_id, reservation_id, token_hash, expires_at_utc, is_revoked,
                    allowed_actions, access_count, is_deleted, is_active, created_at
                ) VALUES (
                    @id, @tenantId, @resId, @tokenHash, @expires, false, 'View,Cancel', 0, false, true, NOW()
                );", conn))
            {
                insertCmd.Parameters.AddWithValue("id", testAccessId);
                insertCmd.Parameters.AddWithValue("tenantId", testTenantId);
                insertCmd.Parameters.AddWithValue("resId", testReservationId);
                insertCmd.Parameters.AddWithValue("tokenHash", testTokenHash);
                insertCmd.Parameters.AddWithValue("expires", DateTime.UtcNow.AddDays(7));
                var rows = await insertCmd.ExecuteNonQueryAsync();
                rows.Should().Be(1);
            }

            // Read
            await using (var readCmd = new NpgsqlCommand(
                "SELECT token_hash, allowed_actions, is_revoked FROM guest_reservation_accesses WHERE id = @id;", conn))
            {
                readCmd.Parameters.AddWithValue("id", testAccessId);
                await using var reader = await readCmd.ExecuteReaderAsync();
                (await reader.ReadAsync()).Should().BeTrue();
                reader.GetString(0).Should().Be(testTokenHash);
                reader.GetString(1).Should().Be("View,Cancel");
                reader.GetBoolean(2).Should().BeFalse();
            }

            // Verify unique token_hash constraint triggers error on duplicate
            var duplicateCaught = false;
            try
            {
                await using var dupCmd = new NpgsqlCommand(
                    @"INSERT INTO guest_reservation_accesses (
                        id, tenant_id, reservation_id, token_hash, expires_at_utc, is_revoked,
                        allowed_actions, access_count, is_deleted, is_active, created_at
                    ) VALUES (
                        @id, @tenantId, @resId, @tokenHash, @expires, false, 'View,Cancel', 0, false, true, NOW()
                    );", conn);
                dupCmd.Parameters.AddWithValue("id", Guid.NewGuid());
                dupCmd.Parameters.AddWithValue("tenantId", testTenantId);
                dupCmd.Parameters.AddWithValue("resId", testReservationId);
                dupCmd.Parameters.AddWithValue("tokenHash", testTokenHash);
                dupCmd.Parameters.AddWithValue("expires", DateTime.UtcNow.AddDays(7));
                await dupCmd.ExecuteNonQueryAsync();
            }
            catch (PostgresException ex) when (ex.SqlState == "23505") // 23505: unique_violation
            {
                duplicateCaught = true;
            }

            duplicateCaught.Should().BeTrue("Unique constraint on TokenHash must reject duplicate hashes");
        }
        finally
        {
            // Clean up test record
            await using var cleanupCmd = new NpgsqlCommand(
                "DELETE FROM guest_reservation_accesses WHERE id = @id;", conn);
            cleanupCmd.Parameters.AddWithValue("id", testAccessId);
            await cleanupCmd.ExecuteNonQueryAsync();
        }
    }
}
