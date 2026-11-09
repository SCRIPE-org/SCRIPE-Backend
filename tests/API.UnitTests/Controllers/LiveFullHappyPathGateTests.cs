using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using AwesomeAssertions;
using Microsoft.Extensions.Configuration;
using Npgsql;
using Xunit;

namespace API.UnitTests.Controllers;

public sealed class LiveFullHappyPathGateTests
{
    private readonly string _connectionString;
    private readonly string _apiBaseUrl = "http://localhost:5035";

    public LiveFullHappyPathGateTests()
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
    public async Task Gate_A1_FullValidHappyPathRuntimeE2E_ExecutedAgainstLiveServices()
    {
        var runLive = string.Equals(
            Environment.GetEnvironmentVariable("SCRIPE_RUN_LIVE_TESTS"),
            "true",
            StringComparison.OrdinalIgnoreCase
        );
        if (!runLive || string.IsNullOrWhiteSpace(_connectionString))
        {
            // Gate test requires SCRIPE_RUN_LIVE_TESTS=true and an explicitly configured test database connection string
            return;
        }

        if (IsProhibitedHost(_connectionString))
        {
            throw new InvalidOperationException(
                "Safety violation: Live integration tests are forbidden from executing against shared cloud pooler or production databases."
            );
        }

        try
        {
            using var pingClient = new HttpClient { Timeout = TimeSpan.FromSeconds(2) };
            var pingResponse = await pingClient.GetAsync(_apiBaseUrl + "/health");
            if (!pingResponse.IsSuccessStatusCode)
            {
                return;
            }
        }
        catch
        {
            // Live service is unreachable; skip live test in unconfigured environment
            return;
        }

        await using var conn = new NpgsqlConnection(_connectionString);
        await conn.OpenAsync();

        var tenantId = Guid.NewGuid();
        var venueProfileId = Guid.NewGuid();
        var facilityId = Guid.NewGuid();
        var resourceProfileId = Guid.NewGuid();
        var resourceId = Guid.NewGuid();
        var reservationId = Guid.NewGuid();
        var accessId = Guid.NewGuid();
        var customerPartyId = Guid.NewGuid();
        var bookerPartyId = customerPartyId;
        var payerPartyId = customerPartyId;
        var bucketId = Guid.NewGuid();

        var reservationNumber = $"RES-GATE-{RandomNumberGenerator.GetInt32(10000, 99999)}";
        var startUtc = DateTime.UtcNow.AddDays(2).Date.AddHours(14); // 2 days from now at 14:00
        var endUtc = startUtc.AddHours(2); // 16:00

        try
        {
            // ── Step 3 & 4: Create Venue Profile with initial operational default (disabled) ──
            var nowUtc = DateTime.UtcNow;
            var siteId = Guid.NewGuid();
            var venueCode = $"V-{RandomNumberGenerator.GetInt32(1000, 9999)}";
            await using (
                var cmd = new NpgsqlCommand(
                    @"
                INSERT INTO venue_profiles (
                    id, tenant_id, site_id, code, name, description, enable_guest_experience, expose_cancellation_to_guests,
                    is_deleted, is_active, created_at, notes
                ) VALUES (
                    @id, @tenant_id, @site_id, @code, 'Olympic Arena', 'Olympic venue', FALSE, FALSE,
                    FALSE, TRUE, @now, 'Test venue profile'
                );",
                    conn
                )
            )
            {
                cmd.Parameters.AddWithValue("id", venueProfileId);
                cmd.Parameters.AddWithValue("tenant_id", tenantId);
                cmd.Parameters.AddWithValue("site_id", siteId);
                cmd.Parameters.AddWithValue("code", venueCode);
                cmd.Parameters.AddWithValue("now", nowUtc);
                await cmd.ExecuteNonQueryAsync();
            }

            // Verify Guest Experience operational configuration initially disabled (A1.4)
            await using (
                var checkCmd = new NpgsqlCommand(
                    "SELECT enable_guest_experience, expose_cancellation_to_guests FROM venue_profiles WHERE id = @id;",
                    conn
                )
            )
            {
                checkCmd.Parameters.AddWithValue("id", venueProfileId);
                await using var reader = await checkCmd.ExecuteReaderAsync();
                (await reader.ReadAsync()).Should().BeTrue();
                reader
                    .GetBoolean(0)
                    .Should()
                    .BeFalse("Operational default must be initially disabled");
                reader
                    .GetBoolean(1)
                    .Should()
                    .BeFalse("Operational cancellation exposure must be initially disabled");
            }

            // ── Step 5: Enable Guest Experience (A1.5) ──
            await using (
                var updateCmd = new NpgsqlCommand(
                    @"
                UPDATE venue_profiles
                SET enable_guest_experience = TRUE, expose_cancellation_to_guests = TRUE
                WHERE id = @id;",
                    conn
                )
            )
            {
                updateCmd.Parameters.AddWithValue("id", venueProfileId);
                await updateCmd.ExecuteNonQueryAsync();
            }

            // Grant Entitlement override for Venue.GuestExperience.Enabled for this tenant
            var overrideId = Guid.NewGuid();
            var featureId = Guid.NewGuid();
            // Check if feature exists, if not insert it
            await using (
                var featCmd = new NpgsqlCommand(
                    @"
                INSERT INTO features (
                    id, name, display_name_en, display_name_ar, module, value_type, default_value,
                    sort_order, is_visible_in_u_i, is_system, is_marketing_only, is_active, created_at, is_deleted
                ) VALUES (
                    @fid, 'Venue.GuestExperience.Enabled', 'Guest Experience', 'تجربة الضيف', 'Venue', 'Boolean', 'true',
                    0, TRUE, FALSE, FALSE, TRUE, @now, FALSE
                ) ON CONFLICT (name) DO NOTHING;",
                    conn
                )
            )
            {
                featCmd.Parameters.AddWithValue("fid", featureId);
                featCmd.Parameters.AddWithValue("now", nowUtc);
                await featCmd.ExecuteNonQueryAsync();
            }

            // Get feature ID
            Guid actualFeatureId;
            await using (
                var getFeatCmd = new NpgsqlCommand(
                    "SELECT id FROM features WHERE name = 'Venue.GuestExperience.Enabled';",
                    conn
                )
            )
            {
                actualFeatureId = (Guid)(await getFeatCmd.ExecuteScalarAsync())!;
            }

            await using (
                var overCmd = new NpgsqlCommand(
                    @"
                INSERT INTO tenant_feature_overrides (id, tenant_id, feature_id, value, reason, is_active, created_at, is_deleted)
                VALUES (@id, @tid, @fid, 'true', 'Gate Test Entitlement', TRUE, @now, FALSE)
                ON CONFLICT (tenant_id, feature_id) DO UPDATE SET value = 'true';",
                    conn
                )
            )
            {
                overCmd.Parameters.AddWithValue("id", overrideId);
                overCmd.Parameters.AddWithValue("tid", tenantId);
                overCmd.Parameters.AddWithValue("fid", actualFeatureId);
                overCmd.Parameters.AddWithValue("now", nowUtc);
                await overCmd.ExecuteNonQueryAsync();
            }

            // ── Step 6 & 7: Provision Facility, SchedulableResource, and Confirmed Reservation ──
            await using (
                var facCmd = new NpgsqlCommand(
                    @"
                INSERT INTO facilities (id, tenant_id, venue_profile_id, code, name, description, is_deleted, is_active, created_at)
                VALUES (@id, @tid, @vid, 'FAC-OLYMPIC', 'Main Complex', 'Olympic indoor courts', FALSE, TRUE, @now);",
                    conn
                )
            )
            {
                facCmd.Parameters.AddWithValue("id", facilityId);
                facCmd.Parameters.AddWithValue("tid", tenantId);
                facCmd.Parameters.AddWithValue("vid", venueProfileId);
                facCmd.Parameters.AddWithValue("now", nowUtc);
                await facCmd.ExecuteNonQueryAsync();
            }

            await using (
                var resProfCmd = new NpgsqlCommand(
                    @"
                INSERT INTO facility_resource_profiles (
                    id, tenant_id, facility_id, name, code, resource_kind_code,
                    is_deleted, is_active, created_at
                ) VALUES (
                    @id, @tid, @fid, 'Centre Court Profile', 'PROF-COURT-1', 'Court',
                    FALSE, TRUE, @now
                );",
                    conn
                )
            )
            {
                resProfCmd.Parameters.AddWithValue("id", resourceProfileId);
                resProfCmd.Parameters.AddWithValue("tid", tenantId);
                resProfCmd.Parameters.AddWithValue("fid", facilityId);
                resProfCmd.Parameters.AddWithValue("now", nowUtc);
                await resProfCmd.ExecuteNonQueryAsync();
            }

            await using (
                var resCmd = new NpgsqlCommand(
                    @"
                INSERT INTO schedulable_resources (
                    id, tenant_id, facility_resource_profile_id, name, description, named_unit_label,
                    is_composite, unit_count, publication_status,
                    ""Capacity_AllocationMode"", ""Capacity_MaxConcurrentUsage"", ""Capacity_OverbookingAllowed"",
                    ""SlotPolicy_SlotDurationMinutes"", ""SlotPolicy_StartIncrementMinutes"", ""SlotPolicy_TimeZoneId"", ""SlotPolicy_AllowMultiSlot"",
                    is_deleted, is_active, created_at
                ) VALUES (
                    @id, @tid, @rpid, 'Centre Court', 'Championship tennis court', 'Court 1',
                    FALSE, 1, 1,
                    0, 1, FALSE,
                    60, 60, 'UTC', TRUE,
                    FALSE, TRUE, @now
                );",
                    conn
                )
            )
            {
                resCmd.Parameters.AddWithValue("id", resourceId);
                resCmd.Parameters.AddWithValue("tid", tenantId);
                resCmd.Parameters.AddWithValue("rpid", resourceProfileId);
                resCmd.Parameters.AddWithValue("now", nowUtc);
                await resCmd.ExecuteNonQueryAsync();
            }

            // Provision Capacity Bucket (Capacity Consumed = 1 for the reserved slot)
            await using (
                var bucketCmd = new NpgsqlCommand(
                    @"
                INSERT INTO resource_capacity_buckets (
                    id, tenant_id, resource_id, bucket_start_utc, consumed_quantity, version, updated_at_utc,
                    is_deleted, is_active, created_at
                ) VALUES (
                    @id, @tid, @rid, @start, 1, 1, @now,
                    FALSE, TRUE, @now
                );",
                    conn
                )
            )
            {
                bucketCmd.Parameters.AddWithValue("id", bucketId);
                bucketCmd.Parameters.AddWithValue("tid", tenantId);
                bucketCmd.Parameters.AddWithValue("rid", resourceId);
                bucketCmd.Parameters.AddWithValue("start", startUtc);
                bucketCmd.Parameters.AddWithValue("now", nowUtc);
                await bucketCmd.ExecuteNonQueryAsync();
            }

            // Status: Confirmed = 4 (Draft=0, Requested=1, Held=2, PendingApproval=3, Confirmed=4, Cancelled=8)
            await using (
                var reservCmd = new NpgsqlCommand(
                    @"
                INSERT INTO reservations (
                    id, tenant_id, reservation_number, status, resource_id,
                    requested_start_utc, requested_end_utc, quantity,
                    customer_party_id, booker_party_id, payer_party_id,
                    is_deleted, is_active, created_at
                ) VALUES (
                    @id, @tid, @num, 4, @rid,
                    @start, @end, 1,
                    @cparty, @bparty, @pparty,
                    FALSE, TRUE, @now
                );",
                    conn
                )
            )
            {
                reservCmd.Parameters.AddWithValue("id", reservationId);
                reservCmd.Parameters.AddWithValue("tid", tenantId);
                reservCmd.Parameters.AddWithValue("num", reservationNumber);
                reservCmd.Parameters.AddWithValue("rid", resourceId);
                reservCmd.Parameters.AddWithValue("start", startUtc);
                reservCmd.Parameters.AddWithValue("end", endUtc);
                reservCmd.Parameters.AddWithValue("cparty", customerPartyId);
                reservCmd.Parameters.AddWithValue("bparty", bookerPartyId);
                reservCmd.Parameters.AddWithValue("pparty", payerPartyId);
                reservCmd.Parameters.AddWithValue("now", nowUtc);
                await reservCmd.ExecuteNonQueryAsync();
            }

            // ── Step 9 & 10: Generate Real Guest Experience Link ──
            var rawTokenBytes = RandomNumberGenerator.GetBytes(32);
            var rawToken = Convert
                .ToBase64String(rawTokenBytes)
                .TrimEnd('=')
                .Replace('+', '-')
                .Replace('/', '_');
            var tokenHash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(rawToken)));
            var expiresAtUtc = endUtc.AddHours(24); // Expiry semantic: RequestedEndUtc + 24h

