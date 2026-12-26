using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using API.Controllers.Contacts;
using API.Extensions;
using AstraFlow.Mediator;
using Contacts.Application.Commands;
using Contacts.Domain.Enums;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Microsoft.AspNetCore.Mvc;
using NSubstitute;

namespace API.UnitTests.Contacts;

/// <summary>
/// Regression tests locking Contacts API contracts:
/// R-01 hyphenated FLS resource keys, R-03 EncryptedGuidModelBinder route/query binding +
/// ISender-only controllers + strict 128-char Application-layer body ID resolution,
/// ADR-P03-08 retirement of untyped POST /api/v1/contacts, and N2-02-V11 dual-hash receipt replay.
/// </summary>
public sealed class ContactsContractAndDualHashReplayTests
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

    private static readonly Type[] AllContactsControllers =
    [
        typeof(ContactsController),
        typeof(PersonProfilesController),
        typeof(OrganizationProfilesController),
        typeof(ContactRolesController),
        typeof(ContactRelationshipsController),
        typeof(ContactPointsController),
        typeof(MergeCandidatesController),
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
    public void All_Seven_Contacts_Controllers_Inject_Only_ISender_And_Bind_Ids_With_EncryptedGuidModelBinder()
    {
        foreach (var controller in AllContactsControllers)
        {
            var constructors = controller.GetConstructors(
                BindingFlags.Public | BindingFlags.Instance
            );
            var ctor = Assert.Single(constructors);
            var ctorParam = Assert.Single(ctor.GetParameters());
            Assert.Equal(typeof(ISender), ctorParam.ParameterType);

            var fields = controller.GetFields(
                BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Instance
            );
            Assert.DoesNotContain(fields, f => f.FieldType == typeof(IIdEncryptionService));

            var actions = controller
                .GetMethods(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly)
                .Where(m => !m.IsSpecialName && m.GetCustomAttribute<NonActionAttribute>() is null);

            foreach (var action in actions)
            {
                foreach (var param in action.GetParameters())
                {
                    if (param.ParameterType == typeof(Guid) || param.ParameterType == typeof(Guid?))
                    {
                        var binder = param.GetCustomAttribute<ModelBinderAttribute>();
                        Assert.True(
                            binder?.BinderType == typeof(EncryptedGuidModelBinder),
                            $"{controller.Name}.{action.Name} param '{param.Name}' must use [ModelBinder(BinderType = typeof(EncryptedGuidModelBinder))]."
                        );
                    }
                    else if (
                        param.ParameterType == typeof(string)
                        && (
                            string.Equals(param.Name, "id", StringComparison.OrdinalIgnoreCase)
                            || string.Equals(
                                param.Name,
                                "contactId",
                                StringComparison.OrdinalIgnoreCase
                            )
                        )
                    )
                    {
                        Assert.Fail(
                            $"{controller.Name}.{action.Name} param '{param.Name}' must not bind raw string IDs."
                        );
                    }
                }
            }
        }
    }

    [Fact]
    public async Task All_Contacts_Wire_Handlers_Reject_PlaintextGuid_And_Oversized_Tokens_Before_Inner_Dispatch()
    {
        var sender = Substitute.For<ISender>();
        var ids = Substitute.For<IIdEncryptionService>();
        var rawGuid = Guid.NewGuid().ToString();
        var oversized = new string('A', EncryptedGuidModelBinder.MaxEncryptedReferenceLength + 1);
        ids.TryDecrypt("empty-token").Returns(Guid.Empty);

        var handlers = new (string Name, Func<string, Task<Result>> Invoke)[]
        {
            (
                "ContactUpdate",
                async token =>
                    await new ContactUpdateWireCommandHandler(sender, ids).Handle(
                        new ContactUpdateWireCommand(
                            Guid.NewGuid(),
                            ContactType.Person,
                            "Test",
                            token,
                            null
                        ),
                        CancellationToken.None
                    )
            ),
            (
                "PersonProfileCreate",
                async token =>
                    await new PersonProfileCreateWireCommandHandler(sender, ids).Handle(
                        new PersonProfileCreateWireCommand(token, "A", "B", null, false),
                        CancellationToken.None
                    )
            ),
            (
                "OrganizationProfileCreate",
                async token =>
                    await new OrganizationProfileCreateWireCommandHandler(sender, ids).Handle(
                        new OrganizationProfileCreateWireCommand(token, "Org", null),
                        CancellationToken.None
                    )
            ),
            (
                "ContactRoleCreate",
                async token =>
                    await new ContactRoleCreateWireCommandHandler(sender, ids).Handle(
                        new ContactRoleCreateWireCommand(
                            token,
                            ContactRoleType.Payer,
                            DateTime.UtcNow,
                            null
                        ),
                        CancellationToken.None
                    )
            ),
            (
                "ContactRelationshipCreate",
                async token =>
                    await new ContactRelationshipCreateWireCommandHandler(sender, ids).Handle(
                        new ContactRelationshipCreateWireCommand(
                            token,
                            token,
                            ContactRelationshipType.Guardian,
                            DateTime.UtcNow,
                            null
                        ),
                        CancellationToken.None
                    )
            ),
            (
                "ContactPointCreate",
                async token =>
                    await new ContactPointCreateWireCommandHandler(sender, ids).Handle(
                        new ContactPointCreateWireCommand(
                            token,
                            ContactPointType.Email,
                            "test@scripe.test",
                            true
                        ),
                        CancellationToken.None
                    )
            ),
            (
                "MergeCandidateCreate",
                async token =>
                    await new MergeCandidateCreateWireCommandHandler(sender, ids).Handle(
                        new MergeCandidateCreateWireCommand(
                            token,
                            token,
                            MergeCandidateStatus.Pending,
                            50m,
                            null
                        ),
                        CancellationToken.None
                    )
            ),
        };

        foreach (var (name, invoke) in handlers)
        {
            foreach (var bad in new[] { "   ", rawGuid, oversized, "empty-token" })
            {
                var res = await invoke(bad);
                Assert.True(
                    res.IsFailure && res.Error.Code == ErrorCodes.InvalidId,
                    $"{name} must fail with ErrorCodes.InvalidId for rejected token '{bad}'."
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
