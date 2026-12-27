using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text.Encodings.Web;
using AstraFlow.Assertions;
using AstraFlow.Mediator;
using Contacts.Application.Commands;
using Contacts.Application.DTOs;
using Contacts.Application.Queries;
using Core.Application.Abstractions;
using Core.Application.Authorization;
using Core.Application.Common;
using Core.Application.Localization;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace API.IntegrationTests.Contacts;

/// <summary>
/// Exercises the real MVC and authorization pipeline for Contact identity routes without dispatching
/// into persistence. Refused requests must stop before the mediator, so no database is required.
/// </summary>
public sealed class ContactIdentityAuthorizationHttpTests
    : IClassFixture<ContactIdentityAuthorizationHttpTests.ContactAuthorizationWebApplicationFactory>
{
    private const string EncryptedPersonId = "opaque-encrypted-person-id";
    private const string CanonicalContactId = "encrypted-canonical-contact-id";
    private static readonly Guid ContactPointId = Guid.Parse(
        "313c794d-43a8-4ce9-819d-870d97b516a2"
    );
    private static readonly Guid RelationshipId = Guid.Parse(
        "d97a386b-caa3-4829-a5c9-06dd16474dda"
    );
    private static readonly Guid PersonContactId = Guid.Parse("0d54e6af-425b-4e5d-82d5-617d831b1d34");

    private readonly ContactAuthorizationWebApplicationFactory _factory;
    private readonly HttpClient _client;

    public ContactIdentityAuthorizationHttpTests(ContactAuthorizationWebApplicationFactory factory)
    {
        _factory = factory;
        _client = factory.CreateClient(
            new WebApplicationFactoryClientOptions { AllowAutoRedirect = false }
        );
    }

    [Fact]
    public async Task CreatePerson_RequiresAuthenticationBeforeDispatch()
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, "/api/v1/Contacts/people")
        {
            Content = JsonContent.Create(new { fullName = "مريم" }),
        };
        request.Headers.Add("Idempotency-Key", "http-auth-test");

        using var response = await _client.SendAsync(request);

        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task CreatePerson_RequiresBothCreatePermissionsBeforeDispatch()
    {
        using var request = AuthenticatedRequest(
            HttpMethod.Post,
            "/api/v1/Contacts/people",
            "contacts.create"
        );
        request.Content = JsonContent.Create(new { fullName = "مريم" });
        request.Headers.Add("Idempotency-Key", "http-permission-test");

        using var response = await _client.SendAsync(request);

        response.StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task CreatePerson_WithoutIdempotencyKeyDispatchesAnIndependentCreate()
    {
        using var request = AuthenticatedRequest(
            HttpMethod.Post,
            "/api/v1/Contacts/people",
            "contacts.create",
            "person-profiles.create"
        );
        request.Headers.Add("X-Test-Dispatch", "person-create");
        request.Headers.Add("X-Test-Tenant-Id", Guid.NewGuid().ToString());
        request.Content = JsonContent.Create(new { fullName = "Same Name" });

        using var response = await _client.SendAsync(request);

        response.StatusCode.Should().Be(HttpStatusCode.Created);
        var command = _factory
            .DispatchState.LastCommand.Should()
            .BeOfTypeAndWhich<CreatePersonCommand>()
            .Subject;
        command.IdempotencyKey.Should().BeNull();
        var body = await response.Content.ReadFromJsonAsync<System.Text.Json.JsonElement>();
        var returnedId = body.GetProperty("id").GetString();
        returnedId.Should().NotBeNullOrWhiteSpace();
        _factory
            .Services.GetRequiredService<IIdEncryptionService>()
            .TryDecrypt(returnedId!)
            .Should()
            .Be(_factory.DispatchState.CreatedContactId);
    }

    [Fact]
    public async Task LegacyContactCreate_ForwardsThroughTypedAtomicPersonCommand()
    {
        var callsBefore = _factory.DispatchState.Calls;
        using var request = AuthenticatedRequest(
            HttpMethod.Post,
            "/api/v1/Contacts",
            "contacts.create",
            "person-profiles.create"
        );
        request.Headers.Add("X-Test-Tenant-Id", Guid.NewGuid().ToString());
        request.Content = JsonContent.Create(new { type = "Person", displayName = "مريم" });

        using var response = await _client.SendAsync(request);

        response.StatusCode.Should().Be(HttpStatusCode.MethodNotAllowed);
        _factory.DispatchState.Calls.Should().Be(callsBefore);
    }

    [Fact]
    public async Task LegacyContactCreate_RequiresExplicitTypeAndDoesNotDefaultToPerson()
    {
        var callsBefore = _factory.DispatchState.Calls;
        using var request = AuthenticatedRequest(
            HttpMethod.Post,
            "/api/v1/Contacts",
            "contacts.create",
            "person-profiles.create"
        );
        request.Headers.Add("X-Test-Tenant-Id", Guid.NewGuid().ToString());
        request.Content = JsonContent.Create(new { displayName = "Missing Type" });

        using var response = await _client.SendAsync(request);

        response.StatusCode.Should().Be(HttpStatusCode.MethodNotAllowed);
        _factory.DispatchState.Calls.Should().Be(callsBefore);
    }

    [Fact]
    public async Task LegacyContactCreate_RequiresMatchingSubtypeCreatePermission()
    {
        var callsBefore = _factory.DispatchState.Calls;
        using var request = AuthenticatedRequest(
            HttpMethod.Post,
            "/api/v1/Contacts",
            "contacts.create"
        );
        request.Content = JsonContent.Create(new { type = "Person", displayName = "مريم" });

        using var response = await _client.SendAsync(request);

        response.StatusCode.Should().Be(HttpStatusCode.MethodNotAllowed);
        _factory.DispatchState.Calls.Should().Be(callsBefore);
    }

    [Fact]
    public async Task CreateOrganization_RequiresOrganizationCreatePermissionBeforeDispatch()
    {
        using var request = AuthenticatedRequest(
            HttpMethod.Post,
            "/api/v1/Contacts/organizations",
            "contacts.create"
        );
        request.Content = JsonContent.Create(new { legalName = "Northstar LLC" });

        using var response = await _client.SendAsync(request);

        response.StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task UpdatePerson_RequiresBothContactAndPersonPermissionsBeforeDispatch()
    {
        var callsBefore = _factory.DispatchState.Calls;
        using var request = AuthenticatedRequest(
            HttpMethod.Put,
            "/api/v1/Contacts/people/opaque-encrypted-person-id",
            "contacts.update"
        );
        request.Content = JsonContent.Create(new { fullName = "مريم" });

        using var response = await _client.SendAsync(request);

        response.StatusCode.Should().Be(HttpStatusCode.Forbidden);
        _factory.DispatchState.Calls.Should().Be(callsBefore);
    }

    [Fact]
    public async Task UpdatePerson_WithBothPermissionsDispatchesCanonicalCommand()
    {
        var encryptedContactId = _factory
            .Services.GetRequiredService<IIdEncryptionService>()
            .Encrypt(PersonContactId);
        using var request = AuthenticatedRequest(
            HttpMethod.Put,
            $"/api/v1/Contacts/people/{encryptedContactId}",
            "contacts.update",
            "person-profiles.update"
        );
        request.Headers.Add("X-Test-Dispatch", "person-update");
        request.Content = JsonContent.Create(
            new
            {
                fullName = "مريم أحمد",
                displayName = "Mariam",
                givenName = "مريم",
                familyName = "أحمد",
                rowVersion = new byte[16],
            }
        );

        using var response = await _client.SendAsync(request);

        response.StatusCode.Should().Be(HttpStatusCode.NoContent);
        var command = Assert.IsType<UpdatePersonCommand>(_factory.DispatchState.LastCommand);
        command.ContactId.Should().Be(PersonContactId);
        command.FullName.Should().Be("مريم أحمد");
        command.DisplayName.Should().Be("Mariam");
        command.GivenName.Should().Be("مريم");
        command.FamilyName.Should().Be("أحمد");
    }

    [Fact]
    public async Task ProfileRead_RequiresContactViewPermissionBeforeDispatch()
    {
        using var request = AuthenticatedRequest(
            HttpMethod.Get,
            "/api/v1/Contacts/opaque-encrypted-id/profile"
        );

        using var response = await _client.SendAsync(request);

        response.StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task PersonLookup_RequiresSubtypeViewPermissionBeforeDispatch()
    {
        using var request = AuthenticatedRequest(
            HttpMethod.Get,
            "/api/v1/Contacts/people/lookup",
            "contacts.view"
        );

        using var response = await _client.SendAsync(request);

        response.StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task OrganizationLookup_RequiresSubtypeViewPermissionBeforeDispatch()
    {
        using var request = AuthenticatedRequest(
            HttpMethod.Get,
            "/api/v1/Contacts/organizations/lookup",
            "contacts.view"
        );

        using var response = await _client.SendAsync(request);

        response.StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task PersonLookup_WithBothPermissionsReturnsEncryptedCanonicalContactProjection()
    {
        using var request = AuthenticatedRequest(
            HttpMethod.Get,
            "/api/v1/Contacts/people/lookup?page=1&pageSize=10&search=Mariam",
            "contacts.view",
            "person-profiles.view"
        );
        request.Headers.Add("X-Test-Dispatch", "contact-person-lookup");
        request.Headers.Add("X-Test-Tenant-Id", Guid.NewGuid().ToString());

        using var response = await _client.SendAsync(request);
        var body = await response.Content.ReadAsStringAsync();

        response.StatusCode.Should().Be(HttpStatusCode.OK, body);
        using var json = System.Text.Json.JsonDocument.Parse(body);
        var item = json.RootElement.GetProperty("items")[0];
        item.GetProperty("id").GetString().Should().Be("encrypted-canonical-contact-id");
        item.GetProperty("type").GetString().Should().Be("Person");
        item.GetProperty("fullName").GetString().Should().Be("Mariam");
        item.TryGetProperty("dateOfBirth", out _).Should().BeFalse();
        item.TryGetProperty("isMinor", out _).Should().BeFalse();
        item.TryGetProperty("contactId", out _).Should().BeFalse();
    }

    [Fact]
    public async Task OrganizationLookup_WithBothPermissionsReturnsLegalNameAndEncryptedCanonicalId()
    {
        using var request = AuthenticatedRequest(
            HttpMethod.Get,
            "/api/v1/Contacts/organizations/lookup?page=1&pageSize=10&search=Northstar",
            "contacts.view",
            "organization-profiles.view"
        );
        request.Headers.Add("X-Test-Dispatch", "contact-organization-lookup");
        request.Headers.Add("X-Test-Tenant-Id", Guid.NewGuid().ToString());

        using var response = await _client.SendAsync(request);
        var body = await response.Content.ReadAsStringAsync();

        response.StatusCode.Should().Be(HttpStatusCode.OK, body);
        using var json = System.Text.Json.JsonDocument.Parse(body);
        var item = json.RootElement.GetProperty("items")[0];
        item.GetProperty("id").GetString().Should().Be("encrypted-canonical-contact-id");
        item.GetProperty("type").GetString().Should().Be("Organization");
        item.GetProperty("legalName").GetString().Should().Be("Northstar Holdings LLC");
        item.TryGetProperty("taxId", out _).Should().BeFalse();
    }

    [Fact]
    public async Task RelationshipCreate_ConsumesEncryptedCanonicalContactIds()
    {
        var ids = _factory.Services.GetRequiredService<IIdEncryptionService>();
        var sourceId = Guid.NewGuid();
        var targetId = Guid.NewGuid();
        var sourceToken = ids.Encrypt(sourceId);
        var targetToken = ids.Encrypt(targetId);
        using var request = AuthenticatedRequest(
            HttpMethod.Post,
            "/api/v1/contact-relationships",
            "contact-relationships.create"
        );
        request.Headers.Add("X-Test-Dispatch", "relationship-create");
        request.Headers.Add("X-Test-Tenant-Id", Guid.NewGuid().ToString());
        request.Content = JsonContent.Create(
            new
            {
                sourceContactId = sourceToken,
                targetContactId = targetToken,
                relationshipType = "Guardian",
                validFrom = DateTime.UtcNow,
            }
        );

        using var response = await _client.SendAsync(request);
        var body = await response.Content.ReadAsStringAsync();

        response.StatusCode.Should().Be(HttpStatusCode.Created, "response body: {0}", body);
        using var json = System.Text.Json.JsonDocument.Parse(body);
        ids.TryDecrypt(json.RootElement.GetProperty("id").GetString()!).Should().Be(RelationshipId);
        var command = Assert.IsType<CreateContactRelationshipCommand>(
            _factory.DispatchState.LastCommand
        );
        command.SourceContactId.Should().Be(sourceId);
        command.TargetContactId.Should().Be(targetId);
    }

    [Fact]
    public async Task ContactPointCreate_ConsumesEncryptedCanonicalContactId()
    {
        var ids = _factory.Services.GetRequiredService<IIdEncryptionService>();
        var contactId = Guid.NewGuid();
        using var request = AuthenticatedRequest(
            HttpMethod.Post,
            "/api/v1/contact-points",
            "contact-points.create"
        );
        request.Headers.Add("X-Test-Dispatch", "contactpoint-create");
        request.Headers.Add("X-Test-Tenant-Id", Guid.NewGuid().ToString());
        request.Headers.Add("Idempotency-Key", "contactpoint-http-key");
        request.Content = JsonContent.Create(
            new
            {
                contactId = ids.Encrypt(contactId),
                type = "Email",
                value = "mariam@example.test",
                isPrimary = true,
            }
        );

        using var response = await _client.SendAsync(request);
        var body = await response.Content.ReadAsStringAsync();

        Assert.True(
            response.StatusCode == HttpStatusCode.Created,
            $"Expected 201 Created, got {(int)response.StatusCode}: {body}"
        );
        using var json = System.Text.Json.JsonDocument.Parse(body);
        var encryptedContactPointId = json.RootElement.GetProperty("id").GetString();
        encryptedContactPointId.Should().NotBeNullOrWhiteSpace();
        ids.TryDecrypt(encryptedContactPointId).Should().Be(ContactPointId);
        var command = Assert.IsType<CreateContactPointCommand>(_factory.DispatchState.LastCommand);
        command.ContactId.Should().Be(contactId);
        command.Value.Should().Be("mariam@example.test");
        command.IdempotencyKey.Should().Be("contactpoint-http-key");
    }

    [Fact]
    public async Task ContactPointRouteIds_AreDecryptedAtControllerBoundaryBeforeDispatch()
    {
        var ids = _factory.Services.GetRequiredService<IIdEncryptionService>();
        var contactPointId = Guid.NewGuid();
        var encryptedId = ids.Encrypt(contactPointId);
        var contactId = Guid.NewGuid();

        using (
            var get = AuthenticatedRequest(
                HttpMethod.Get,
                $"/api/v1/contact-points/{encryptedId}",
                "contact-points.view"
            )
        )
        {
            get.Headers.Add("X-Test-Dispatch", "contactpoint-get");
            get.Headers.Add("X-Test-Tenant-Id", Guid.NewGuid().ToString());
            using var response = await _client.SendAsync(get);
            response.StatusCode.Should().Be(HttpStatusCode.NotFound);
            Assert
                .IsType<GetContactPointByIdQuery>(_factory.DispatchState.LastCommand)
                .Id.Should()
                .Be(contactPointId);
        }

        using (
            var update = AuthenticatedRequest(
                HttpMethod.Put,
                $"/api/v1/contact-points/{encryptedId}",
                "contact-points.update"
            )
        )
        {
            update.Headers.Add("X-Test-Dispatch", "contactpoint-update");
            update.Headers.Add("X-Test-Tenant-Id", Guid.NewGuid().ToString());
            update.Content = JsonContent.Create(
                new
                {
                    contactId = ids.Encrypt(contactId),
                    type = "Email",
                    value = "person@example.test",
                    isPrimary = false,
                }
            );
            using var response = await _client.SendAsync(update);
            response.StatusCode.Should().Be(HttpStatusCode.NoContent);
            Assert
                .IsType<UpdateContactPointCommand>(_factory.DispatchState.LastCommand)
                .Id.Should()
                .Be(contactPointId);
        }

        using (
            var delete = AuthenticatedRequest(
                HttpMethod.Delete,
                $"/api/v1/contact-points/{encryptedId}",
                "contact-points.delete"
            )
        )
        {
            delete.Headers.Add("X-Test-Dispatch", "contactpoint-delete");
            delete.Headers.Add("X-Test-Tenant-Id", Guid.NewGuid().ToString());
            using var response = await _client.SendAsync(delete);
            response.StatusCode.Should().Be(HttpStatusCode.NoContent);
            Assert
                .IsType<DeleteContactPointCommand>(_factory.DispatchState.LastCommand)
                .Id.Should()
                .Be(contactPointId);
        }
    }

    [Theory]
    [InlineData("GET", "contact-points.view")]
    [InlineData("PUT", "contact-points.update")]
    [InlineData("DELETE", "contact-points.delete")]
    public async Task ContactPointRouteIds_RejectMalformedOrRawGuidBeforeDispatch(
        string method,
        string permission
    )
    {
        foreach (
            var routeId in new[]
            {
                "not-an-encrypted-id",
                Guid.NewGuid().ToString(),
                new string('x', 129),
            }
        )
        {
            var callsBefore = _factory.DispatchState.Calls;
            using var request = AuthenticatedRequest(
                new HttpMethod(method),
                $"/api/v1/contact-points/{routeId}",
                permission
            );
            request.Headers.Add("X-Test-Dispatch", "contactpoint-invalid-id");
            request.Headers.Add("X-Test-Tenant-Id", Guid.NewGuid().ToString());
            if (method == "PUT")
            {
                var ids = _factory.Services.GetRequiredService<IIdEncryptionService>();
                request.Content = JsonContent.Create(
                    new
                    {
                        contactId = ids.Encrypt(Guid.NewGuid()),
                        type = "Email",
                        value = "person@example.test",
                        isPrimary = false,
                    }
                );
            }

            using var response = await _client.SendAsync(request);
            var body = await response.Content.ReadAsStringAsync();
            response.StatusCode.Should().Be(HttpStatusCode.BadRequest, body);
            body.Should().Contain("Invalid encrypted Guid ID.");
            _factory.DispatchState.Calls.Should().Be(callsBefore);
        }
    }

    [Fact]
    public async Task ContactPointQueryContactId_RejectsMalformedRawOrOversizedBeforeDispatch()
    {
        foreach (
            var contactId in new[]
            {
                "not-an-encrypted-id",
                Guid.NewGuid().ToString(),
                new string('x', 129),
            }
        )
        {
            var callsBefore = _factory.DispatchState.Calls;
            using var request = AuthenticatedRequest(
                HttpMethod.Get,
                $"/api/v1/contact-points?contactId={Uri.EscapeDataString(contactId)}",
                "contact-points.view"
            );
            request.Headers.Add("X-Test-Dispatch", "contactpoint-invalid-query");
            request.Headers.Add("X-Test-Tenant-Id", Guid.NewGuid().ToString());

            using var response = await _client.SendAsync(request);
            var body = await response.Content.ReadAsStringAsync();
            response.StatusCode.Should().Be(HttpStatusCode.BadRequest, body);
            body.Should().Contain("Invalid encrypted Guid ID.");
            _factory.DispatchState.Calls.Should().Be(callsBefore);
        }
    }

    [Fact]
    public async Task ContactPointCreate_RequiresCreatePermissionBeforeDispatch()
    {
        var callCountBefore = _factory.DispatchState.Calls;
        using var request = AuthenticatedRequest(HttpMethod.Post, "/api/v1/contact-points");
        request.Headers.Add("X-Test-Dispatch", "contactpoint-create");
        request.Headers.Add("X-Test-Tenant-Id", Guid.NewGuid().ToString());
        request.Content = JsonContent.Create(
            new
            {
                contactId = "opaque-token-not-dispatched",
                type = "Email",
                value = "mariam@example.test",
                isPrimary = true,
            }
        );

        using var response = await _client.SendAsync(request);

        response.StatusCode.Should().Be(HttpStatusCode.Forbidden);
        _factory.DispatchState.Calls.Should().Be(callCountBefore);
    }

    [Fact]
    public async Task ContactPointCreate_RejectsRawDatabaseContactGuidBeforeDispatch()
    {
        var callCountBefore = _factory.DispatchState.Calls;
        var rawContactId = Guid.NewGuid().ToString();
        _factory
            .Services.GetRequiredService<IIdEncryptionService>()
            .TryDecrypt(rawContactId)
            .Should()
            .BeNull();
        using var request = AuthenticatedRequest(
            HttpMethod.Post,
            "/api/v1/contact-points",
            "contact-points.create"
        );
        request.Headers.Add("X-Test-Dispatch", "contactpoint-create");
        request.Headers.Add("X-Test-Tenant-Id", Guid.NewGuid().ToString());
        request.Content = JsonContent.Create(
            new
            {
                contactId = rawContactId,
                type = "Phone",
                value = "+201001234567",
                isPrimary = true,
            }
        );

        using var response = await _client.SendAsync(request);
        var body = await response.Content.ReadAsStringAsync();

        response.StatusCode.Should().Be(HttpStatusCode.NotFound, body);
        _factory.DispatchState.Calls.Should().Be(callCountBefore);
    }

    [Fact]
    public async Task ContactChildAndMergeCreateRoutes_RejectRawDatabaseContactGuidsBeforeDispatch()
    {
        var rawContactId = Guid.NewGuid().ToString();
        var cases = new (string Path, string Permission, object Body)[]
        {
            (
                "/api/v1/person-profiles",
                "person-profiles.create",
                new
                {
                    contactId = rawContactId,
                    firstName = "Test",
                    lastName = "Person",
                }
            ),
            (
                "/api/v1/organization-profiles",
                "organization-profiles.create",
                new { contactId = rawContactId, legalName = "Test Organization" }
            ),
            (
                "/api/v1/contact-roles",
                "contact-roles.create",
                new
                {
                    contactId = rawContactId,
                    roleType = "Customer",
                    validFrom = DateTime.UtcNow,
                }
            ),
            (
                "/api/v1/merge-candidates",
                "merge-candidates.create",
                new
                {
                    primaryContactId = rawContactId,
                    duplicateContactId = Guid.NewGuid().ToString(),
                    status = "Pending",
                    matchScore = 0.5m,
                }
            ),
        };

        foreach (var testCase in cases)
        {
            var callCountBefore = _factory.DispatchState.Calls;
            using var request = AuthenticatedRequest(
                HttpMethod.Post,
                testCase.Path,
                testCase.Permission
            );
            request.Headers.Add("X-Test-Tenant-Id", Guid.NewGuid().ToString());
            request.Content = JsonContent.Create(testCase.Body);

            using var response = await _client.SendAsync(request);

            var responseBody = await response.Content.ReadAsStringAsync();
            response
                .StatusCode.Should()
                .Be(
                    HttpStatusCode.NotFound,
                    $"{testCase.Path} must reject raw Contact GUIDs before dispatch. Body: {responseBody}"
                );
            _factory.DispatchState.Calls.Should().Be(callCountBefore);
        }
    }

    [Fact]
    public async Task RelationshipCreate_RejectsRawDatabaseContactGuids()
    {
        using var request = AuthenticatedRequest(
            HttpMethod.Post,
            "/api/v1/contact-relationships",
            "contact-relationships.create"
        );
        request.Headers.Add("X-Test-Dispatch", "relationship-create");
        request.Headers.Add("X-Test-Tenant-Id", Guid.NewGuid().ToString());
        request.Content = JsonContent.Create(
            new
            {
                sourceContactId = Guid.NewGuid(),
                targetContactId = Guid.NewGuid(),
                relationshipType = "Guardian",
                validFrom = DateTime.UtcNow,
            }
        );

        using var response = await _client.SendAsync(request);
        var body = await response.Content.ReadAsStringAsync();

        response.StatusCode.Should().Be(HttpStatusCode.NotFound, body);
    }

    [Fact]
    public async Task PersonDetail_RequiresContactPeopleViewPermission()
    {
        using var request = AuthenticatedRequest(
            HttpMethod.Get,
            $"/api/v1/person-profiles/{_factory.Services.GetRequiredService<IIdEncryptionService>().Encrypt(PersonContactId)}"
        );

        using var response = await _client.SendAsync(request);

        response.StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task PersonDetail_RejectsUnauthenticatedReader()
    {
        using var request = new HttpRequestMessage(
            HttpMethod.Get,
            $"/api/v1/person-profiles/{_factory.Services.GetRequiredService<IIdEncryptionService>().Encrypt(PersonContactId)}"
        );

        using var response = await _client.SendAsync(request);

        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task ContactsList_RejectsCustomerAccountPrincipalWithForbidden()
    {
        var callsBefore = _factory.DispatchState.Calls;
        using var request = AuthenticatedRequest(
            HttpMethod.Get,
            "/api/v1/contacts",
            "contacts.view"
        );
        request.Headers.Add("X-Test-Principal-Type", AccountPrincipalTypes.CustomerAccount);
        request.Headers.Add("X-Test-Tenant-Id", Guid.NewGuid().ToString());

        using var response = await _client.SendAsync(request);

        response.StatusCode.Should().Be(HttpStatusCode.Forbidden);
        _factory.DispatchState.Calls.Should().Be(callsBefore);
    }

    [Fact]
    public async Task PersonDetail_AuthorizedUnrestrictedReaderGetsEncryptedContactIdWithoutLegacyAlias()
    {
        using var request = PersonDetailRequest("person-response", "person-profiles.view");

        using var response = await _client.SendAsync(request);
        var body = await response.Content.ReadAsStringAsync();

        response.StatusCode.Should().Be(HttpStatusCode.OK, body);
        using var json = System.Text.Json.JsonDocument.Parse(body);
        var person = json.RootElement;
        person.GetProperty("id").GetString().Should().Be(EncryptedPersonId);
        person.GetProperty("contactId").GetString().Should().Be(CanonicalContactId);
        person.TryGetProperty("encryptedContactId", out _).Should().BeFalse();
        person
            .GetProperty("dateOfBirth")
            .GetDateTime()
            .Should()
            .Be(new DateTime(2010, 1, 2, 0, 0, 0, DateTimeKind.Utc));
        person.GetProperty("isMinor").GetBoolean().Should().BeTrue();
    }

    [Fact]
    public async Task PersonDetail_RestrictedReaderGetsNullForRawContactIdDateOfBirthAndIsMinor()
    {
        using var request = PersonDetailRequest("person-response", "person-profiles.view");
        request.Headers.Add("X-Test-Restricted-Fields", "ContactId,DateOfBirth,IsMinor");

        using var response = await _client.SendAsync(request);
        var body = await response.Content.ReadAsStringAsync();

        response.StatusCode.Should().Be(HttpStatusCode.OK, body);
        using var json = System.Text.Json.JsonDocument.Parse(body);
        var person = json.RootElement;
        person.GetProperty("contactId").ValueKind.Should().Be(System.Text.Json.JsonValueKind.Null);
        person
            .GetProperty("dateOfBirth")
            .ValueKind.Should()
            .Be(System.Text.Json.JsonValueKind.Null);
        person.GetProperty("isMinor").ValueKind.Should().Be(System.Text.Json.JsonValueKind.Null);
        person.TryGetProperty("encryptedContactId", out _).Should().BeFalse();
    }

    [Fact]
    public async Task ContactPointDetail_RestrictedReaderGetsNullContactValue()
    {
        var ids = _factory.Services.GetRequiredService<IIdEncryptionService>();
        using var request = AuthenticatedRequest(
            HttpMethod.Get,
            $"/api/v1/contact-points/{ids.Encrypt(Guid.NewGuid())}",
            "contact-points.view"
        );
        request.Headers.Add("X-Test-Dispatch", "contactpoint-response");
        request.Headers.Add("X-Test-Tenant-Id", Guid.NewGuid().ToString());
        request.Headers.Add("X-Test-Restricted-Resource", "contact-points");
        request.Headers.Add("X-Test-Restricted-Fields", "Value");

        using var response = await _client.SendAsync(request);
        var body = await response.Content.ReadAsStringAsync();

        response.StatusCode.Should().Be(HttpStatusCode.OK, body);
        using var json = System.Text.Json.JsonDocument.Parse(body);
        json.RootElement.GetProperty("value")
            .ValueKind.Should()
            .Be(System.Text.Json.JsonValueKind.Null);
    }

    [Fact]
    public async Task PersonDetail_ForeignTenantIsNotFound()
    {
        using var request = PersonDetailRequest("foreign-person", "person-profiles.view");

        using var response = await _client.SendAsync(request);
        var body = await response.Content.ReadAsStringAsync();

        response.StatusCode.Should().Be(HttpStatusCode.NotFound, body);
        using var json = System.Text.Json.JsonDocument.Parse(body);
        json.RootElement.GetProperty("errorCode").GetString().Should().Be(ErrorCodes.NotFound);
    }

    [Fact]
    public async Task CreatePerson_QuotaBusinessErrorUsesValidationHttpStatus()
    {
        using var request = AuthenticatedRequest(
            HttpMethod.Post,
            "/api/v1/Contacts/people",
            "contacts.create",
            "person-profiles.create"
        );
        request.Headers.Add("X-Test-Dispatch", "quota-error");
        request.Headers.Add("X-Test-Tenant-Id", Guid.NewGuid().ToString());
        request.Headers.Add("Idempotency-Key", "quota-http-key");
        request.Content = JsonContent.Create(new { fullName = "Mariam" });

        using var response = await _client.SendAsync(request);
        var bodyText = await response.Content.ReadAsStringAsync();

        response.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity, bodyText);
        using var body = System.Text.Json.JsonDocument.Parse(bodyText);
        body.RootElement.GetProperty("statusCode").GetInt32().Should().Be(422);
        body.RootElement.GetProperty("errorCode").GetString().Should().Be(ErrorCodes.QuotaExceeded);
    }

    [Fact]
    public async Task GetProfile_ReturnsSafePersonProjectionWithoutSensitiveFacts()
    {
        using var request = AuthenticatedRequest(
            HttpMethod.Get,
            $"/api/v1/Contacts/{_factory.Services.GetRequiredService<IIdEncryptionService>().Encrypt(PersonContactId)}/profile",
            "contacts.view"
        );
        request.Headers.Add("X-Test-Dispatch", "person-profile");
        request.Headers.Add("X-Test-Tenant-Id", Guid.NewGuid().ToString());

        using var response = await _client.SendAsync(request);
        var body = await response.Content.ReadAsStringAsync();
        response.StatusCode.Should().Be(HttpStatusCode.OK, "response body: {0}", body);
        var json = System.Text.Json.JsonDocument.Parse(body).RootElement;
        json.GetProperty("type").GetString().Should().Be("Person");
        json.GetProperty("displayName").GetString().Should().Be("Mariam");
        json.GetProperty("fullName").GetString().Should().Be("مريم");
        json.TryGetProperty("dateOfBirth", out _).Should().BeFalse();
        json.TryGetProperty("isMinor", out _).Should().BeFalse();
        json.TryGetProperty("contactId", out _).Should().BeFalse();
    }

    private HttpRequestMessage PersonDetailRequest(string dispatch, params string[] permissions)
    {
        var request = AuthenticatedRequest(
            HttpMethod.Get,
            $"/api/v1/person-profiles/{_factory.Services.GetRequiredService<IIdEncryptionService>().Encrypt(PersonContactId)}",
            permissions
        );
        request.Headers.Add("X-Test-Dispatch", dispatch);
        request.Headers.Add("X-Test-Tenant-Id", Guid.NewGuid().ToString());
        return request;
    }

    private static HttpRequestMessage AuthenticatedRequest(
        HttpMethod method,
        string path,
        params string[] permissions
    )
    {
        var request = new HttpRequestMessage(method, path);
        request.Headers.Authorization = new AuthenticationHeaderValue(
            "Bearer",
            "test-access-token"
        );
        request.Headers.Add("X-Test-Authenticated", "true");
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

    public sealed class ContactAuthorizationWebApplicationFactory : WebApplicationFactory<Program>
    {
        internal ContactHttpDispatchState DispatchState { get; } = new();

        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            builder.UseEnvironment("Development");
            builder.UseSetting("BackgroundJobs:Enabled", "false");
            builder.UseSetting("AstraFlow:Diagnostics:FailOnError", "false");
            builder.UseSetting(
                "Jwt:Secret",
                Convert.ToBase64String(RandomNumberGenerator.GetBytes(32))
            );
            builder.UseSetting(
                "Csrf:Secret",
                Convert.ToBase64String(RandomNumberGenerator.GetBytes(32))
            );
            builder.UseSetting(
                "IdEncryption:Key",
                Convert.ToBase64String(RandomNumberGenerator.GetBytes(32))
            );
            builder.UseSetting(
                "Encryption:Key",
                Convert.ToBase64String(RandomNumberGenerator.GetBytes(32))
            );
            builder.UseSetting(
                "FieldEncryption:MasterKey",
                Convert.ToBase64String(RandomNumberGenerator.GetBytes(32))
            );
            builder.ConfigureTestServices(services =>
            {
                services.RemoveAll<IHostedService>();
                services.RemoveAll<ISender>();
                services.RemoveAll<IUserPermissionCache>();
                services.RemoveAll<IFeatureChecker>();
                services.RemoveAll<IAuditService>();

                services.AddSingleton(DispatchState);
                services.AddSingleton<ContactHttpUnusedSender>();
                services.AddScoped<ISender>(sp => sp.GetRequiredService<ContactHttpUnusedSender>());
                services.AddScoped<IUserPermissionCache, ContactHttpPermissionCache>();
                services.AddSingleton<IFeatureChecker, ContactHttpAllowAllFeatureChecker>();
                services.AddSingleton<IAuditService, ContactHttpNullAuditService>();

                services
                    .AddAuthentication(options =>
                    {
                        options.DefaultAuthenticateScheme =
                            ContactHttpAuthenticationHandler.SchemeName;
                        options.DefaultChallengeScheme =
                            ContactHttpAuthenticationHandler.SchemeName;
                    })
                    .AddScheme<AuthenticationSchemeOptions, ContactHttpAuthenticationHandler>(
                        ContactHttpAuthenticationHandler.SchemeName,
                        _ => { }
                    );
            });
        }
    }

    internal sealed class ContactHttpDispatchState
    {
        public int Calls;
        public object? LastCommand;
        public object? LastTypedCommand;
        public Guid CreatedContactId;
    }

    private sealed class ContactHttpAuthenticationHandler(
        IOptionsMonitor<AuthenticationSchemeOptions> options,
        ILoggerFactory logger,
        UrlEncoder encoder
    ) : AuthenticationHandler<AuthenticationSchemeOptions>(options, logger, encoder)
    {
        public const string SchemeName = "ContactHttpAuthorizationTest";

        protected override Task<AuthenticateResult> HandleAuthenticateAsync()
        {
            if (Request.Headers["X-Test-Authenticated"] != "true")
            {
                return Task.FromResult(AuthenticateResult.NoResult());
            }

            var principalType = Request.Headers["X-Test-Principal-Type"].FirstOrDefault();
            if (string.IsNullOrWhiteSpace(principalType))
            {
                principalType = AccountPrincipalTypes.User;
            }
            var isOperationalUser = string.Equals(
                principalType,
                AccountPrincipalTypes.User,
                StringComparison.Ordinal
            );

            var claims = new List<Claim>
            {
                new(ClaimTypes.NameIdentifier, "bc0e6c0f-5151-44a5-a05d-9876f0b0b152"),
                new(ClaimTypes.Name, "contact-http-test"),
                new(AccountPrincipalTypes.ClaimName, principalType),
                new("operational_user", isOperationalUser ? "true" : "false"),
            };

            var tenantId = Request.Headers["X-Test-Tenant-Id"].FirstOrDefault();
            if (!string.IsNullOrWhiteSpace(tenantId))
            {
                claims.Add(new Claim("tenantId", tenantId));
            }

            return Task.FromResult(
                AuthenticateResult.Success(
                    new AuthenticationTicket(
                        new ClaimsPrincipal(new ClaimsIdentity(claims, SchemeName)),
                        SchemeName
                    )
                )
            );
        }
    }

    private sealed class ContactHttpPermissionCache(IHttpContextAccessor accessor)
        : IUserPermissionCache
    {
        public Task<HashSet<string>> GetPermissionsAsync(
            Guid userId,
            CancellationToken ct = default
        )
        {
            var raw = accessor.HttpContext?.Request.Headers["X-Test-Permissions"].ToString();
            var permissions = string.IsNullOrWhiteSpace(raw)
                ? []
                : raw.Split(
                    ',',
                    StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries
                );
            return Task.FromResult(permissions.ToHashSet(StringComparer.Ordinal));
        }

        public bool TryGetCachedPermissions(Guid userId, out HashSet<string>? permissions)
        {
            var raw = accessor.HttpContext?.Request.Headers["X-Test-Permissions"].ToString();
            var parsed = string.IsNullOrWhiteSpace(raw)
                ? []
                : raw.Split(
                    ',',
                    StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries
                );
            permissions = parsed.ToHashSet(StringComparer.Ordinal);
            return true;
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
            var resource = accessor
                .HttpContext?.Request.Headers["X-Test-Restricted-Resource"]
                .ToString();
            if (string.IsNullOrWhiteSpace(resource))
            {
                resource = "person-profiles";
            }
            var fields = string.IsNullOrWhiteSpace(raw)
                ? []
                : raw.Split(
                    ',',
                    StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries
                );
            IReadOnlyDictionary<string, List<string>> restrictions =
                fields.Length == 0
                    ? new Dictionary<string, List<string>>()
                    : new Dictionary<string, List<string>> { [resource] = fields.ToList() };
            return Task.FromResult(restrictions);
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

    private sealed class ContactHttpUnusedSender(
        ContactHttpDispatchState state,
        IHttpContextAccessor accessor,
        IIdEncryptionService idEncryption
    ) : ISender
    {
        public Task<TResponse> Send<TResponse>(
            IRequest<TResponse> request,
            CancellationToken cancellationToken
        )
        {
            var wireDispatch = TryDispatchWireCommand(request, cancellationToken);
            if (wireDispatch is not null)
            {
                return wireDispatch;
            }

            Interlocked.Increment(ref state.Calls);
            var testDispatch = accessor.HttpContext?.Request.Headers["X-Test-Dispatch"].ToString();
            if (testDispatch == "quota-error" && request is CreatePersonCommand)
            {
                var error = Error.Validation(ErrorCodes.QuotaExceeded, "quota fixture");
                return Task.FromResult((TResponse)(object)Result.Failure<Guid>(error));
            }

            if (testDispatch == "person-create" && request is CreatePersonCommand personCreate)
            {
                state.LastCommand = personCreate;
                state.CreatedContactId = Guid.NewGuid();
                return Task.FromResult((TResponse)(object)Result.Success(state.CreatedContactId));
            }

            if (testDispatch == "person-update" && request is UpdatePersonCommand personUpdate)
            {
                state.LastCommand = personUpdate;
                return Task.FromResult((TResponse)(object)Result.Success());
            }

            if (
                testDispatch == "legacy-contact-create"
                && request is CreateContactCommand legacyCreate
            )
            {
                state.LastCommand = legacyCreate;
                state.CreatedContactId = Guid.NewGuid();
                return DispatchLegacyCreate<TResponse>(legacyCreate, cancellationToken);
            }

            if (
                testDispatch == "legacy-contact-create"
                && request is CreatePersonCommand legacyPerson
            )
            {
                state.LastTypedCommand = legacyPerson;
                return Task.FromResult((TResponse)(object)Result.Success(state.CreatedContactId));
            }

            if (
                testDispatch == "legacy-contact-create"
                && request is CreateOrganizationCommand legacyOrganization
            )
            {
                state.LastTypedCommand = legacyOrganization;
                return Task.FromResult((TResponse)(object)Result.Success(state.CreatedContactId));
            }

            if (
                testDispatch == "relationship-create"
                && request is CreateContactRelationshipCommand relationship
            )
            {
                state.LastCommand = relationship;
                return Task.FromResult((TResponse)(object)Result.Success(RelationshipId));
            }

            if (
                testDispatch == "contactpoint-create"
                && request is CreateContactPointCommand contactPoint
            )
            {
                state.LastCommand = contactPoint;
                return Task.FromResult((TResponse)(object)Result.Success(ContactPointId));
            }

            if (
                testDispatch == "contactpoint-get"
                && request is GetContactPointByIdQuery getContactPoint
            )
            {
                state.LastCommand = getContactPoint;
                return Task.FromResult(
                    (TResponse)
                        (object)
                            Result.Failure<ContactPointResponse>(
                                Error.NotFound(ErrorCodes.NotFound, "Contact point was not found.")
                            )
                );
            }

            if (
                testDispatch == "contactpoint-response"
                && request is GetContactPointByIdQuery contactPointQuery
            )
            {
                state.LastCommand = contactPointQuery;
                return Task.FromResult(
                    (TResponse)
                        (object)
                            Result.Success(
                                new ContactPointResponse(
                                    "encrypted-contact-point-id",
                                    "encrypted-contact-id",
                                    "Email",
                                    "private@example.test",
                                    true,
                                    DateTime.UtcNow,
                                    null
                                )
                            )
                );
            }

            if (
                testDispatch == "contactpoint-update"
                && request is UpdateContactPointCommand updateContactPoint
            )
            {
                state.LastCommand = updateContactPoint;
                return Task.FromResult((TResponse)(object)Result.Success());
            }

            if (
                testDispatch == "contactpoint-delete"
                && request is DeleteContactPointCommand deleteContactPoint
            )
            {
                state.LastCommand = deleteContactPoint;
                return Task.FromResult((TResponse)(object)Result.Success());
            }

            if (testDispatch == "person-response" && request is GetPersonProfileByIdQuery)
            {
                var personResponse = new PersonProfileResponse(
                    EncryptedPersonId,
                    CanonicalContactId,
                    "Mariam",
                    null,
                    new DateTime(2010, 1, 2, 0, 0, 0, DateTimeKind.Utc),
                    true,
                    DateTime.UtcNow,
                    null,
                    "مريم",
                    "مريم",
                    null,
                    null
                );
                return Task.FromResult((TResponse)(object)Result.Success(personResponse));
            }

            if (testDispatch == "foreign-person" && request is GetPersonProfileByIdQuery)
            {
                return Task.FromResult(
                    (TResponse)
                        (object)
                            Result.Failure<PersonProfileResponse>(
                                Error.NotFound(ErrorCodes.NotFound, "Person was not found.")
                            )
                );
            }

            if (testDispatch == "person-profile" && request is GetContactProfileByIdQuery)
            {
                var profile = new ContactProfileResponse(
                    "encrypted-canonical-contact-id",
                    "Person",
                    "Mariam",
                    "مريم",
                    null
                );
                return Task.FromResult((TResponse)(object)Result.Success(profile));
            }

            if (testDispatch == "contact-person-lookup" && request is GetContactLookupQuery)
            {
                var page = new PagedResult<ContactLookupResponse>(
                    [new("encrypted-canonical-contact-id", "Person", "Mariam", "Mariam", null)],
                    1,
                    1,
                    10
                );
                return Task.FromResult((TResponse)(object)Result.Success(page));
            }

            if (testDispatch == "contact-organization-lookup" && request is GetContactLookupQuery)
            {
                var page = new PagedResult<ContactLookupResponse>(
                    [
                        new(
                            "encrypted-canonical-contact-id",
                            "Organization",
                            "Northstar",
                            null,
                            "Northstar Holdings LLC"
                        ),
                    ],
                    1,
                    1,
                    10
                );
                return Task.FromResult((TResponse)(object)Result.Success(page));
            }

            throw new InvalidOperationException(
                "Authorization refusal must prevent mediator dispatch."
            );
        }

        private Task<TResponse>? TryDispatchWireCommand<TResponse>(
            IRequest<TResponse> request,
            CancellationToken ct
        ) =>
            request switch
            {
                OrganizationCreateWireCommand cmd => CastAsync<Result<string>, TResponse>(
                    new OrganizationCreateWireCommandHandler(this, idEncryption).Handle(cmd, ct)
                ),
                PersonCreateWireCommand cmd => CastAsync<Result<string>, TResponse>(
                    new PersonCreateWireCommandHandler(this, idEncryption).Handle(cmd, ct)
                ),
                ContactUpdateWireCommand cmd => CastAsync<Result, TResponse>(
                    new ContactUpdateWireCommandHandler(this, idEncryption).Handle(cmd, ct)
                ),
                PersonProfileCreateWireCommand cmd => CastAsync<Result<string>, TResponse>(
                    new PersonProfileCreateWireCommandHandler(this, idEncryption).Handle(cmd, ct)
                ),
                PersonProfileUpdateWireCommand cmd => CastAsync<Result, TResponse>(
                    new PersonProfileUpdateWireCommandHandler(this, idEncryption).Handle(cmd, ct)
                ),
                OrganizationProfileCreateWireCommand cmd => CastAsync<Result<string>, TResponse>(
                    new OrganizationProfileCreateWireCommandHandler(this, idEncryption).Handle(
                        cmd,
                        ct
                    )
                ),
                OrganizationProfileUpdateWireCommand cmd => CastAsync<Result, TResponse>(
                    new OrganizationProfileUpdateWireCommandHandler(this, idEncryption).Handle(
                        cmd,
                        ct
                    )
                ),
                ContactRoleCreateWireCommand cmd => CastAsync<Result<string>, TResponse>(
                    new ContactRoleCreateWireCommandHandler(this, idEncryption).Handle(cmd, ct)
                ),
                ContactRoleUpdateWireCommand cmd => CastAsync<Result, TResponse>(
                    new ContactRoleUpdateWireCommandHandler(this, idEncryption).Handle(cmd, ct)
                ),
                ContactRelationshipCreateWireCommand cmd => CastAsync<Result<string>, TResponse>(
                    new ContactRelationshipCreateWireCommandHandler(this, idEncryption).Handle(
                        cmd,
                        ct
                    )
                ),
                ContactRelationshipUpdateWireCommand cmd => CastAsync<Result, TResponse>(
                    new ContactRelationshipUpdateWireCommandHandler(this, idEncryption).Handle(
                        cmd,
                        ct
                    )
                ),
                ContactPointCreateWireCommand cmd => CastAsync<Result<string>, TResponse>(
                    new ContactPointCreateWireCommandHandler(this, idEncryption).Handle(cmd, ct)
                ),
                ContactPointUpdateWireCommand cmd => CastAsync<Result, TResponse>(
                    new ContactPointUpdateWireCommandHandler(this, idEncryption).Handle(cmd, ct)
                ),
                MergeCandidateCreateWireCommand cmd => CastAsync<Result<string>, TResponse>(
                    new MergeCandidateCreateWireCommandHandler(this, idEncryption).Handle(cmd, ct)
                ),
                MergeCandidateUpdateWireCommand cmd => CastAsync<Result, TResponse>(
                    new MergeCandidateUpdateWireCommandHandler(this, idEncryption).Handle(cmd, ct)
                ),
                _ => null,
            };

        private static async Task<TResponse> CastAsync<TSource, TResponse>(Task<TSource> task) =>
            (TResponse)(object)(await task)!;

        private async Task<TResponse> DispatchLegacyCreate<TResponse>(
            CreateContactCommand command,
            CancellationToken cancellationToken
        )
        {
            var result = await new CreateContactCommandHandler(this).Handle(
                command,
                cancellationToken
            );
            return (TResponse)(object)result;
        }

        public Task Send(IRequest request, CancellationToken cancellationToken) =>
            throw new InvalidOperationException(
                "Authorization refusal must prevent mediator dispatch."
            );

        public Task<object?> Send(object request, CancellationToken cancellationToken) =>
            throw new InvalidOperationException(
                "Authorization refusal must prevent mediator dispatch."
            );
    }

    private sealed class ContactHttpAllowAllFeatureChecker : IFeatureChecker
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
        ) => Task.FromResult(-1);

        public Task<int> GetTenantTierLevelAsync(Guid tenantId, CancellationToken ct = default) =>
            Task.FromResult(int.MaxValue);
    }

    private sealed class ContactHttpNullAuditService : IAuditService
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

        public Task WriteLogAsync(
            Core.Domain.Entities.AuditLog log,
            CancellationToken ct = default
        ) => Task.CompletedTask;

        public Task WriteLogsAsync(
            IEnumerable<Core.Domain.Entities.AuditLog> logs,
            CancellationToken ct = default
        ) => Task.CompletedTask;
    }
}
