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

        // Safety fence: Never read the primary application connection string (Database:ConnectionString)
        // Live integration tests must only execute against an explicitly designated test database
        _connectionString =
            Environment.GetEnvironmentVariable("SCRIPE_TEST_DATABASE_CONNECTION_STRING")
            ?? config.GetSection("Database:TestConnectionString").Value
            ?? string.Empty;
    }

    private static bool IsProhibitedHost(string connectionString)
    {
        if (string.IsNullOrWhiteSpace(connectionString))
            return false;
        var lower = connectionString.ToLowerInvariant();
        return lower.Contains("supabase.com")
            || lower.Contains("supabase.co")
            || lower.Contains("amazonaws.com")
            || lower.Contains("azure.com")
            || lower.Contains("database.windows.net")
            || lower.Contains("neon.tech")
            || lower.Contains("render.com")
            || lower.Contains("railway.app")
            || lower.Contains("cloud.google.com")
            || lower.Contains("scripe.org")
            || lower.Contains("scripe.pro")
            || lower.Contains("scripe.io");
    }

    [Fact]
    public async Task LiveDatabase_PostgreSql_VerifyLayer1SchemaAndPersistence()
    {
        var runLive = string.Equals(
            Environment.GetEnvironmentVariable("SCRIPE_RUN_LIVE_TESTS"),
            "true",
            StringComparison.OrdinalIgnoreCase
        );
        if (!runLive || string.IsNullOrWhiteSpace(_connectionString))
        {
            // Verification test requires SCRIPE_RUN_LIVE_TESTS=true and an explicitly configured test database connection string
            return;
        }

        if (IsProhibitedHost(_connectionString))
        {
            throw new InvalidOperationException(
                "Safety violation: Live integration tests are forbidden from executing against shared cloud pooler or production databases."
            );
        }

        await using var conn = new NpgsqlConnection(_connectionString);
        await conn.OpenAsync();

        // Step 2: Verify columns on venue_profiles

        // Step 2: Verify columns on venue_profiles
        await using (
            var checkCmd = new NpgsqlCommand(
                "SELECT column_name, data_type, column_default FROM information_schema.columns WHERE table_name = 'venue_profiles' AND column_name IN ('enable_guest_experience', 'expose_cancellation_to_guests');",
                conn
            )
        )
        await using (var reader = await checkCmd.ExecuteReaderAsync())
        {
            var foundColumns = new List<string>();
            while (await reader.ReadAsync())
            {
                var colName = reader.GetString(0);
                var colDefault = reader.GetString(2);
                foundColumns.Add(colName);
                colDefault
                    .ToLowerInvariant()
                    .Should()
                    .Contain("false", "Operational default must be false in DB");
            }
            foundColumns.Should().Contain("enable_guest_experience");
            foundColumns.Should().Contain("expose_cancellation_to_guests");
        }

        // Step 3: Verify columns on booking_status_histories
        await using (
            var checkCmd = new NpgsqlCommand(
                "SELECT column_name, data_type FROM information_schema.columns WHERE table_name = 'booking_status_histories' AND column_name IN ('actor_type', 'guest_access_id');",
                conn
            )
        )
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
            await using (
                var insertCmd = new NpgsqlCommand(
                    @"INSERT INTO guest_reservation_accesses (
                    id, tenant_id, reservation_id, token_hash, expires_at_utc, is_revoked,
                    allowed_actions, access_count, is_deleted, is_active, created_at
                ) VALUES (
                    @id, @tenantId, @resId, @tokenHash, @expires, false, 'View,Cancel', 0, false, true, NOW()
                );",
                    conn
                )
            )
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
            await using (
                var readCmd = new NpgsqlCommand(
                    "SELECT token_hash, allowed_actions, is_revoked FROM guest_reservation_accesses WHERE id = @id;",
                    conn
                )
            )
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
                    );",
                    conn
                );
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

            duplicateCaught
                .Should()
                .BeTrue("Unique constraint on TokenHash must reject duplicate hashes");
        }
        finally
        {
            // Clean up test record
            await using var cleanupCmd = new NpgsqlCommand(
                "DELETE FROM guest_reservation_accesses WHERE id = @id;",
                conn
            );
            cleanupCmd.Parameters.AddWithValue("id", testAccessId);
            await cleanupCmd.ExecuteNonQueryAsync();
        }
    }
}
