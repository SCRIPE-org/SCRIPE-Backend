using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Text.Encodings.Web;
using Contacts.Application.Abstractions;
using Contacts.Domain.Entities;
using Contacts.Domain.Enums;
using Contacts.Infrastructure.Persistence;
using Core.Application.Abstractions;
using Core.Domain.Entities;
using Core.Infrastructure.Database;
using Identity.Infrastructure.Persistence;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Npgsql;
using Xunit.Abstractions;

namespace API.IntegrationTests.Contacts;

/// <summary>
/// Runs the real Contacts mediator, handlers, repositories, API controllers and PostgreSQL
/// context. The database comes only from the explicit acceptance connection variable and its
/// configured database-name guard (or the explicit loopback development-database opt-in).
/// </summary>
public sealed class ContactsPostgreSqlApiAcceptanceTests
    : IClassFixture<ContactsPostgreSqlApiAcceptanceTests.PostgreSqlContactApiFactory>
{
    private readonly PostgreSqlContactApiFactory _factory;
    private readonly HttpClient _client;
    private readonly IIdEncryptionService _ids;
    private readonly ITestOutputHelper _output;

    public ContactsPostgreSqlApiAcceptanceTests(
        PostgreSqlContactApiFactory factory,
        ITestOutputHelper output
    )
    {
        _factory = factory;
        _output = output;
        _client = factory.CreateClient(
            new WebApplicationFactoryClientOptions { AllowAutoRedirect = false }
        );
        _ids = factory.Services.GetRequiredService<IIdEncryptionService>();
    }

    [ContactPostgreSqlFact]
    public async Task PersonCreate_ReplaysAtomically_ReadsSafeProfile_AndHidesForeignTenant()
    {
        var tenantId = Guid.NewGuid();
        var otherTenantId = Guid.NewGuid();
        const string idempotencyKey = "contact-person-http-postgres-acceptance";
        try
        {
            using var firstRequest = AuthenticatedRequest(
                HttpMethod.Post,
                "/api/v1/Contacts/people",
                tenantId,
                "contacts.create",
                "person-profiles.create"
            );
            firstRequest.Headers.Add("Idempotency-Key", idempotencyKey);
            firstRequest.Content = JsonContent.Create(new { fullName = "أحمد" });
            using var firstResponse = await _client.SendAsync(firstRequest);
            var firstBody = await firstResponse.Content.ReadAsStringAsync();
            Assert.True(firstResponse.StatusCode == HttpStatusCode.Created, firstBody);
            using var firstJson = System.Text.Json.JsonDocument.Parse(firstBody);
            var encryptedContactId = firstJson.RootElement.GetProperty("id").GetString()!;
            var contactId = _ids.TryDecrypt(encryptedContactId);
            Assert.NotNull(contactId);
            Assert.Equal("أحمد", firstJson.RootElement.GetProperty("fullName").GetString());
            Assert.Equal("أحمد", firstJson.RootElement.GetProperty("displayName").GetString());
            Assert.True(
                firstJson.RootElement.GetProperty("givenName").ValueKind
                    == System.Text.Json.JsonValueKind.Null
            );
            Assert.True(
                firstJson.RootElement.GetProperty("familyName").ValueKind
                    == System.Text.Json.JsonValueKind.Null
            );

            using var retryRequest = AuthenticatedRequest(
                HttpMethod.Post,
                "/api/v1/Contacts/people",
                tenantId,
                "contacts.create",
                "person-profiles.create"
            );
            retryRequest.Headers.Add("Idempotency-Key", idempotencyKey);
            retryRequest.Content = JsonContent.Create(new { fullName = "أحمد" });
            using var retryResponse = await _client.SendAsync(retryRequest);
            var retryBody = await retryResponse.Content.ReadAsStringAsync();
            Assert.True(retryResponse.StatusCode == HttpStatusCode.Created, retryBody);
            using var retryJson = System.Text.Json.JsonDocument.Parse(retryBody);
            Assert.Equal(encryptedContactId, retryJson.RootElement.GetProperty("id").GetString());

            using var profileRequest = AuthenticatedRequest(
                HttpMethod.Get,
                $"/api/v1/Contacts/{encryptedContactId}/profile",
                tenantId,
                "contacts.view",
                "person-profiles.view"
            );
            using var profileResponse = await _client.SendAsync(profileRequest);
            var profileBody = await profileResponse.Content.ReadAsStringAsync();
            Assert.True(profileResponse.StatusCode == HttpStatusCode.OK, profileBody);
            using var profileJson = System.Text.Json.JsonDocument.Parse(profileBody);
            Assert.Equal("Person", profileJson.RootElement.GetProperty("type").GetString());
            Assert.Equal("أحمد", profileJson.RootElement.GetProperty("fullName").GetString());
            Assert.Equal("أحمد", profileJson.RootElement.GetProperty("displayName").GetString());

            using var foreignRequest = AuthenticatedRequest(
                HttpMethod.Get,
                $"/api/v1/Contacts/{encryptedContactId}/profile",
                otherTenantId,
                "contacts.view",
                "person-profiles.view"
            );
            using var foreignResponse = await _client.SendAsync(foreignRequest);
            Assert.Equal(HttpStatusCode.NotFound, foreignResponse.StatusCode);

            using var scope = _factory.Services.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<ContactsDbContext>();
            Assert.Equal(
                1,
                await db
                    .Contacts.IgnoreQueryFilters()
                    .CountAsync(contact => contact.TenantId == tenantId && contact.Id == contactId)
            );
            Assert.Equal(
                1,
                await db
                    .PersonProfiles.IgnoreQueryFilters()
                    .CountAsync(person =>
                        person.TenantId == tenantId && person.ContactId == contactId
                    )
            );
            Assert.Equal(
                1,
                await db
                    .PersonProfileCreateReceipts.IgnoreQueryFilters()
                    .CountAsync(receipt => receipt.TenantId == tenantId)
            );
        }
        finally
        {
            await _factory.DeleteTenantDataAsync(tenantId);
        }
    }

    [ContactPostgreSqlFact]
    public async Task PersonUpdate_UsesProfileRowVersion_AndRejectsConcurrentOrStaleWrites()
    {
        var tenantId = Guid.NewGuid();
        try
        {
            using var createRequest = AuthenticatedRequest(
                HttpMethod.Post,
                "/api/v1/Contacts/people",
                tenantId,
                "contacts.create",
                "person-profiles.create"
            );
            createRequest.Content = JsonContent.Create(new { fullName = "Concurrency Test" });
            using var createResponse = await _client.SendAsync(createRequest);
            var createBody = await createResponse.Content.ReadAsStringAsync();
            Assert.True(createResponse.StatusCode == HttpStatusCode.Created, createBody);
            using var createJson = System.Text.Json.JsonDocument.Parse(createBody);
            var encryptedContactId = createJson.RootElement.GetProperty("id").GetString()!;

            using var profileRequest = AuthenticatedRequest(
                HttpMethod.Get,
                $"/api/v1/Contacts/{encryptedContactId}/profile",
                tenantId,
                "contacts.view",
                "person-profiles.view"
            );
            using var profileResponse = await _client.SendAsync(profileRequest);
            var profileBody = await profileResponse.Content.ReadAsStringAsync();
            Assert.True(profileResponse.StatusCode == HttpStatusCode.OK, profileBody);
            using var profileJson = System.Text.Json.JsonDocument.Parse(profileBody);
            var originalVersion = profileJson
                .RootElement.GetProperty("rowVersion")
                .GetBytesFromBase64();
            Assert.Equal(16, originalVersion.Length);

            using var missingVersion = AuthenticatedRequest(
                HttpMethod.Put,
                $"/api/v1/Contacts/people/{encryptedContactId}",
                tenantId,
                "contacts.update",
                "person-profiles.update"
            );
            missingVersion.Content = JsonContent.Create(new { fullName = "No concurrency token" });
            using var missingVersionResponse = await _client.SendAsync(missingVersion);
            Assert.Equal(HttpStatusCode.UnprocessableEntity, missingVersionResponse.StatusCode);

            using var malformedVersion = AuthenticatedRequest(
                HttpMethod.Put,
                $"/api/v1/Contacts/people/{encryptedContactId}",
                tenantId,
                "contacts.update",
                "person-profiles.update"
            );
            malformedVersion.Content = JsonContent.Create(
                new { fullName = "Malformed concurrency token", rowVersion = new byte[15] }
            );
            using var malformedVersionResponse = await _client.SendAsync(malformedVersion);
            Assert.Equal(HttpStatusCode.UnprocessableEntity, malformedVersionResponse.StatusCode);

            using var firstUpdate = AuthenticatedRequest(
                HttpMethod.Put,
                $"/api/v1/Contacts/people/{encryptedContactId}",
                tenantId,
                "contacts.update",
                "person-profiles.update"
            );
            using var secondUpdate = AuthenticatedRequest(
                HttpMethod.Put,
                $"/api/v1/Contacts/people/{encryptedContactId}",
                tenantId,
                "contacts.update",
                "person-profiles.update"
            );
            firstUpdate.Content = JsonContent.Create(
                new { fullName = "Concurrent A", rowVersion = originalVersion }
            );
            secondUpdate.Content = JsonContent.Create(
                new { fullName = "Concurrent B", rowVersion = originalVersion }
            );

            var concurrentResponses = await Task.WhenAll(
                _client.SendAsync(firstUpdate),
                _client.SendAsync(secondUpdate)
            );
            using var firstResponse = concurrentResponses[0];
            using var secondResponse = concurrentResponses[1];
            var statuses = new[] { firstResponse.StatusCode, secondResponse.StatusCode };
            if (
                statuses.Count(status => status == HttpStatusCode.NoContent) != 1
                || statuses.Count(status => status == HttpStatusCode.Conflict) != 1
            )
            {
                var responseDetails = await Task.WhenAll(
                    concurrentResponses.Select(async response =>
                        $"{(int)response.StatusCode} {response.StatusCode}: {await response.Content.ReadAsStringAsync()}"
                    )
                );
                Assert.Fail(
                    $"Expected one successful update and one concurrency conflict. Responses: {string.Join(" | ", responseDetails)}"
                );
            }
            Assert.Single(statuses, status => status == HttpStatusCode.NoContent);
            Assert.Single(statuses, status => status == HttpStatusCode.Conflict);

            using var staleRequest = AuthenticatedRequest(
                HttpMethod.Put,
                $"/api/v1/Contacts/people/{encryptedContactId}",
                tenantId,
                "contacts.update",
                "person-profiles.update"
            );
            staleRequest.Content = JsonContent.Create(
                new { fullName = "Stale overwrite", rowVersion = originalVersion }
            );
            using var staleResponse = await _client.SendAsync(staleRequest);
            Assert.Equal(HttpStatusCode.Conflict, staleResponse.StatusCode);

            using var rereadRequest = AuthenticatedRequest(
                HttpMethod.Get,
                $"/api/v1/Contacts/{encryptedContactId}/profile",
                tenantId,
                "contacts.view",
                "person-profiles.view"
            );
            using var rereadResponse = await _client.SendAsync(rereadRequest);
            var rereadBody = await rereadResponse.Content.ReadAsStringAsync();
            Assert.True(rereadResponse.StatusCode == HttpStatusCode.OK, rereadBody);
            using var rereadJson = System.Text.Json.JsonDocument.Parse(rereadBody);
            var persistedName = rereadJson.RootElement.GetProperty("fullName").GetString();
            Assert.True(persistedName is "Concurrent A" or "Concurrent B");
            Assert.False(
                originalVersion.SequenceEqual(
                    rereadJson.RootElement.GetProperty("rowVersion").GetBytesFromBase64()
                )
            );
        }
        finally
        {
            await _factory.DeleteTenantDataAsync(tenantId);
        }
    }

    [ContactPostgreSqlFact]
    public async Task PersonCreate_ConcurrentSameKeyRequests_ConvergeOnOneEncryptedContactId()
    {
        var tenantId = Guid.NewGuid();
        const string idempotencyKey = "contact-person-concurrent-same-key-postgres";
        try
        {
            using var firstRequest = AuthenticatedRequest(
                HttpMethod.Post,
                "/api/v1/Contacts/people",
                tenantId,
                "contacts.create",
                "person-profiles.create"
            );
            using var secondRequest = AuthenticatedRequest(
                HttpMethod.Post,
                "/api/v1/Contacts/people",
                tenantId,
                "contacts.create",
                "person-profiles.create"
            );
            firstRequest.Headers.Add("Idempotency-Key", idempotencyKey);
            secondRequest.Headers.Add("Idempotency-Key", idempotencyKey);
            firstRequest.Content = JsonContent.Create(new { fullName = "Concurrent Arabic نور" });
            secondRequest.Content = JsonContent.Create(new { fullName = "Concurrent Arabic نور" });

            var responses = await Task.WhenAll(
                _client.SendAsync(firstRequest),
                _client.SendAsync(secondRequest)
            );
            try
            {
                var bodies = await Task.WhenAll(
                    responses.Select(response => response.Content.ReadAsStringAsync())
                );
                Assert.All(
                    responses.Zip(bodies),
                    pair =>
                        Assert.True(pair.First.StatusCode == HttpStatusCode.Created, pair.Second)
                );
                var ids = bodies
                    .Select(body =>
                    {
                        using var json = System.Text.Json.JsonDocument.Parse(body);
                        return json.RootElement.GetProperty("id").GetString();
                    })
                    .ToArray();
                Assert.NotNull(ids[0]);
                Assert.Equal(ids[0], ids[1]);
                var contactId = _ids.TryDecrypt(ids[0]!);
                Assert.NotNull(contactId);

                using var scope = _factory.Services.CreateScope();
                var db = scope.ServiceProvider.GetRequiredService<ContactsDbContext>();
                Assert.Equal(
                    1,
                    await db
                        .Contacts.IgnoreQueryFilters()
                        .CountAsync(contact => contact.TenantId == tenantId && contact.Id == contactId)
                );
                Assert.Equal(
                    1,
                    await db
                        .PersonProfiles.IgnoreQueryFilters()
                        .CountAsync(person =>
                            person.TenantId == tenantId && person.ContactId == contactId
                        )
                );
                Assert.Equal(
                    1,
                    await db
                        .PersonProfileCreateReceipts.IgnoreQueryFilters()
                        .CountAsync(receipt => receipt.TenantId == tenantId)
                );
                Assert.Equal(
                    1,
                    await db
                        .ContactTenantUsages.IgnoreQueryFilters()
                        .Where(usage => usage.TenantId == tenantId)
                        .Select(usage => usage.Used)
                        .SingleAsync()
                );
            }
            finally
            {
                foreach (var response in responses)
                {
                    response.Dispose();
                }
            }
        }
        finally
        {
            await _factory.DeleteTenantDataAsync(tenantId);
        }
    }

    [ContactPostgreSqlFact]
    public async Task PersonCreate_ConcurrentDistinctRequests_CannotConsumeTenantLastQuotaSlotTwice()
    {
        var tenantId = Guid.NewGuid();
        try
        {
            using var firstRequest = AuthenticatedRequest(
                HttpMethod.Post,
                "/api/v1/Contacts/people",
                tenantId,
                "contacts.create",
                "person-profiles.create"
            );
            using var secondRequest = AuthenticatedRequest(
                HttpMethod.Post,
                "/api/v1/Contacts/people",
                tenantId,
                "contacts.create",
                "person-profiles.create"
            );
            firstRequest.Headers.Add("Idempotency-Key", "contact-person-quota-race-first");
            secondRequest.Headers.Add("Idempotency-Key", "contact-person-quota-race-second");
            firstRequest.Headers.Add("X-Test-Contact-Max", "1");
            secondRequest.Headers.Add("X-Test-Contact-Max", "1");
            firstRequest.Content = JsonContent.Create(new { fullName = "Quota race first" });
            secondRequest.Content = JsonContent.Create(new { fullName = "Quota race second" });

            var responses = await Task.WhenAll(
                _client.SendAsync(firstRequest),
                _client.SendAsync(secondRequest)
            );
            try
            {
                var bodies = await Task.WhenAll(
                    responses.Select(response => response.Content.ReadAsStringAsync())
                );
                Assert.Single(responses, response => response.StatusCode == HttpStatusCode.Created);
                var quotaResponse = Assert.Single(
                    responses,
                    response => response.StatusCode == HttpStatusCode.UnprocessableEntity
                );
                var quotaBody = bodies[Array.IndexOf(responses, quotaResponse)];
                using var quotaJson = System.Text.Json.JsonDocument.Parse(quotaBody);
                Assert.Equal(
                    "QUOTA_EXCEEDED",
                    quotaJson.RootElement.GetProperty("errorCode").GetString()
                );

                using var scope = _factory.Services.CreateScope();
                var db = scope.ServiceProvider.GetRequiredService<ContactsDbContext>();
                var contacts = await db
                    .Contacts.IgnoreQueryFilters()
                    .Where(contact => contact.TenantId == tenantId)
                    .ToListAsync();
                Assert.Single(contacts);
                Assert.Single(
                    await db
                        .PersonProfiles.IgnoreQueryFilters()
                        .Where(person => person.TenantId == tenantId)
                        .ToListAsync()
                );
                Assert.Single(
                    await db
                        .PersonProfileCreateReceipts.IgnoreQueryFilters()
                        .Where(receipt => receipt.TenantId == tenantId)
                        .ToListAsync()
                );
                Assert.Equal(
                    1,
                    await db
                        .ContactTenantUsages.IgnoreQueryFilters()
                        .Where(usage => usage.TenantId == tenantId)
                        .Select(usage => usage.Used)
                        .SingleAsync()
                );
            }
            finally
            {
                foreach (var response in responses)
                {
                    response.Dispose();
                }
            }
        }
        finally
        {
            await _factory.DeleteTenantDataAsync(tenantId);
        }
    }

    [ContactPostgreSqlFact]
    public async Task PersonCreate_RollsBackContactProfileReceiptAndQuota_WhenProfileInsertFails()
    {
        var tenantId = Guid.NewGuid();
        const string failureMarker = "__contact_person_insert_failure__";
        var triggerName = $"pk_fail_person_insert_{Guid.NewGuid():N}";
        var functionName = $"pk_fail_person_insert_fn_{Guid.NewGuid():N}";
        string? qualifiedTable = null;
        string? qualifiedFunction = null;
        string? quotedTrigger = null;

        try
        {
            using (var scope = _factory.Services.CreateScope())
            {
                var db = scope.ServiceProvider.GetRequiredService<ContactsDbContext>();
                // This PostgreSQL-only acceptance test targets the provider's checked-in
                // snake_case mapping. It deliberately uses a test-only trigger to fail after
                // the Contact root insert has been issued by EF's ordered SaveChanges batch.
                const string schema = "contacts";
                const string table = "person_profiles";
                const string fullNameColumn = "full_name";
                qualifiedTable = $"{QuoteIdentifier(schema)}.{QuoteIdentifier(table)}";
                qualifiedFunction = $"{QuoteIdentifier(schema)}.{QuoteIdentifier(functionName)}";
                quotedTrigger = QuoteIdentifier(triggerName);

                await ExecutePostgreSqlDdlAsync(
                    db,
                    $"CREATE FUNCTION {qualifiedFunction}() RETURNS trigger LANGUAGE plpgsql AS $$ "
                        + $"BEGIN IF NEW.{QuoteIdentifier(fullNameColumn)} = '{failureMarker}' THEN "
                        + "RAISE EXCEPTION 'Injected PersonProfile profile insert failure'; "
                        + "END IF; RETURN NEW; END; $$;"
                );
                await ExecutePostgreSqlDdlAsync(
                    db,
                    $"CREATE TRIGGER {quotedTrigger} BEFORE INSERT ON {qualifiedTable} "
                        + $"FOR EACH ROW EXECUTE FUNCTION {qualifiedFunction}();"
                );
            }

            using var request = AuthenticatedRequest(
                HttpMethod.Post,
                "/api/v1/Contacts/people",
                tenantId,
                "contacts.create",
                "person-profiles.create"
            );
            request.Content = JsonContent.Create(new { fullName = failureMarker });

            var requestFailed = false;
            try
            {
                using var response = await _client.SendAsync(request);
                requestFailed = response.StatusCode == HttpStatusCode.InternalServerError;
            }
            catch (HttpRequestException)
            {
                // TestServer may surface the unhandled provider exception instead of serializing
                // the production 500 response. Either way, the database writes must roll back.
                requestFailed = true;
            }

            Assert.True(
                requestFailed,
                "The injected profile insert failure must fail the create request."
            );

            using (var verificationScope = _factory.Services.CreateScope())
            {
                var db = verificationScope.ServiceProvider.GetRequiredService<ContactsDbContext>();
                Assert.Empty(
                    await db
                        .Contacts.IgnoreQueryFilters()
                        .Where(contact => contact.TenantId == tenantId)
                        .ToListAsync()
                );
                Assert.Empty(
                    await db
                        .PersonProfiles.IgnoreQueryFilters()
                        .Where(person => person.TenantId == tenantId)
                        .ToListAsync()
                );
                Assert.Empty(
                    await db
                        .PersonProfileCreateReceipts.IgnoreQueryFilters()
                        .Where(receipt => receipt.TenantId == tenantId)
                        .ToListAsync()
                );

                var usage = await db
                    .ContactTenantUsages.IgnoreQueryFilters()
                    .SingleOrDefaultAsync(item => item.TenantId == tenantId);
                Assert.NotNull(usage);
                Assert.Equal(0, usage.Used);
            }
        }
        finally
        {
            if (qualifiedTable is not null && quotedTrigger is not null)
            {
                using var cleanupScope = _factory.Services.CreateScope();
                var db = cleanupScope.ServiceProvider.GetRequiredService<ContactsDbContext>();
                await ExecutePostgreSqlDdlAsync(
                    db,
                    $"DROP TRIGGER IF EXISTS {quotedTrigger} ON {qualifiedTable};"
                );
                if (qualifiedFunction is not null)
                {
                    await ExecutePostgreSqlDdlAsync(
                        db,
                        $"DROP FUNCTION IF EXISTS {qualifiedFunction}();"
                    );
                }
            }

            await _factory.DeleteTenantDataAsync(tenantId);
        }
    }

    [ContactPostgreSqlFact]
    public async Task LegacyContactCreate_RemainsCompatible_AndPersistsExactlyOneTypedIdentity()
    {
        var tenantId = Guid.NewGuid();
        const string idempotencyKey = "contact-legacy-http-postgres-acceptance";
        try
        {
            using var firstRequest = AuthenticatedRequest(
                HttpMethod.Post,
                "/api/v1/Contacts",
                tenantId,
                "contacts.create",
                "person-profiles.create"
            );
            firstRequest.Headers.Add("Idempotency-Key", idempotencyKey);
            firstRequest.Content = JsonContent.Create(
                new { type = "Person", displayName = "Legacy one-token name" }
            );

            using var firstResponse = await _client.SendAsync(firstRequest);
            var firstBody = await firstResponse.Content.ReadAsStringAsync();
            Assert.True(firstResponse.StatusCode == HttpStatusCode.Created, firstBody);
            using var firstJson = System.Text.Json.JsonDocument.Parse(firstBody);
            var encryptedContactId = firstJson.RootElement.GetProperty("id").GetString()!;
            var contactId = _ids.TryDecrypt(encryptedContactId);
            Assert.NotNull(contactId);

            using var retryRequest = AuthenticatedRequest(
                HttpMethod.Post,
                "/api/v1/Contacts",
                tenantId,
                "contacts.create",
                "person-profiles.create"
            );
            retryRequest.Headers.Add("Idempotency-Key", idempotencyKey);
            retryRequest.Content = JsonContent.Create(
                new { type = "Person", displayName = "Legacy one-token name" }
            );

            using var retryResponse = await _client.SendAsync(retryRequest);
            var retryBody = await retryResponse.Content.ReadAsStringAsync();
            Assert.True(retryResponse.StatusCode == HttpStatusCode.Created, retryBody);
            using var retryJson = System.Text.Json.JsonDocument.Parse(retryBody);
            Assert.Equal(encryptedContactId, retryJson.RootElement.GetProperty("id").GetString());

            using var conflictRequest = AuthenticatedRequest(
                HttpMethod.Post,
                "/api/v1/Contacts",
                tenantId,
                "contacts.create",
                "person-profiles.create"
            );
            conflictRequest.Headers.Add("Idempotency-Key", idempotencyKey);
            conflictRequest.Content = JsonContent.Create(
                new { type = "Person", displayName = "Different payload" }
            );
            using var conflictResponse = await _client.SendAsync(conflictRequest);
            Assert.Equal(HttpStatusCode.Conflict, conflictResponse.StatusCode);

            using var organizationRequest = AuthenticatedRequest(
                HttpMethod.Post,
                "/api/v1/Contacts",
                tenantId,
                "contacts.create",
                "organization-profiles.create"
            );
            organizationRequest.Headers.Add(
                "Idempotency-Key",
                "contact-legacy-organization-http-postgres-acceptance"
            );
            organizationRequest.Content = JsonContent.Create(
                new { type = "Organization", displayName = "Legacy Northstar Trading" }
            );
            using var organizationResponse = await _client.SendAsync(organizationRequest);
            var organizationBody = await organizationResponse.Content.ReadAsStringAsync();
            Assert.True(
                organizationResponse.StatusCode == HttpStatusCode.Created,
                organizationBody
            );
            using var organizationJson = System.Text.Json.JsonDocument.Parse(organizationBody);
            var encryptedOrganizationId = organizationJson
                .RootElement.GetProperty("id")
                .GetString()!;
            var organizationId = _ids.TryDecrypt(encryptedOrganizationId);
            Assert.NotNull(organizationId);

            using var profileRequest = AuthenticatedRequest(
                HttpMethod.Get,
                $"/api/v1/Contacts/{encryptedContactId}/profile",
                tenantId,
                "contacts.view",
                "person-profiles.view"
            );
            using var profileResponse = await _client.SendAsync(profileRequest);
            var profileBody = await profileResponse.Content.ReadAsStringAsync();
            Assert.True(profileResponse.StatusCode == HttpStatusCode.OK, profileBody);
            using var profileJson = System.Text.Json.JsonDocument.Parse(profileBody);
            Assert.Equal("Person", profileJson.RootElement.GetProperty("type").GetString());
            Assert.Equal(
                "Legacy one-token name",
                profileJson.RootElement.GetProperty("fullName").GetString()
            );

            using var organizationProfileRequest = AuthenticatedRequest(
                HttpMethod.Get,
                $"/api/v1/Contacts/{encryptedOrganizationId}/profile",
                tenantId,
                "contacts.view",
                "organization-profiles.view"
            );
            using var organizationProfileResponse = await _client.SendAsync(
                organizationProfileRequest
            );
            var organizationProfileBody =
                await organizationProfileResponse.Content.ReadAsStringAsync();
            Assert.True(
                organizationProfileResponse.StatusCode == HttpStatusCode.OK,
                organizationProfileBody
            );
            using var organizationProfileJson = System.Text.Json.JsonDocument.Parse(
                organizationProfileBody
            );
            Assert.Equal(
                "Organization",
                organizationProfileJson.RootElement.GetProperty("type").GetString()
            );
            Assert.Equal(
                "Legacy Northstar Trading",
                organizationProfileJson.RootElement.GetProperty("legalName").GetString()
            );
            Assert.Equal(
                "Legacy Northstar Trading",
                organizationProfileJson.RootElement.GetProperty("displayName").GetString()
            );

            using var scope = _factory.Services.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<ContactsDbContext>();
            Assert.Equal(
                1,
                await db
                    .Contacts.IgnoreQueryFilters()
                    .CountAsync(contact => contact.TenantId == tenantId && contact.Id == contactId)
            );
            Assert.Equal(
                1,
                await db
                    .PersonProfiles.IgnoreQueryFilters()
                    .CountAsync(person =>
                        person.TenantId == tenantId && person.ContactId == contactId
                    )
            );
            Assert.Empty(
                await db
                    .OrganizationProfiles.IgnoreQueryFilters()
                    .Where(organization =>
                        organization.TenantId == tenantId && organization.ContactId == contactId
                    )
                    .ToListAsync()
            );
            Assert.Equal(
                1,
                await db
                    .Contacts.IgnoreQueryFilters()
                    .CountAsync(contact => contact.TenantId == tenantId && contact.Id == organizationId)
            );
            Assert.Equal(
                1,
                await db
                    .OrganizationProfiles.IgnoreQueryFilters()
                    .CountAsync(organization =>
                        organization.TenantId == tenantId
                        && organization.ContactId == organizationId
                    )
            );
            Assert.Empty(
                await db
                    .PersonProfiles.IgnoreQueryFilters()
                    .Where(person =>
                        person.TenantId == tenantId && person.ContactId == organizationId
                    )
                    .ToListAsync()
            );
            Assert.Equal(
                1,
                await db
                    .PersonProfileCreateReceipts.IgnoreQueryFilters()
                    .CountAsync(receipt => receipt.TenantId == tenantId)
            );
        }
        finally
        {
            await _factory.DeleteTenantDataAsync(tenantId);
        }
    }

    [ContactPostgreSqlFact]
    public async Task OrganizationCreate_PersistsDistinctLegalAndDisplayNames_AndContactPointIsTenantScoped()
    {
        var tenantId = Guid.NewGuid();
        var otherTenantId = Guid.NewGuid();
        try
        {
            using var createRequest = AuthenticatedRequest(
                HttpMethod.Post,
                "/api/v1/Contacts/organizations",
                tenantId,
                "contacts.create",
                "organization-profiles.create"
            );
            createRequest.Content = JsonContent.Create(
                new { legalName = "Northstar Holdings LLC", displayName = "Northstar" }
            );
            using var createResponse = await _client.SendAsync(createRequest);
            var createBody = await createResponse.Content.ReadAsStringAsync();
            Assert.True(createResponse.StatusCode == HttpStatusCode.Created, createBody);
            using var createJson = System.Text.Json.JsonDocument.Parse(createBody);
            var encryptedContactId = createJson.RootElement.GetProperty("id").GetString()!;
            Assert.Equal(
                "Northstar Holdings LLC",
                createJson.RootElement.GetProperty("legalName").GetString()
            );
            Assert.Equal(
                "Northstar",
                createJson.RootElement.GetProperty("displayName").GetString()
            );

            using var profileRequest = AuthenticatedRequest(
                HttpMethod.Get,
                $"/api/v1/Contacts/{encryptedContactId}/profile",
                tenantId,
                "contacts.view",
                "organization-profiles.view"
            );
            using var profileResponse = await _client.SendAsync(profileRequest);
            var profileBody = await profileResponse.Content.ReadAsStringAsync();
            Assert.True(profileResponse.StatusCode == HttpStatusCode.OK, profileBody);
            using var profileJson = System.Text.Json.JsonDocument.Parse(profileBody);
            Assert.Equal("Organization", profileJson.RootElement.GetProperty("type").GetString());
            Assert.Equal(
                "Northstar Holdings LLC",
                profileJson.RootElement.GetProperty("legalName").GetString()
            );
            Assert.Equal(
                "Northstar",
                profileJson.RootElement.GetProperty("displayName").GetString()
            );

            using var contactRequest = AuthenticatedRequest(
                HttpMethod.Post,
                "/api/v1/contact-points",
                tenantId,
                "contact-points.create"
            );
            contactRequest.Headers.Add("Idempotency-Key", "contact-contact-http-postgres-acceptance");
            contactRequest.Content = JsonContent.Create(
                new
                {
                    contactId = encryptedContactId,
                    type = "Email",
                    value = "northstar@example.test",
                    isPrimary = true,
                }
            );
            using var contactResponse = await _client.SendAsync(contactRequest);
            var contactBody = await contactResponse.Content.ReadAsStringAsync();
            Assert.True(contactResponse.StatusCode == HttpStatusCode.Created, contactBody);
            using var contactJson = System.Text.Json.JsonDocument.Parse(contactBody);
            var encryptedContactPointId = contactJson.RootElement.GetProperty("id").GetString()!;

            using var contactRetry = AuthenticatedRequest(
                HttpMethod.Post,
                "/api/v1/contact-points",
                tenantId,
                "contact-points.create"
            );
            contactRetry.Headers.Add("Idempotency-Key", "contact-contact-http-postgres-acceptance");
            contactRetry.Content = JsonContent.Create(
                new
                {
                    contactId = encryptedContactId,
                    type = "Email",
                    value = "northstar@example.test",
                    isPrimary = true,
                }
            );
            using var contactRetryResponse = await _client.SendAsync(contactRetry);
            var contactRetryBody = await contactRetryResponse.Content.ReadAsStringAsync();
            Assert.True(
                contactRetryResponse.StatusCode == HttpStatusCode.Created,
                contactRetryBody
            );
            using var contactRetryJson = System.Text.Json.JsonDocument.Parse(contactRetryBody);
            Assert.Equal(
                encryptedContactPointId,
                contactRetryJson.RootElement.GetProperty("id").GetString()
            );

            using var contactKeyMismatch = AuthenticatedRequest(
                HttpMethod.Post,
                "/api/v1/contact-points",
                tenantId,
                "contact-points.create"
            );
            contactKeyMismatch.Headers.Add(
                "Idempotency-Key",
                "contact-contact-http-postgres-acceptance"
            );
            contactKeyMismatch.Content = JsonContent.Create(
                new
                {
                    contactId = encryptedContactId,
                    type = "Email",
                    value = "different@example.test",
                    isPrimary = true,
                }
            );
            using var contactKeyMismatchResponse = await _client.SendAsync(contactKeyMismatch);
            Assert.Equal(HttpStatusCode.Conflict, contactKeyMismatchResponse.StatusCode);

            using var contactReadRequest = AuthenticatedRequest(
                HttpMethod.Get,
                $"/api/v1/contact-points/{encryptedContactPointId}",
                tenantId,
                "contact-points.view"
            );
            using var contactReadResponse = await _client.SendAsync(contactReadRequest);
            var contactReadBody = await contactReadResponse.Content.ReadAsStringAsync();
            Assert.True(contactReadResponse.StatusCode == HttpStatusCode.OK, contactReadBody);
            using var contactReadJson = System.Text.Json.JsonDocument.Parse(contactReadBody);
            Assert.Equal("Email", contactReadJson.RootElement.GetProperty("type").GetString());
            Assert.Equal(
                "northstar@example.test",
                contactReadJson.RootElement.GetProperty("value").GetString()
            );
            Assert.Equal(
                encryptedContactId,
                contactReadJson.RootElement.GetProperty("contactId").GetString()
            );

            using var foreignContactRead = AuthenticatedRequest(
                HttpMethod.Get,
                $"/api/v1/contact-points/{encryptedContactPointId}",
                otherTenantId,
                "contact-points.view"
            );
            using var foreignContactResponse = await _client.SendAsync(foreignContactRead);
            Assert.Equal(HttpStatusCode.NotFound, foreignContactResponse.StatusCode);

            using var contactUpdate = AuthenticatedRequest(
                HttpMethod.Put,
                $"/api/v1/contact-points/{encryptedContactPointId}",
                tenantId,
                "contact-points.update"
            );
            contactUpdate.Content = JsonContent.Create(
                new
                {
                    contactId = encryptedContactId,
                    type = "Email",
                    value = "northstar-operations@example.test",
                    isPrimary = false,
                }
            );
            using var contactUpdateResponse = await _client.SendAsync(contactUpdate);
            var contactUpdateBody = await contactUpdateResponse.Content.ReadAsStringAsync();
            Assert.True(
                contactUpdateResponse.StatusCode == HttpStatusCode.NoContent,
                contactUpdateBody
            );

            using var updatedContactRead = AuthenticatedRequest(
                HttpMethod.Get,
                $"/api/v1/contact-points/{encryptedContactPointId}",
                tenantId,
                "contact-points.view"
            );
            using var updatedContactReadResponse = await _client.SendAsync(updatedContactRead);
            var updatedContactReadBody =
                await updatedContactReadResponse.Content.ReadAsStringAsync();
            Assert.True(
                updatedContactReadResponse.StatusCode == HttpStatusCode.OK,
                updatedContactReadBody
            );
            using var updatedContactJson = System.Text.Json.JsonDocument.Parse(
                updatedContactReadBody
            );
            Assert.Equal(
                "northstar-operations@example.test",
                updatedContactJson.RootElement.GetProperty("value").GetString()
            );
            Assert.False(updatedContactJson.RootElement.GetProperty("isPrimary").GetBoolean());
            Assert.Equal(
                encryptedContactId,
                updatedContactJson.RootElement.GetProperty("contactId").GetString()
            );

            using var contactDelete = AuthenticatedRequest(
                HttpMethod.Delete,
                $"/api/v1/contact-points/{encryptedContactPointId}",
                tenantId,
                "contact-points.delete"
            );
            using var contactDeleteResponse = await _client.SendAsync(contactDelete);
            Assert.Equal(HttpStatusCode.NoContent, contactDeleteResponse.StatusCode);

            using var deletedContactRead = AuthenticatedRequest(
                HttpMethod.Get,
                $"/api/v1/contact-points/{encryptedContactPointId}",
                tenantId,
                "contact-points.view"
            );
            using var deletedContactResponse = await _client.SendAsync(deletedContactRead);
            Assert.Equal(HttpStatusCode.NotFound, deletedContactResponse.StatusCode);
        }
        finally
        {
            await _factory.DeleteTenantDataAsync(tenantId);
        }
    }

    [ContactPostgreSqlFact]
    public async Task ContactIntegrityAudit_IsTenantScopedAndReportsTypedRootWithoutProfile()
    {
        var tenantId = Guid.NewGuid();
        var otherTenantId = Guid.NewGuid();
        try
        {
            using (var scope = _factory.Services.CreateScope())
            {
                var db = scope.ServiceProvider.GetRequiredService<ContactsDbContext>();
                db.Contacts.Add(
                    new Contact
                    {
                        TenantId = tenantId,
                        Type = global::Contacts.Domain.Enums.ContactType.Person,
                        DisplayName = "Integrity Audit Root Only",
                    }
                );
                await db.SaveChangesAsync();
            }

            using var tenantRequest = AuthenticatedRequest(
                HttpMethod.Get,
                "/api/v1/Contacts/integrity-audit",
                tenantId,
                "contacts.view"
            );
            using var tenantResponse = await _client.SendAsync(tenantRequest);
            var tenantBody = await tenantResponse.Content.ReadAsStringAsync();
            Assert.True(tenantResponse.StatusCode == HttpStatusCode.OK, tenantBody);
            using var tenantJson = System.Text.Json.JsonDocument.Parse(tenantBody);
            Assert.Equal(
                1,
                tenantJson
                    .RootElement.GetProperty("personContactsWithoutMatchingProfile")
                    .GetInt32()
            );
            Assert.Equal(
                0,
                tenantJson
                    .RootElement.GetProperty("organizationContactsWithoutMatchingProfile")
                    .GetInt32()
            );
            Assert.Equal(
                0,
                tenantJson.RootElement.GetProperty("tenantOwnershipMismatches").GetInt32()
            );

            using var foreignRequest = AuthenticatedRequest(
                HttpMethod.Get,
                "/api/v1/Contacts/integrity-audit",
                otherTenantId,
                "contacts.view"
            );
            using var foreignResponse = await _client.SendAsync(foreignRequest);
            var foreignBody = await foreignResponse.Content.ReadAsStringAsync();
            Assert.True(foreignResponse.StatusCode == HttpStatusCode.OK, foreignBody);
            using var foreignJson = System.Text.Json.JsonDocument.Parse(foreignBody);
            foreach (var property in foreignJson.RootElement.EnumerateObject())
            {
                Assert.Equal(0, property.Value.GetInt32());
            }
        }
        finally
        {
            await _factory.DeleteTenantDataAsync(tenantId);
            await _factory.DeleteTenantDataAsync(otherTenantId);
        }
    }

    [ContactPostgreSqlFact]
    public async Task ContactPickerLookup_ReturnsSafeCanonicalIdsAndHidesOtherTenants()
    {
        var tenantId = Guid.NewGuid();
        var otherTenantId = Guid.NewGuid();
        const string personName = "Mariam Contact Lookup";
        const string organizationLegalName = "Northstar Sports Holdings LLC";
        const string organizationDisplayName = "Northstar Sports";

        try
        {
            async Task<string> CreatePersonAsync(Guid ownerTenantId, string fullName)
            {
                using var request = AuthenticatedRequest(
                    HttpMethod.Post,
                    "/api/v1/Contacts/people",
                    ownerTenantId,
                    "contacts.create",
                    "person-profiles.create"
                );
                request.Content = JsonContent.Create(new { fullName });
                using var response = await _client.SendAsync(request);
                var body = await response.Content.ReadAsStringAsync();
                Assert.True(response.StatusCode == HttpStatusCode.Created, body);
                using var json = System.Text.Json.JsonDocument.Parse(body);
                return json.RootElement.GetProperty("id").GetString()!;
            }

            using var organizationCreate = AuthenticatedRequest(
                HttpMethod.Post,
                "/api/v1/Contacts/organizations",
                tenantId,
                "contacts.create",
                "organization-profiles.create"
            );
            organizationCreate.Content = JsonContent.Create(
                new { legalName = organizationLegalName, displayName = organizationDisplayName }
            );
            using var organizationResponse = await _client.SendAsync(organizationCreate);
            var organizationBody = await organizationResponse.Content.ReadAsStringAsync();
            Assert.True(
                organizationResponse.StatusCode == HttpStatusCode.Created,
                organizationBody
            );
            using var organizationJson = System.Text.Json.JsonDocument.Parse(organizationBody);
            var encryptedOrganizationContactId = organizationJson
                .RootElement.GetProperty("id")
                .GetString()!;
            var organizationContactId = _ids.TryDecrypt(encryptedOrganizationContactId);
            Assert.NotNull(organizationContactId);

            var encryptedPersonContactId = await CreatePersonAsync(tenantId, personName);
            const string arabicName = "أَحْمَد عبدالله";
            var encryptedArabicPersonContactId = await CreatePersonAsync(tenantId, arabicName);
            // Give the foreign row a different name so the tenant B query specifically proves
            // that tenant A's matching row is invisible, rather than returning tenant B's own row.
            var encryptedForeignContactId = await CreatePersonAsync(
                otherTenantId,
                "Other Tenant Private Name"
            );
            var personContactId = _ids.TryDecrypt(encryptedPersonContactId);
            Assert.NotNull(personContactId);

            using var peopleLookup = AuthenticatedRequest(
                HttpMethod.Get,
                $"/api/v1/Contacts/people/lookup?page=1&pageSize=100&search={Uri.EscapeDataString(personName)}",
                tenantId,
                "contacts.view",
                "person-profiles.view"
            );
            using var peopleResponse = await _client.SendAsync(peopleLookup);
            var peopleBody = await peopleResponse.Content.ReadAsStringAsync();
            Assert.True(peopleResponse.StatusCode == HttpStatusCode.OK, peopleBody);
            using var peopleJson = System.Text.Json.JsonDocument.Parse(peopleBody);
            var peopleItems = peopleJson.RootElement.GetProperty("items");
            var person = Assert.Single(peopleItems.EnumerateArray());
            Assert.Equal("Person", person.GetProperty("type").GetString());
            Assert.Equal(personName, person.GetProperty("displayName").GetString());
            Assert.Equal(personName, person.GetProperty("fullName").GetString());
            Assert.Equal(personContactId, _ids.TryDecrypt(person.GetProperty("id").GetString()!));
            var personProperties = person
                .EnumerateObject()
                .Select(property => property.Name)
                .ToHashSet(StringComparer.Ordinal);
            Assert.True(
                new[] { "displayName", "fullName", "id", "legalName", "type" }
                    .ToHashSet(StringComparer.Ordinal)
                    .SetEquals(personProperties)
            );
            Assert.False(
                peopleBody.Contains(
                    personContactId!.Value.ToString(),
                    StringComparison.OrdinalIgnoreCase
                )
            );

            using var typoLookup = AuthenticatedRequest(
                HttpMethod.Get,
                $"/api/v1/Contacts/people/lookup?page=1&pageSize=100&search={Uri.EscapeDataString("Mariam Contact Lookp")}",
                tenantId,
                "contacts.view",
                "person-profiles.view"
            );
            using var typoResponse = await _client.SendAsync(typoLookup);
            var typoBody = await typoResponse.Content.ReadAsStringAsync();
            Assert.True(typoResponse.StatusCode == HttpStatusCode.OK, typoBody);
            using var typoJson = System.Text.Json.JsonDocument.Parse(typoBody);
            var typoMatch = Assert.Single(
                typoJson.RootElement.GetProperty("items").EnumerateArray()
            );
            Assert.Equal(encryptedPersonContactId, typoMatch.GetProperty("id").GetString());

            using var arabicLookup = AuthenticatedRequest(
                HttpMethod.Get,
                $"/api/v1/Contacts/people/lookup?page=1&pageSize=100&search={Uri.EscapeDataString("احمد عبدالله")}",
                tenantId,
                "contacts.view",
                "person-profiles.view"
            );
            using var arabicResponse = await _client.SendAsync(arabicLookup);
            var arabicBody = await arabicResponse.Content.ReadAsStringAsync();
            Assert.True(arabicResponse.StatusCode == HttpStatusCode.OK, arabicBody);
            using var arabicJson = System.Text.Json.JsonDocument.Parse(arabicBody);
            var arabicMatch = Assert.Single(
                arabicJson.RootElement.GetProperty("items").EnumerateArray()
            );
            Assert.Equal(arabicName, arabicMatch.GetProperty("fullName").GetString());
            Assert.Equal(encryptedArabicPersonContactId, arabicMatch.GetProperty("id").GetString());

            using var restrictedNameLookup = AuthenticatedRequest(
                HttpMethod.Get,
                $"/api/v1/Contacts/people/lookup?page=1&pageSize=100&search={Uri.EscapeDataString(personName)}",
                tenantId,
                "contacts.view",
                "person-profiles.view"
            );
            restrictedNameLookup.Headers.Add(
                "X-Test-Restricted-Fields",
                "contacts:DisplayName,contact-people:FullName"
            );
            using var restrictedNameResponse = await _client.SendAsync(restrictedNameLookup);
            var restrictedNameBody = await restrictedNameResponse.Content.ReadAsStringAsync();
            Assert.Equal(HttpStatusCode.Forbidden, restrictedNameResponse.StatusCode);
            Assert.DoesNotContain(personName, restrictedNameBody, StringComparison.Ordinal);
            Assert.DoesNotContain(
                encryptedPersonContactId,
                restrictedNameBody,
                StringComparison.Ordinal
            );
            Assert.DoesNotContain(
                "totalCount",
                restrictedNameBody,
                StringComparison.OrdinalIgnoreCase
            );

            using var organizationsLookup = AuthenticatedRequest(
                HttpMethod.Get,
                $"/api/v1/Contacts/organizations/lookup?page=1&pageSize=100&search={Uri.EscapeDataString(organizationLegalName)}",
                tenantId,
                "contacts.view",
                "organization-profiles.view"
            );
            using var organizationsResponse = await _client.SendAsync(organizationsLookup);
            var organizationsBody = await organizationsResponse.Content.ReadAsStringAsync();
            Assert.True(organizationsResponse.StatusCode == HttpStatusCode.OK, organizationsBody);
            using var organizationsJson = System.Text.Json.JsonDocument.Parse(organizationsBody);
            var organizationsItems = organizationsJson.RootElement.GetProperty("items");
            var organization = Assert.Single(organizationsItems.EnumerateArray());
            Assert.Equal("Organization", organization.GetProperty("type").GetString());
            Assert.Equal(
                organizationDisplayName,
                organization.GetProperty("displayName").GetString()
            );
            Assert.Equal(organizationLegalName, organization.GetProperty("legalName").GetString());
            Assert.Equal(
                organizationContactId,
                _ids.TryDecrypt(organization.GetProperty("id").GetString()!)
            );
            Assert.False(
                organizationsBody.Contains(
                    organizationContactId!.Value.ToString(),
                    StringComparison.OrdinalIgnoreCase
                )
            );
            Assert.False(organizationsBody.Contains("taxId", StringComparison.OrdinalIgnoreCase));

            using var foreignTenantLookup = AuthenticatedRequest(
                HttpMethod.Get,
                $"/api/v1/Contacts/people/lookup?page=1&pageSize=100&search={Uri.EscapeDataString(personName)}",
                otherTenantId,
                "contacts.view",
                "person-profiles.view"
            );
            using var foreignTenantResponse = await _client.SendAsync(foreignTenantLookup);
            var foreignTenantBody = await foreignTenantResponse.Content.ReadAsStringAsync();
            Assert.True(foreignTenantResponse.StatusCode == HttpStatusCode.OK, foreignTenantBody);
            using var foreignTenantJson = System.Text.Json.JsonDocument.Parse(foreignTenantBody);
            Assert.Equal(0, foreignTenantJson.RootElement.GetProperty("items").GetArrayLength());
            Assert.DoesNotContain(
                encryptedPersonContactId,
                foreignTenantBody,
                StringComparison.Ordinal
            );
            Assert.DoesNotContain(encryptedForeignContactId, peopleBody, StringComparison.Ordinal);

            using var sharedPersonLookup = AuthenticatedRequest(
                HttpMethod.Get,
                $"/api/v1/entity-lookup/contact.person?page=1&pageSize=100&search={Uri.EscapeDataString(personName)}",
                tenantId,
                "person-profiles.view"
            );
            using var sharedPersonResponse = await _client.SendAsync(sharedPersonLookup);
            var sharedPersonBody = await sharedPersonResponse.Content.ReadAsStringAsync();
            Assert.True(sharedPersonResponse.StatusCode == HttpStatusCode.OK, sharedPersonBody);
            using var sharedPersonJson = System.Text.Json.JsonDocument.Parse(sharedPersonBody);
            var sharedPerson = Assert.Single(
                sharedPersonJson.RootElement.GetProperty("items").EnumerateArray()
            );
            Assert.Equal(personName, sharedPerson.GetProperty("displayName").GetString());
            var encryptedProfileId = sharedPerson.GetProperty("id").GetString()!;
            Assert.NotNull(_ids.TryDecrypt(encryptedProfileId));

            using var sharedPersonResolve = AuthenticatedRequest(
                HttpMethod.Get,
                $"/api/v1/entity-lookup/contact.person/{Uri.EscapeDataString(encryptedProfileId)}",
                tenantId,
                "person-profiles.view"
            );
            using var sharedPersonResolveResponse = await _client.SendAsync(sharedPersonResolve);
            var sharedPersonResolveBody =
                await sharedPersonResolveResponse.Content.ReadAsStringAsync();
            Assert.True(
                sharedPersonResolveResponse.StatusCode == HttpStatusCode.OK,
                sharedPersonResolveBody
            );
            using var sharedPersonResolveJson = System.Text.Json.JsonDocument.Parse(
                sharedPersonResolveBody
            );
            Assert.Equal(
                encryptedProfileId,
                sharedPersonResolveJson.RootElement.GetProperty("id").GetString()
            );
            Assert.Equal(
                personName,
                sharedPersonResolveJson.RootElement.GetProperty("displayName").GetString()
            );

            using var foreignSharedPersonResolve = AuthenticatedRequest(
                HttpMethod.Get,
                $"/api/v1/entity-lookup/contact.person/{Uri.EscapeDataString(encryptedProfileId)}",
                otherTenantId,
                "person-profiles.view"
            );
            using var foreignSharedPersonResolveResponse = await _client.SendAsync(
                foreignSharedPersonResolve
            );
            Assert.Equal(HttpStatusCode.NotFound, foreignSharedPersonResolveResponse.StatusCode);

            using var sharedFlsDenied = AuthenticatedRequest(
                HttpMethod.Get,
                $"/api/v1/entity-lookup/contact.person?page=1&pageSize=100&search={Uri.EscapeDataString(personName)}",
                tenantId,
                "person-profiles.view"
            );
            sharedFlsDenied.Headers.Add(
                "X-Test-Restricted-Fields",
                "contacts:DisplayName,contact-people:FullName"
            );
            using var sharedFlsDeniedResponse = await _client.SendAsync(sharedFlsDenied);
            var sharedFlsDeniedBody = await sharedFlsDeniedResponse.Content.ReadAsStringAsync();
            Assert.True(
                sharedFlsDeniedResponse.StatusCode == HttpStatusCode.OK,
                sharedFlsDeniedBody
            );
            using var sharedFlsDeniedJson = System.Text.Json.JsonDocument.Parse(
                sharedFlsDeniedBody
            );
            Assert.Empty(sharedFlsDeniedJson.RootElement.GetProperty("items").EnumerateArray());
            Assert.Equal(0, sharedFlsDeniedJson.RootElement.GetProperty("totalCount").GetInt32());

            using var sharedOrganizationLookup = AuthenticatedRequest(
                HttpMethod.Get,
                $"/api/v1/entity-lookup/contact.organization?page=1&pageSize=100&search={Uri.EscapeDataString(organizationDisplayName)}",
                tenantId,
                "organization-profiles.view"
            );
            using var sharedOrganizationResponse = await _client.SendAsync(
                sharedOrganizationLookup
            );
            var sharedOrganizationBody =
                await sharedOrganizationResponse.Content.ReadAsStringAsync();
            Assert.True(
                sharedOrganizationResponse.StatusCode == HttpStatusCode.OK,
                sharedOrganizationBody
            );
            using var sharedOrganizationJson = System.Text.Json.JsonDocument.Parse(
                sharedOrganizationBody
            );
            var sharedOrganization = Assert.Single(
                sharedOrganizationJson.RootElement.GetProperty("items").EnumerateArray()
            );
            Assert.Equal(
                organizationDisplayName,
                sharedOrganization.GetProperty("displayName").GetString()
            );
        }
        finally
        {
            await _factory.DeleteTenantDataAsync(tenantId);
            await _factory.DeleteTenantDataAsync(otherTenantId);
        }
    }

    [ContactPostgreSqlFact]
    public async Task ContactSearchBackfill_RebuildsLegacyTermsAndMakesTheContactSearchable()
    {
        var tenantId = Guid.NewGuid();
        const string fullName = "Legacy Backfill Person";
        try
        {
            using var createRequest = AuthenticatedRequest(
                HttpMethod.Post,
                "/api/v1/Contacts/people",
                tenantId,
                "contacts.create",
                "person-profiles.create"
            );
            createRequest.Content = JsonContent.Create(new { fullName });
            using var createResponse = await _client.SendAsync(createRequest);
            var createBody = await createResponse.Content.ReadAsStringAsync();
            Assert.Equal(HttpStatusCode.Created, createResponse.StatusCode);
            using var createJson = System.Text.Json.JsonDocument.Parse(createBody);
            var encryptedContactId = createJson.RootElement.GetProperty("id").GetString()!;
            var contactId = _ids.TryDecrypt(encryptedContactId);
            Assert.NotNull(contactId);

            using (var scope = _factory.Services.CreateScope())
            {
                var db = scope.ServiceProvider.GetRequiredService<ContactsDbContext>();
                var removedTerms = await db
                    .ContactLookupSearchTerms.IgnoreQueryFilters()
                    .Where(term => term.ContactId == contactId.Value)
                    .ExecuteDeleteAsync();
                Assert.True(removedTerms > 0);

                var reader = scope.ServiceProvider.GetRequiredService<IContactEntityLookupReader>();
                Assert.Equal(1, await reader.BackfillAsync(1));
                Assert.Equal(0, await reader.BackfillAsync(1));

                Assert.Contains(
                    await db
                        .ContactLookupSearchTerms.IgnoreQueryFilters()
                        .Where(term => term.ContactId == contactId.Value)
                        .ToListAsync(),
                    term => term.FieldKey == "__indexed" && term.ProfileVersion == 1
                );

                // Add a bounded synthetic tenant cohort so the common-token plan is not measured
                // against only the single backfilled Contact. SaveChanges uses the same production
                // index synchronization path as ordinary Contact writes.
                var workloadContacts = Enumerable
                    .Range(0, 1_000)
                    .Select(index => new Contact
                    {
                        Id = Guid.NewGuid(),
                        TenantId = tenantId,
                        Type = ContactType.Person,
                        DisplayName = $"Legacy Shared Contact {index:D4}",
                    })
                    .ToArray();
                var workloadPeople = workloadContacts
                    .Select(contact => new PersonProfile
                    {
                        Id = Guid.NewGuid(),
                        TenantId = tenantId,
                        ContactId = contact.Id,
                        FullName = contact.DisplayName,
                    })
                    .ToArray();
                db.Contacts.AddRange(workloadContacts);
                db.PersonProfiles.AddRange(workloadPeople);
                await db.SaveChangesAsync();

                // Recreate a fully legacy tenant index, including removal of completion markers,
                // and prove the bounded backfill drains the complete cohort over multiple batches.
                // Clear tracked terms first because ExecuteDeleteAsync bypasses EF state tracking.
                db.ChangeTracker.Clear();
                var deletedLegacyTerms = await db
                    .ContactLookupSearchTerms.IgnoreQueryFilters()
                    .Where(term => term.TenantId == tenantId)
                    .ExecuteDeleteAsync();
                Assert.True(deletedLegacyTerms > 0);

                var backfillBatches = new List<int>();
                int processed;
                do
                {
                    processed = await reader.BackfillAsync(500);
                    backfillBatches.Add(processed);
                } while (processed > 0);

                Assert.Equal(new[] { 500, 500, 1, 0 }, backfillBatches);
                Assert.Equal(
                    1_001,
                    await db
                        .ContactLookupSearchTerms.IgnoreQueryFilters()
                        .Where(term =>
                            term.TenantId == tenantId
                            && term.FieldKey == "__indexed"
                            && term.ProfileVersion == 1
                        )
                        .Select(term => term.ContactId)
                        .Distinct()
                        .CountAsync()
                );

                // Measure the indexed one-token candidate lookup shape against the populated
                // PostgreSQL acceptance cohort. This is a bounded 1,001-root synthetic workload,
                // not a production cardinality claim.
                await db.Database.OpenConnectionAsync();
                var connection = db.Database.GetDbConnection();
                await using var planCommand = connection.CreateCommand();
                planCommand.CommandText = """
                    EXPLAIN (ANALYZE, BUFFERS, FORMAT TEXT)
                    SELECT contact_id, field_key, COUNT(*) AS overlap
                    FROM contacts.contact_lookup_search_terms
                    WHERE tenant_id = @tenant_id
                      AND contact_type = @contact_type
                      AND profile_version = @profile_version
                      AND field_key IN ('display', 'full')
                      AND term = ANY(@terms)
                    GROUP BY contact_id, field_key
                    ORDER BY overlap DESC, contact_id, field_key
                    LIMIT 501
                    """;
                planCommand.Parameters.Add(new Npgsql.NpgsqlParameter<Guid>("tenant_id", tenantId));
                planCommand.Parameters.Add(
                    new Npgsql.NpgsqlParameter<int>("contact_type", (int)ContactType.Person)
                );
                planCommand.Parameters.Add(
                    new Npgsql.NpgsqlParameter<int>(
                        "profile_version",
                        Core.Application.Search.MultilingualSearchNormalizer.CurrentProfileVersion
                    )
                );
                planCommand.Parameters.Add(
                    new Npgsql.NpgsqlParameter<string[]>("terms", ["leg", "ega", "gac", "acy"])
                    {
                        NpgsqlDbType =
                            NpgsqlTypes.NpgsqlDbType.Array | NpgsqlTypes.NpgsqlDbType.Text,
                    }
                );
                var planLines = new List<string>();
                await using (var planReader = await planCommand.ExecuteReaderAsync())
                {
                    while (await planReader.ReadAsync())
                        planLines.Add(planReader.GetString(0));
                }

                Assert.Contains(
                    planLines,
                    line => line.Contains("actual time=", StringComparison.OrdinalIgnoreCase)
                );
                Assert.Contains(
                    planLines,
                    line => line.Contains("Buffers:", StringComparison.OrdinalIgnoreCase)
                );
                Assert.Contains(
                    planLines,
                    line => line.Contains("Execution Time:", StringComparison.OrdinalIgnoreCase)
                );
                _output.WriteLine(string.Join(Environment.NewLine, planLines));
            }

            using var lookupRequest = AuthenticatedRequest(
                HttpMethod.Get,
                $"/api/v1/Contacts/people/lookup?page=1&pageSize=20&search={Uri.EscapeDataString(fullName)}",
                tenantId,
                "contacts.view",
                "person-profiles.view"
            );
            using var lookupResponse = await _client.SendAsync(lookupRequest);
            var lookupBody = await lookupResponse.Content.ReadAsStringAsync();
            Assert.Equal(HttpStatusCode.OK, lookupResponse.StatusCode);
            using var lookupJson = System.Text.Json.JsonDocument.Parse(lookupBody);
            var matched = Assert.Single(
                lookupJson.RootElement.GetProperty("items").EnumerateArray()
            );
            Assert.Equal(encryptedContactId, matched.GetProperty("id").GetString());
            Assert.Equal(fullName, matched.GetProperty("fullName").GetString());
        }
        finally
        {
            await _factory.DeleteTenantDataAsync(tenantId);
        }
    }

    [ContactPostgreSqlFact]
    public async Task ContactRoleAndRelationshipCrud_UsesEncryptedIdsAndEnforcesTenantVisibility()
    {
        var tenantId = Guid.NewGuid();
        var otherTenantId = Guid.NewGuid();
        try
        {
            async Task<string> CreatePersonAsync(string fullName)
            {
                using var request = AuthenticatedRequest(
                    HttpMethod.Post,
                    "/api/v1/Contacts/people",
                    tenantId,
                    "contacts.create",
                    "person-profiles.create"
                );
                request.Content = JsonContent.Create(new { fullName });
                using var response = await _client.SendAsync(request);
                var body = await response.Content.ReadAsStringAsync();
                Assert.True(response.StatusCode == HttpStatusCode.Created, body);
                using var json = System.Text.Json.JsonDocument.Parse(body);
                return json.RootElement.GetProperty("id").GetString()!;
            }

            var sourceContactId = await CreatePersonAsync("Source Person");
            var targetContactId = await CreatePersonAsync("Target Person");
            Assert.NotNull(_ids.TryDecrypt(sourceContactId));
            Assert.NotNull(_ids.TryDecrypt(targetContactId));

            using var roleCreate = AuthenticatedRequest(
                HttpMethod.Post,
                "/api/v1/contact-roles",
                tenantId,
                "contact-roles.create"
            );
            roleCreate.Content = JsonContent.Create(
                new
                {
                    contactId = sourceContactId,
                    roleType = "Customer",
                    validFrom = DateTime.UtcNow.AddDays(-1),
                }
            );
            using var roleCreateResponse = await _client.SendAsync(roleCreate);
            var roleCreateBody = await roleCreateResponse.Content.ReadAsStringAsync();
            Assert.True(
                roleCreateResponse.StatusCode == HttpStatusCode.Created,
                $"Expected role create to return 201, received {(int)roleCreateResponse.StatusCode}: {roleCreateBody}"
            );
            using var roleCreatedJson = System.Text.Json.JsonDocument.Parse(roleCreateBody);
            var roleId = roleCreatedJson.RootElement.GetProperty("id").GetString()!;
            Assert.NotNull(_ids.TryDecrypt(roleId));

            using var roleRead = AuthenticatedRequest(
                HttpMethod.Get,
                $"/api/v1/contact-roles/{roleId}",
                tenantId,
                "contact-roles.view"
            );
            using var roleReadResponse = await _client.SendAsync(roleRead);
            var roleReadBody = await roleReadResponse.Content.ReadAsStringAsync();
            Assert.True(roleReadResponse.StatusCode == HttpStatusCode.OK, roleReadBody);
            using var roleReadJson = System.Text.Json.JsonDocument.Parse(roleReadBody);
            Assert.Equal(roleId, roleReadJson.RootElement.GetProperty("id").GetString());
            Assert.Equal(
                sourceContactId,
                roleReadJson.RootElement.GetProperty("contactId").GetString()
            );
            Assert.Equal("Customer", roleReadJson.RootElement.GetProperty("roleType").GetString());

            using var foreignRoleRead = AuthenticatedRequest(
                HttpMethod.Get,
                $"/api/v1/contact-roles/{roleId}",
                otherTenantId,
                "contact-roles.view"
            );
            using var foreignRoleResponse = await _client.SendAsync(foreignRoleRead);
            Assert.Equal(HttpStatusCode.NotFound, foreignRoleResponse.StatusCode);

            using var roleUpdate = AuthenticatedRequest(
                HttpMethod.Put,
                $"/api/v1/contact-roles/{roleId}",
                tenantId,
                "contact-roles.update"
            );
            roleUpdate.Content = JsonContent.Create(
                new
                {
                    contactId = sourceContactId,
                    roleType = "Booker",
                    validFrom = DateTime.UtcNow.AddDays(-1),
                }
            );
            using var roleUpdateResponse = await _client.SendAsync(roleUpdate);
            var roleUpdateBody = await roleUpdateResponse.Content.ReadAsStringAsync();
            Assert.True(roleUpdateResponse.StatusCode == HttpStatusCode.NoContent, roleUpdateBody);

            using var roleDelete = AuthenticatedRequest(
                HttpMethod.Delete,
                $"/api/v1/contact-roles/{roleId}",
                tenantId,
                "contact-roles.delete"
            );
            using var roleDeleteResponse = await _client.SendAsync(roleDelete);
            Assert.Equal(HttpStatusCode.NoContent, roleDeleteResponse.StatusCode);

            using var relationshipCreate = AuthenticatedRequest(
                HttpMethod.Post,
                "/api/v1/contact-relationships",
                tenantId,
                "contact-relationships.create"
            );
            relationshipCreate.Content = JsonContent.Create(
                new
                {
                    sourceContactId,
                    targetContactId,
                    relationshipType = "Guardian",
                    validFrom = DateTime.UtcNow.AddDays(-1),
                }
            );
            using var relationshipCreateResponse = await _client.SendAsync(relationshipCreate);
            var relationshipCreateBody =
                await relationshipCreateResponse.Content.ReadAsStringAsync();
            Assert.True(
                relationshipCreateResponse.StatusCode == HttpStatusCode.Created,
                relationshipCreateBody
            );
            using var relationshipCreatedJson = System.Text.Json.JsonDocument.Parse(
                relationshipCreateBody
            );
            var relationshipId = relationshipCreatedJson.RootElement.GetProperty("id").GetString()!;
            Assert.NotNull(_ids.TryDecrypt(relationshipId));

            using var relationshipRead = AuthenticatedRequest(
                HttpMethod.Get,
                $"/api/v1/contact-relationships/{relationshipId}",
                tenantId,
                "contact-relationships.view"
            );
            using var relationshipReadResponse = await _client.SendAsync(relationshipRead);
            var relationshipReadBody = await relationshipReadResponse.Content.ReadAsStringAsync();
            Assert.True(
                relationshipReadResponse.StatusCode == HttpStatusCode.OK,
                relationshipReadBody
            );
            using var relationshipReadJson = System.Text.Json.JsonDocument.Parse(
                relationshipReadBody
            );
            Assert.Equal(
                relationshipId,
                relationshipReadJson.RootElement.GetProperty("id").GetString()
            );
            Assert.Equal(
                sourceContactId,
                relationshipReadJson.RootElement.GetProperty("sourceContactId").GetString()
            );
            Assert.Equal(
                targetContactId,
                relationshipReadJson.RootElement.GetProperty("targetContactId").GetString()
            );
            Assert.Equal(
                "Guardian",
                relationshipReadJson.RootElement.GetProperty("relationshipType").GetString()
            );

            using var foreignRelationshipRead = AuthenticatedRequest(
                HttpMethod.Get,
                $"/api/v1/contact-relationships/{relationshipId}",
                otherTenantId,
                "contact-relationships.view"
            );
            using var foreignRelationshipResponse = await _client.SendAsync(
                foreignRelationshipRead
            );
            Assert.Equal(HttpStatusCode.NotFound, foreignRelationshipResponse.StatusCode);

            using var foreignRelationshipCreate = AuthenticatedRequest(
                HttpMethod.Post,
                "/api/v1/contact-relationships",
                otherTenantId,
                "contact-relationships.create"
            );
            foreignRelationshipCreate.Content = JsonContent.Create(
                new
                {
                    sourceContactId,
                    targetContactId,
                    relationshipType = "EmergencyContact",
                    validFrom = DateTime.UtcNow.AddDays(-1),
                }
            );
            using var foreignRelationshipCreateResponse = await _client.SendAsync(
                foreignRelationshipCreate
            );
            Assert.Equal(HttpStatusCode.NotFound, foreignRelationshipCreateResponse.StatusCode);

            using var relationshipUpdate = AuthenticatedRequest(
                HttpMethod.Put,
                $"/api/v1/contact-relationships/{relationshipId}",
                tenantId,
                "contact-relationships.update"
            );
            relationshipUpdate.Content = JsonContent.Create(
                new
                {
                    sourceContactId,
                    targetContactId,
                    relationshipType = "EmergencyContact",
                    validFrom = DateTime.UtcNow.AddDays(-1),
                }
            );
            using var relationshipUpdateResponse = await _client.SendAsync(relationshipUpdate);
            var relationshipUpdateBody =
                await relationshipUpdateResponse.Content.ReadAsStringAsync();
            Assert.True(
                relationshipUpdateResponse.StatusCode == HttpStatusCode.NoContent,
                relationshipUpdateBody
            );

            using var relationshipDelete = AuthenticatedRequest(
                HttpMethod.Delete,
                $"/api/v1/contact-relationships/{relationshipId}",
                tenantId,
                "contact-relationships.delete"
            );
            using var relationshipDeleteResponse = await _client.SendAsync(relationshipDelete);
            Assert.Equal(HttpStatusCode.NoContent, relationshipDeleteResponse.StatusCode);

            using var deletedRelationshipRead = AuthenticatedRequest(
                HttpMethod.Get,
                $"/api/v1/contact-relationships/{relationshipId}",
                tenantId,
                "contact-relationships.view"
            );
            using var deletedRelationshipResponse = await _client.SendAsync(
                deletedRelationshipRead
            );
            Assert.Equal(HttpStatusCode.NotFound, deletedRelationshipResponse.StatusCode);
        }
        finally
        {
            await _factory.DeleteTenantDataAsync(tenantId);
        }
    }

    private static HttpRequestMessage AuthenticatedRequest(
        HttpMethod method,
        string path,
        Guid tenantId,
        params string[] permissions
    )
    {
        var request = new HttpRequestMessage(method, path);
        request.Headers.Authorization = new AuthenticationHeaderValue(
            "Bearer",
            "test-access-token"
        );
        request.Headers.Add("X-Test-Authenticated", "true");
        request.Headers.Add("X-Test-Tenant-Id", tenantId.ToString());
        if (method != HttpMethod.Get && method != HttpMethod.Head && method != HttpMethod.Options)
        {
            request.Headers.Add(
                "X-Request-Timestamp",
                DateTimeOffset.UtcNow.ToUnixTimeMilliseconds().ToString()
            );
            request.Headers.Add("X-Request-Nonce", Guid.NewGuid().ToString());
        }
        if (permissions.Length > 0)
        {
            request.Headers.Add("X-Test-Permissions", string.Join(',', permissions));
        }
        return request;
    }

    private static string QuoteIdentifier(string value) =>
        $"\"{value.Replace("\"", "\"\"", StringComparison.Ordinal)}\"";

    private static async Task ExecutePostgreSqlDdlAsync(ContactsDbContext db, string commandText)
    {
        var connection = db.Database.GetDbConnection();
        await db.Database.OpenConnectionAsync();
        try
        {
            await using var command = connection.CreateCommand();
            command.CommandText = commandText;
            await command.ExecuteNonQueryAsync();
        }
        finally
        {
            await db.Database.CloseConnectionAsync();
        }
    }

    public sealed class PostgreSqlContactApiFactory : WebApplicationFactory<Program>, IAsyncLifetime
    {
        private readonly string? _connectionString = Environment.GetEnvironmentVariable(
            ContactPostgreSqlFactAttribute.ConnectionVariable
        );

        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            builder.UseEnvironment("Development");
            builder.ConfigureAppConfiguration(
                (_, configuration) =>
                    configuration.AddInMemoryCollection(
                        new Dictionary<string, string?>
                        {
                            ["BackgroundJobs:Enabled"] = "false",
                            ["AstraFlow:Diagnostics:FailOnError"] = "false",
                        }
                    )
            );
            builder.ConfigureLogging(logging =>
            {
                logging.ClearProviders();
                logging.AddConsole();
                logging.SetMinimumLevel(Microsoft.Extensions.Logging.LogLevel.Error);
            });

            builder.ConfigureTestServices(services =>
            {
                services.RemoveAll<IHostedService>();
                services.RemoveAll<ContactsDbContext>();
                services.RemoveAll<PostgreSqlContactsDbContext>();
                services.RemoveAll<DbContextOptions<PostgreSqlContactsDbContext>>();
                services.AddDbContext<PostgreSqlContactsDbContext>(options =>
                    options
                        .UseNpgsql(
                            _connectionString,
                            provider =>
                                provider.MigrationsAssembly(
                                    typeof(PostgreSqlContactsDbContext).Assembly.GetName().Name
                                )
                        )
                        .LogTo(Console.Error.WriteLine, Microsoft.Extensions.Logging.LogLevel.Error)
                        .EnableDetailedErrors()
                );
                services.AddScoped<ContactsDbContext>(sp =>
                    sp.GetRequiredService<PostgreSqlContactsDbContext>()
                );
                services.RemoveAll<IUserPermissionCache>();
                services.AddSingleton<IUserPermissionCache, HeaderPermissionCache>();
                services.RemoveAll<IFeatureChecker>();
                services.AddHttpContextAccessor();
                services.AddSingleton<IFeatureChecker, HeaderContactFeatureChecker>();
                services.RemoveAll<IAuditService>();
                services.AddSingleton<IAuditService, NullAuditService>();
                services
                    .AddAuthentication(options =>
                    {
                        options.DefaultAuthenticateScheme = TestAuthenticationHandler.SchemeName;
                        options.DefaultChallengeScheme = TestAuthenticationHandler.SchemeName;
                    })
                    .AddScheme<AuthenticationSchemeOptions, TestAuthenticationHandler>(
                        TestAuthenticationHandler.SchemeName,
                        _ => { }
                    );
            });
        }

        public async Task InitializeAsync()
        {
            if (string.IsNullOrWhiteSpace(_connectionString))
            {
                return;
            }

            using var scope = Services.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<ContactsDbContext>();
            var connection = db.Database.GetDbConnection();
            var databaseName = connection.Database;
            var isIsolatedAcceptanceDatabase = databaseName.StartsWith(
                "SCRIPE_CONTACT_E2E_",
                StringComparison.OrdinalIgnoreCase
            );
            var sharedDevelopmentOptIn = string.Equals(
                Environment.GetEnvironmentVariable(
                    "SCRIPE_CONTACTS_ALLOW_SHARED_DEVELOPMENT_DATABASE"
                ),
                "1",
                StringComparison.Ordinal
            );
            var isAuthorizedSharedDevelopmentDatabase =
                sharedDevelopmentOptIn
                && string.Equals(databaseName, "SCRIPE_SHARED", StringComparison.OrdinalIgnoreCase)
                && IsLoopbackHost(
                    new NpgsqlConnectionStringBuilder(connection.ConnectionString).Host
                        ?? string.Empty
                );

            if (!isIsolatedAcceptanceDatabase && !isAuthorizedSharedDevelopmentDatabase)
            {
                throw new InvalidOperationException(
                    "Contacts API acceptance tests require SCRIPE_CONTACT_E2E_ or the explicit "
                        + "SCRIPE_SHARED loopback opt-in."
                );
            }
            await db.Database.MigrateAsync();

            // The generic entity-lookup registry checks the target permission through Identity's
            // persisted permission catalog. Contact migrations alone are not enough for this real
            // HTTP path, even though API startup creates every module schema and outbox table.
            var identityDb =
                scope.ServiceProvider.GetRequiredService<PostgreSqlIdentityDbContext>();
            if (
                !string.Equals(
                    identityDb.Database.GetDbConnection().Database,
                    databaseName,
                    StringComparison.OrdinalIgnoreCase
                )
            )
            {
                throw new InvalidOperationException(
                    "Contacts API acceptance requires Identity and Contacts on the same isolated database."
                );
            }

            await identityDb.Database.MigrateAsync();
        }

        private static bool IsLoopbackHost(string host) =>
            string.Equals(host, "localhost", StringComparison.OrdinalIgnoreCase)
            || string.Equals(host, "127.0.0.1", StringComparison.Ordinal)
            || string.Equals(host, "::1", StringComparison.Ordinal);

        public new async Task DisposeAsync() => await base.DisposeAsync();

        internal async Task DeleteTenantDataAsync(Guid tenantId)
        {
            if (string.IsNullOrWhiteSpace(_connectionString))
            {
                return;
            }

            using var scope = Services.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<ContactsDbContext>();
            await db
                .ContactPointCreateReceipts.IgnoreQueryFilters()
                .Where(item => item.TenantId == tenantId)
                .ExecuteDeleteAsync();
            await db
                .PersonProfileCreateReceipts.IgnoreQueryFilters()
                .Where(item => item.TenantId == tenantId)
                .ExecuteDeleteAsync();
            await db
                .OrganizationProfileCreateReceipts.IgnoreQueryFilters()
                .Where(item => item.TenantId == tenantId)
                .ExecuteDeleteAsync();
            await db
                .ContactPoints.IgnoreQueryFilters()
                .Where(item => item.TenantId == tenantId)
                .ExecuteDeleteAsync();
            await db
                .PersonProfiles.IgnoreQueryFilters()
                .Where(item => item.TenantId == tenantId)
                .ExecuteDeleteAsync();
            await db
                .OrganizationProfiles.IgnoreQueryFilters()
                .Where(item => item.TenantId == tenantId)
                .ExecuteDeleteAsync();
            await db
                .ContactRoles.IgnoreQueryFilters()
                .Where(item => item.TenantId == tenantId)
                .ExecuteDeleteAsync();
            await db
                .ContactRelationships.IgnoreQueryFilters()
                .Where(item => item.TenantId == tenantId)
                .ExecuteDeleteAsync();
            await db
                .MergeCandidates.IgnoreQueryFilters()
                .Where(item => item.TenantId == tenantId)
                .ExecuteDeleteAsync();
            await db
                .ContactTenantUsages.IgnoreQueryFilters()
                .Where(item => item.TenantId == tenantId)
                .ExecuteDeleteAsync();
            await db
                .Contacts.IgnoreQueryFilters()
                .Where(item => item.TenantId == tenantId)
                .ExecuteDeleteAsync();
        }
    }

    private sealed class HeaderPermissionCache(IHttpContextAccessor accessor)
        : IUserPermissionCache
    {
        public Task<HashSet<string>> GetPermissionsAsync(
            Guid userId,
            CancellationToken ct = default
        )
        {
            return Task.FromResult(ReadPermissions());
        }

        public bool TryGetCachedPermissions(Guid userId, out HashSet<string>? permissions)
        {
            if (accessor.HttpContext is null)
            {
                permissions = null;
                return false;
            }

            permissions = ReadPermissions();
            return true;
        }

        private HashSet<string> ReadPermissions()
        {
            var raw = accessor.HttpContext?.Request.Headers["X-Test-Permissions"].ToString();
            var permissions = string.IsNullOrWhiteSpace(raw)
                ? []
                : raw.Split(
                    ',',
                    StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries
                );
            return permissions.ToHashSet(StringComparer.Ordinal);
        }

        public Task<IReadOnlyList<string>> GetRolesAsync(
            Guid userId,
            CancellationToken ct = default
        ) => Task.FromResult<IReadOnlyList<string>>([]);

        public Task<IReadOnlyDictionary<string, List<string>>> GetRestrictedFieldsAsync(
            Guid userId,
            CancellationToken ct = default
        )
        {
            var raw = accessor.HttpContext?.Request.Headers["X-Test-Restricted-Fields"].ToString();
            var restrictions = new Dictionary<string, List<string>>(
                StringComparer.OrdinalIgnoreCase
            );
            if (!string.IsNullOrWhiteSpace(raw))
            {
                foreach (
                    var entry in raw.Split(
                        ',',
                        StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries
                    )
                )
                {
                    var separator = entry.IndexOf(':');
                    if (separator <= 0 || separator == entry.Length - 1)
                    {
                        continue;
                    }

                    var entityKey = entry[..separator].Trim();
                    var fieldName = entry[(separator + 1)..].Trim();
                    if (!restrictions.TryGetValue(entityKey, out var fields))
                    {
                        fields = [];
                        restrictions.Add(entityKey, fields);
                    }

                    fields.Add(fieldName);
                }
            }

            return Task.FromResult<IReadOnlyDictionary<string, List<string>>>(restrictions);
        }

        public Task<IReadOnlyDictionary<string, string>> GetPermissionScopesAsync(
            Guid userId,
            CancellationToken ct = default
        ) => Task.FromResult<IReadOnlyDictionary<string, string>>(new Dictionary<string, string>());

        public Task<bool> GetIsSystemProtectedUserAsync(
            Guid userId,
            CancellationToken ct = default
        ) => Task.FromResult(false);

        public Task<HashSet<string>> GetPlatformOnlyPermissionCodesAsync(
            CancellationToken ct = default
        ) => Task.FromResult(new HashSet<string>(StringComparer.Ordinal));

        public Task<Guid?> GetDefaultTenantIdAsync(CancellationToken ct = default) =>
            Task.FromResult<Guid?>(null);

        public void PrimeCache(
            Guid userId,
            IReadOnlyList<string> roles,
            IReadOnlyList<string> permissions,
            IReadOnlyDictionary<string, List<string>>? restrictedFields = null,
            IReadOnlyDictionary<string, string>? permissionScopes = null,
            bool isSystemProtectedUser = false
        ) { }

        public void InvalidateUser(Guid userId) { }

        public void InvalidateByRole(Guid roleId) { }

        public void InvalidateAll() { }
    }

    private sealed class HeaderContactFeatureChecker(IHttpContextAccessor accessor)
        : IFeatureChecker
    {
        public Task<bool> IsEnabledAsync(
            Guid tenantId,
            string featureName,
            CancellationToken ct = default
        ) => Task.FromResult(true);

        public Task<int> GetLimitAsync(
            Guid tenantId,
            string featureName,
            CancellationToken ct = default
        )
        {
            if (
                !string.Equals(
                    featureName,
                    "Contacts.Contacts.MaxPerTenant",
                    StringComparison.Ordinal
                )
            )
            {
                return Task.FromResult(-1);
            }

            var value = accessor.HttpContext?.Request.Headers["X-Test-Contact-Max"].ToString();
            return Task.FromResult(int.TryParse(value, out var limit) ? limit : -1);
        }

        public Task<int> GetTenantTierLevelAsync(Guid tenantId, CancellationToken ct = default) =>
            Task.FromResult(1);
    }

    private sealed class TestAuthenticationHandler(
        IOptionsMonitor<AuthenticationSchemeOptions> options,
        ILoggerFactory logger,
        UrlEncoder encoder
    ) : AuthenticationHandler<AuthenticationSchemeOptions>(options, logger, encoder)
    {
        public const string SchemeName = "ContactPostgreSqlApiTest";

        protected override Task<AuthenticateResult> HandleAuthenticateAsync()
        {
            if (Request.Headers["X-Test-Authenticated"] != "true")
            {
                return Task.FromResult(AuthenticateResult.NoResult());
            }

            var tenant = Request.Headers["X-Test-Tenant-Id"].FirstOrDefault();
            if (!Guid.TryParse(tenant, out var tenantId) || tenantId == Guid.Empty)
            {
                return Task.FromResult(
                    AuthenticateResult.Fail("A test tenant header is required.")
                );
            }

            var claims = new[]
            {
                new Claim(ClaimTypes.NameIdentifier, "bc0e6c0f-5151-44a5-a05d-9876f0b0b152"),
                new Claim(ClaimTypes.Name, "contact-postgres-http-test"),
                new Claim("operational_user", "true"),
                new Claim("tenantId", tenantId.ToString()),
            };
            var principal = new ClaimsPrincipal(new ClaimsIdentity(claims, SchemeName));
            return Task.FromResult(
                AuthenticateResult.Success(new AuthenticationTicket(principal, SchemeName))
            );
        }
    }

    private sealed class NullAuditService : IAuditService
    {
        public Task LogRequestAsync(
            string httpMethod,
            string endpoint,
            int statusCode,
            long durationMs,
            string? correlationId = null,
            CancellationToken ct = default
        ) => Task.CompletedTask;

        public Task LogLoginAttemptAsync(
            string username,
            bool isSuccess,
            bool isOperationalUser,
            string? errorMessage = null,
            CancellationToken ct = default
        ) => Task.CompletedTask;

        public Task LogEntityChangeAsync(
            string eventType,
            string entityType,
            string? entityId,
            string? oldValues,
            string? newValues,
            string? changedProperties = null,
            CancellationToken ct = default
        ) => Task.CompletedTask;

        public Task LogSecurityEventAsync(
            string eventType,
            string? details = null,
            CancellationToken ct = default
        ) => Task.CompletedTask;

        public Task LogErrorAsync(
            string endpoint,
            string errorMessage,
            string? correlationId = null,
            CancellationToken ct = default
        ) => Task.CompletedTask;

        public Task WriteLogAsync(AuditLog log, CancellationToken ct = default) =>
            Task.CompletedTask;

        public Task WriteLogsAsync(IEnumerable<AuditLog> logs, CancellationToken ct = default) =>
            Task.CompletedTask;
    }
}

public sealed class ContactPostgreSqlFactAttribute : FactAttribute
{
    public const string ConnectionVariable = "SCRIPE_CONTACTS_TEST_CONNECTION";

    public ContactPostgreSqlFactAttribute()
    {
        if (string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable(ConnectionVariable)))
        {
            Skip = $"Set {ConnectionVariable} to an approved PostgreSQL acceptance database.";
        }
    }
}