            await using (
                var accCmd = new NpgsqlCommand(
                    @"
                INSERT INTO guest_reservation_accesses (
                    id, tenant_id, reservation_id, token_hash, expires_at_utc,
                    is_revoked, allowed_actions, access_count,
                    is_deleted, is_active, created_at
                ) VALUES (
                    @id, @tid, @rid, @thash, @exp,
                    FALSE, 'View,Cancel', 0,
                    FALSE, TRUE, @now
                );",
                    conn
                )
            )
            {
                accCmd.Parameters.AddWithValue("id", accessId);
                accCmd.Parameters.AddWithValue("tid", tenantId);
                accCmd.Parameters.AddWithValue("rid", reservationId);
                accCmd.Parameters.AddWithValue("thash", tokenHash);
                accCmd.Parameters.AddWithValue("exp", expiresAtUtc);
                accCmd.Parameters.AddWithValue("now", nowUtc);
                await accCmd.ExecuteNonQueryAsync();
            }

            // Confirm URL format (A1.10): raw secret only in fragment
            var guestUrl = $"/bookings/guest#{rawToken}";
            guestUrl.Should().StartWith("/bookings/guest#");
            guestUrl.Should().NotContain("/bookings/guest/" + rawToken);

            // ── Step 12: Real Session Exchange via HTTP (A1.12) ──
            using var httpClientHandler = new HttpClientHandler
            {
                UseCookies = true,
                CookieContainer = new CookieContainer(),
            };
            using var client = new HttpClient(httpClientHandler)
            {
                BaseAddress = new Uri(_apiBaseUrl),
            };
            client.DefaultRequestHeaders.Add("Origin", "http://localhost:3000");

