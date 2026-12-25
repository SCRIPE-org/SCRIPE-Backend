using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using API.Controllers.Contacts;
using Contacts.Application.Commands;
using Contacts.Domain.Enums;
using Core.Application.Abstractions;
using Microsoft.AspNetCore.Mvc;
using NSubstitute;

namespace API.UnitTests.Contacts;

/// <summary>
/// Regression tests locking P03 Contacts API contracts:
/// R-01 hyphenated FLS resource keys, R-03 strict 128-char non-GUID ID parser across controllers,
/// ADR-P03-08 retirement of untyped POST /api/v1/contacts, and N2-02-V11 dual-hash receipt replay.
/// </summary>
public sealed class ContactsP03ContractAndDualHashTests
{
    private static readonly HashSet<string> CanonicalResources =
    [
        "contacts",
        "person-profiles",
        "organization-profiles",
        "contact-roles",
        "contact-relationships",
        "contact-points",
        "merge-candidates",
    ];

    [Fact]
    public void All_Contacts_BlanketRestrictedWrite_Commands_Use_Canonical_Hyphenated_Resources()
    {
        var commandTypes = typeof(CreatePersonCommand)
            .Assembly.GetTypes()
            .Where(t =>
                t is { IsClass: true, IsAbstract: false }
                && typeof(IBlanketRestrictedWrite).IsAssignableFrom(t)
            )
            .ToList();

        Assert.NotEmpty(commandTypes);
        foreach (var type in commandTypes)
        {
            var prop = type.GetProperty(nameof(IBlanketRestrictedWrite.RestrictableResource));
            Assert.NotNull(prop);
            var sourceInstance =
                System.Runtime.CompilerServices.RuntimeHelpers.GetUninitializedObject(type);
            var key = (string?)prop!.GetValue(sourceInstance);
            Assert.True(
                key is not null && CanonicalResources.Contains(key),
                $"{type.Name}.RestrictableResource '{key}' must match one of the 7 canonical hyphenated Contacts resources."
            );
        }
    }

    [Fact]
    public void ContactsController_Retires_Untyped_HttpPost_Root_Action()
    {
        var untypedPosts = typeof(ContactsController)
            .GetMethods(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly)
            .Where(m =>
                m.GetCustomAttributes<HttpPostAttribute>()
                    .Any(attr => string.IsNullOrWhiteSpace(attr.Template))
            )
            .Select(m => m.Name)
            .ToList();

        Assert.Empty(untypedPosts);
    }

    [Fact]
    public async Task All_Seven_Contacts_Controllers_Reject_PlaintextGuid_And_Oversized_Tokens()
    {
        var sender = Substitute.For<AstraFlow.Mediator.ISender>();
        var ids = Substitute.For<IIdEncryptionService>();
        var localizer = Substitute.For<Core.Application.Localization.ILocalizer>();
        var rawGuid = Guid.NewGuid().ToString();
        var oversized = new string('A', 129);
        ids.TryDecrypt("empty-token").Returns(Guid.Empty);

        var controllers = new (string Name, Func<string, Task<IActionResult>> GetById)[]
        {
            ("Contacts", id => new ContactsController(sender, ids).GetById(id)),
            ("PersonProfiles", id => new PersonProfilesController(sender, ids).GetById(id)),
            (
                "OrganizationProfiles",
                id => new OrganizationProfilesController(sender, ids).GetById(id)
            ),
            ("ContactRoles", id => new ContactRolesController(sender, ids).GetById(id)),
            (
                "ContactRelationships",
                id => new ContactRelationshipsController(sender, ids).GetById(id)
            ),
            (
                "ContactPoints",
                id => new ContactPointsController(sender, ids, localizer).GetById(id)
            ),
            ("MergeCandidates", id => new MergeCandidatesController(sender, ids).GetById(id)),
        };

        foreach (var (name, getById) in controllers)
        {
            foreach (var bad in new[] { "   ", rawGuid, oversized, "empty-token" })
            {
                var res = Assert.IsType<ObjectResult>(await getById(bad));
                Assert.True(
                    res.StatusCode == 404,
                    $"{name}Controller.GetById must return 404 for rejected token '{bad}'."
                );
            }
        }

        ids.DidNotReceive().TryDecrypt(rawGuid);
        ids.DidNotReceive().TryDecrypt(oversized);
        Assert.Empty(sender.ReceivedCalls());
    }