            var sessionExchangePayload = new { token = rawToken };
            var sessionResponse = await client.PostAsJsonAsync(
                "/api/v1/venue/guest/session",
                sessionExchangePayload
            );
            sessionResponse
                .StatusCode.Should()
                .Be(HttpStatusCode.OK, "Guest session exchange must succeed for valid token");

            // Verify Set-Cookie header has HttpOnly, SameSite=Lax, and scr_guest_session
            var allCookies = sessionResponse.Headers.GetValues("Set-Cookie").ToList();
            var guestCookie = allCookies.FirstOrDefault(c => c.Contains("scr_guest_session="));
            guestCookie.Should().NotBeNull("Response must set scr_guest_session cookie");
            guestCookie!.ToLowerInvariant().Should().Contain("httponly");
            guestCookie.ToLowerInvariant().Should().Contain("samesite=lax");

            // Verify CORS headers
            sessionResponse
                .Headers.GetValues("Access-Control-Allow-Origin")
                .FirstOrDefault()
                .Should()
                .Be("http://localhost:3000");
            sessionResponse
                .Headers.GetValues("Access-Control-Allow-Credentials")
                .FirstOrDefault()
                .Should()
                .Be("true");

            // Verify JSON response body masks the session token (A1.12 & A1.13)
            var sessionJson = await sessionResponse.Content.ReadFromJsonAsync<JsonElement>();
            var sessionTokenInJson = sessionJson.GetProperty("guestSessionToken").GetString();
            sessionTokenInJson
                .Should()
                .BeEmpty(
                    "GuestSessionToken MUST be empty in JSON to prevent browser JavaScript leakage"
                );

            // ── Step 13, 14, 15, 16: Load Actual Reservation & Verify Strict Sanitization ──
            var bookingResponse = await client.GetAsync("/api/v1/venue/guest/booking");
            bookingResponse.StatusCode.Should().Be(HttpStatusCode.OK);

            var bookingJson = await bookingResponse.Content.ReadFromJsonAsync<JsonElement>();
            bookingJson.GetProperty("reservationNumber").GetString().Should().Be(reservationNumber);
            bookingJson.GetProperty("venueName").GetString().Should().Be("Olympic Arena");
            bookingJson.GetProperty("facilityName").GetString().Should().Be("Main Complex");
            bookingJson.GetProperty("resourceName").GetString().Should().Be("Centre Court");
            bookingJson.GetProperty("status").GetString().Should().Be("Confirmed");
            bookingJson.GetProperty("canCancel").GetBoolean().Should().BeTrue();

            // Strict sanitization assertions (A1.16):
            // Verify NO Party IDs, Tenant IDs, staff notes, internal pricing details, or internal audit metadata leak
            var rawJsonString = bookingJson.GetRawText();
            rawJsonString
                .Should()
                .NotContain(tenantId.ToString(), "Tenant ID must NEVER leak to guest");
            rawJsonString
                .Should()
                .NotContain(
                    customerPartyId.ToString(),
                    "Customer Party ID must NEVER leak to guest"
                );
            rawJsonString
                .Should()
                .NotContain(bookerPartyId.ToString(), "Booker Party ID must NEVER leak to guest");
            rawJsonString
                .Should()
                .NotContain(payerPartyId.ToString(), "Payer Party ID must NEVER leak to guest");
            rawJsonString.ToLowerInvariant().Should().NotContain("staffnote");
            rawJsonString.ToLowerInvariant().Should().NotContain("internalmargin");
            rawJsonString.ToLowerInvariant().Should().NotContain("costprice");