    [Fact]
    public void CreatePersonCommand_DualHash_Replays_Legacy_And_Canonical_Rejects_Diff()
    {
        var linkedUser = Guid.NewGuid();
        var linkedCustomer = Guid.NewGuid();
        var dob = new DateTime(1995, 5, 1, 0, 0, 0, DateTimeKind.Utc);
        var cmd = new CreatePersonCommand(
            "Omar Farouk",
            "Omar F.",
            "Omar",
            null,
            "Farouk",
            "k-1",
            linkedUser,
            linkedCustomer,
            dob,
            false
        );
        var expectedLegacyHash = Sha256Hex(
            JsonSerializer.Serialize(
                new
                {
                    cmd.FullName,
                    cmd.DisplayName,
                    cmd.GivenName,
                    cmd.MiddleNames,
                    cmd.FamilyName,
                    LinkedAdminId = cmd.LinkedUserId,
                    cmd.LinkedCustomerAccountId,
                    cmd.DateOfBirth,
                    cmd.IsMinor,
                }
            )
        );
        var mutated = cmd with { FullName = "Omar Hassan" };

        Assert.NotEqual(cmd.RequestHash, cmd.LegacyPreCutoverRequestHash);
        Assert.Equal(expectedLegacyHash, cmd.LegacyPreCutoverRequestHash);
        Assert.True(cmd.MatchesReceiptHash(cmd.RequestHash));
        Assert.True(cmd.MatchesReceiptHash(expectedLegacyHash));
        Assert.False(cmd.MatchesReceiptHash(mutated.RequestHash));
        Assert.False(cmd.MatchesReceiptHash(mutated.LegacyPreCutoverRequestHash));
    }

    [Fact]
    public void CreateOrganizationCommand_DualHash_Replays_Legacy_And_Canonical_Rejects_Diff()
    {
        var linkedUser = Guid.NewGuid();
        var linkedCustomer = Guid.NewGuid();
        var cmd = new CreateOrganizationCommand(
            "Al-Ahly SC",
            "Al-Ahly",
            "k-2",
            linkedUser,
            linkedCustomer,
            " TAX-123 "
        );
        var expectedLegacyHash = Sha256Hex(
            JsonSerializer.Serialize(
                new
                {
                    cmd.LegalName,
                    cmd.DisplayName,
                    LinkedAdminId = cmd.LinkedUserId,
                    cmd.LinkedCustomerAccountId,
                    TaxId = "TAX-123",
                }
            )
        );
        var mutated = cmd with { TaxId = "TAX-999" };

        Assert.NotEqual(cmd.RequestHash, cmd.LegacyPreCutoverRequestHash);
        Assert.Equal(expectedLegacyHash, cmd.LegacyPreCutoverRequestHash);
        Assert.True(cmd.MatchesReceiptHash(cmd.RequestHash));
        Assert.True(cmd.MatchesReceiptHash(expectedLegacyHash));
        Assert.False(cmd.MatchesReceiptHash(mutated.RequestHash));
        Assert.False(cmd.MatchesReceiptHash(mutated.LegacyPreCutoverRequestHash));
    }

    [Fact]
    public void CreateContactPointCommand_DualHash_Replays_Legacy_And_Canonical_Rejects_Diff()
    {
        var contactId = Guid.NewGuid();
        var cmd = new CreateContactPointCommand(
            contactId,
            ContactPointType.Email,
            "omar@scripe.test",
            true,
            "k-3"
        );
        var expectedLegacyHash = Sha256Hex(
            JsonSerializer.Serialize(
                new
                {
                    PartyId = cmd.ContactId,
                    cmd.Type,
                    cmd.Value,
                    cmd.IsPrimary,
                }
            )
        );
        var mutated = cmd with { Value = "other@scripe.test" };

        Assert.NotEqual(cmd.RequestHash, cmd.LegacyPreCutoverRequestHash);
        Assert.Equal(expectedLegacyHash, cmd.LegacyPreCutoverRequestHash);
        Assert.True(cmd.MatchesReceiptHash(cmd.RequestHash));
        Assert.True(cmd.MatchesReceiptHash(expectedLegacyHash));
        Assert.False(cmd.MatchesReceiptHash(mutated.RequestHash));
        Assert.False(cmd.MatchesReceiptHash(mutated.LegacyPreCutoverRequestHash));
    }

    private static string Sha256Hex(string payload) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(payload)));
}