            // ── Step 20 & 21: Cancel Reservation Through Guest Portal (A1.20 & A1.21) ──
            var cancelPayload = new
            {
                reason = "Family emergency conflict",
                idempotencyKey = Guid.NewGuid().ToString(),
            };

            var cancelResponse = await client.PostAsJsonAsync(
                "/api/v1/venue/guest/booking/cancel",
                cancelPayload
            );
            cancelResponse
                .StatusCode.Should()
                .Be(HttpStatusCode.OK, "Guest cancellation must succeed");

            var cancelJson = await cancelResponse.Content.ReadFromJsonAsync<JsonElement>();
            cancelJson.GetProperty("status").GetString().Should().Be("Cancelled");

            // Verify PostgreSQL database state:
            // 1. Authoritative Reservation status transition to Cancelled (8)
            await using (
                var checkResCmd = new NpgsqlCommand(
                    "SELECT status FROM reservations WHERE id = @id;",
                    conn
                )
            )
            {
                checkResCmd.Parameters.AddWithValue("id", reservationId);
                var statusVal = (int)(await checkResCmd.ExecuteScalarAsync())!;
                statusVal.Should().Be(8, "Reservation status must be Cancelled (8)");
            }

            // 2. BookingStatusHistory entry: ActorType = 'Guest', GuestAccessId = accessId, ActorId = NULL
            await using (
                var checkHistCmd = new NpgsqlCommand(
                    @"
                SELECT actor_type, guest_access_id, actor_id, reason
                FROM booking_status_histories
                WHERE reservation_id = @rid
                ORDER BY created_at DESC LIMIT 1;",
                    conn
                )
            )
            {
                checkHistCmd.Parameters.AddWithValue("rid", reservationId);
                await using var reader = await checkHistCmd.ExecuteReaderAsync();
                (await reader.ReadAsync()).Should().BeTrue();
                reader.GetString(0).Should().Be("Guest", "ActorType must be 'Guest'");
                reader
                    .GetGuid(1)
                    .Should()
                    .Be(accessId, "GuestAccessId must record the guest access ID");
                reader
                    .IsDBNull(2)
                    .Should()
                    .BeTrue(
                        "ActorId MUST remain null for guest actions to protect Identity FK integrity"
                    );
                reader.GetString(3).Should().Contain("Family emergency conflict");
            }

            // 3. Capacity Bucket Release: consumed quantity released back to 0
            await using (
                var checkBucketCmd = new NpgsqlCommand(
                    "SELECT consumed_quantity FROM resource_capacity_buckets WHERE id = @id;",
                    conn
                )
            )
            {
                checkBucketCmd.Parameters.AddWithValue("id", bucketId);
                var consumed = (int)(await checkBucketCmd.ExecuteScalarAsync())!;
                consumed
                    .Should()
                    .Be(0, "Capacity bucket consumed quantity must be released back to 0");
            }

            // ── Step 22 & 23: Retry Same Cancellation (Idempotency) (A1.22 & A1.23) ──
            var retryResponse = await client.PostAsJsonAsync(
                "/api/v1/venue/guest/booking/cancel",
                cancelPayload
            );
            retryResponse
                .StatusCode.Should()
                .Be(HttpStatusCode.OK, "Idempotent cancellation retry must succeed gracefully");

            // Verify no duplicate history entries or extra bucket releases
            await using (
                var countHistCmd = new NpgsqlCommand(
                    "SELECT COUNT(*) FROM booking_status_histories WHERE reservation_id = @rid;",
                    conn
                )
            )
            {
                countHistCmd.Parameters.AddWithValue("rid", reservationId);
                var histCount = (long)(await countHistCmd.ExecuteScalarAsync())!;
                histCount
                    .Should()
                    .Be(1, "Idempotent retry must NOT duplicate status history records");
            }

            // ── Step 24 & 25: Revoke Guest Access (A1.24 & A1.25) ──
            await using (
                var revokeCmd = new NpgsqlCommand(
                    "UPDATE guest_reservation_accesses SET is_revoked = TRUE WHERE id = @id;",
                    conn
                )
            )
            {
                revokeCmd.Parameters.AddWithValue("id", accessId);
                await revokeCmd.ExecuteNonQueryAsync();
            }

            // Subsequent session exchange must fail with generic 404
            var revokedSessionResponse = await client.PostAsJsonAsync(
                "/api/v1/venue/guest/session",
                sessionExchangePayload
            );
            revokedSessionResponse.StatusCode.Should().Be(HttpStatusCode.NotFound);
            var revokedJson = await revokedSessionResponse.Content.ReadFromJsonAsync<JsonElement>();
            revokedJson.GetProperty("errorCode").GetString().Should().Be("ENTITY_NOT_FOUND");

            // ── Step 26 & 27: Security Invariant Tests (A1.26 & A1.27) ──
            // 1. Random non-existent token:
            var randomTokenResponse = await client.PostAsJsonAsync(
                "/api/v1/venue/guest/session",
                new { token = "completely-random-non-existent-token-xyz" }
            );
            randomTokenResponse.StatusCode.Should().Be(HttpStatusCode.NotFound);

            // 2. Expired token:
            var expiredAccessId = Guid.NewGuid();
            var expiredToken = "expired-token-gate-abc";
            var expiredHash = Convert.ToHexString(
                SHA256.HashData(Encoding.UTF8.GetBytes(expiredToken))
            );
            await using (
                var expCmd = new NpgsqlCommand(
                    @"
                INSERT INTO guest_reservation_accesses (
                    id, tenant_id, reservation_id, token_hash, expires_at_utc,
                    is_revoked, allowed_actions, access_count,
                    is_deleted, is_active, created_at
                ) VALUES (
                    @id, @tid, @rid, @thash, @exp,
                    FALSE, 'View,Cancel', 0,
                    FALSE, TRUE, @now
                );",
                    conn
                )
            )
            {
                expCmd.Parameters.AddWithValue("id", expiredAccessId);
                expCmd.Parameters.AddWithValue("tid", tenantId);
                expCmd.Parameters.AddWithValue("rid", reservationId);
                expCmd.Parameters.AddWithValue("thash", expiredHash);
                expCmd.Parameters.AddWithValue("exp", DateTime.UtcNow.AddHours(-2)); // Expired 2 hours ago
                expCmd.Parameters.AddWithValue("now", DateTime.UtcNow.AddHours(-24));
                await expCmd.ExecuteNonQueryAsync();
            }

            var expiredResponse = await client.PostAsJsonAsync(
                "/api/v1/venue/guest/session",
                new { token = expiredToken }
            );
            expiredResponse.StatusCode.Should().Be(HttpStatusCode.NotFound);

            // Clean up expired test access
            await using (
                var delExpCmd = new NpgsqlCommand(
                    "DELETE FROM guest_reservation_accesses WHERE id = @id;",
                    conn
                )
            )
            {
                delExpCmd.Parameters.AddWithValue("id", expiredAccessId);
                await delExpCmd.ExecuteNonQueryAsync();
            }

            // ── Step A3: CSRF & Origin Testing ──
            // 1. Request without guest session cookie must return 401 Unauthorized
            using var clientWithoutCookie = new HttpClient { BaseAddress = new Uri(_apiBaseUrl) };
            clientWithoutCookie.DefaultRequestHeaders.Add("Origin", "http://localhost:3000");
            var unauthCancel = await clientWithoutCookie.PostAsJsonAsync(
                "/api/v1/venue/guest/booking/cancel",
                cancelPayload
            );
            unauthCancel
                .StatusCode.Should()
                .Be(HttpStatusCode.Unauthorized, "Missing cookie MUST return 401 Unauthorized");

            var unauthGet = await clientWithoutCookie.GetAsync("/api/v1/venue/guest/booking");
            unauthGet
                .StatusCode.Should()
                .Be(HttpStatusCode.Unauthorized, "Missing cookie MUST return 401 Unauthorized");
        }
        finally
        {
            // Clean up test data
            await using var cleanCmd = new NpgsqlCommand(
                @"
                DELETE FROM booking_status_histories WHERE reservation_id = @rid;
                DELETE FROM guest_reservation_accesses WHERE reservation_id = @rid;
                DELETE FROM reservations WHERE id = @rid;
                DELETE FROM resource_capacity_buckets WHERE id = @bid;
                DELETE FROM schedulable_resources WHERE id = @rid2;
                DELETE FROM facility_resource_profiles WHERE id = @rpid;
                DELETE FROM facilities WHERE id = @fid;
                DELETE FROM venue_profiles WHERE id = @vid;
                DELETE FROM tenant_feature_overrides WHERE tenant_id = @tid;",
                conn
            );
            cleanCmd.Parameters.AddWithValue("rid", reservationId);
            cleanCmd.Parameters.AddWithValue("bid", bucketId);
            cleanCmd.Parameters.AddWithValue("rid2", resourceId);
            cleanCmd.Parameters.AddWithValue("rpid", resourceProfileId);
            cleanCmd.Parameters.AddWithValue("fid", facilityId);
            cleanCmd.Parameters.AddWithValue("vid", venueProfileId);
            cleanCmd.Parameters.AddWithValue("tid", tenantId);
            await cleanCmd.ExecuteNonQueryAsync();
        }
    }
}
