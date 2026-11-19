using System.Security.Cryptography;
using AstraFlow.Assertions;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.DataExchange;
using CustomFields.Application.Abstractions;
using CustomFields.Application.Services;
using CustomFields.Application.ValueTypes;
using CustomFields.Application.VisibilityRules;
using CustomFields.Domain.Entities;
using CustomFields.Domain.Enums;
using CustomFields.Domain.Interfaces;
using CustomFields.Infrastructure.Services;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;

namespace CustomFields.Application.Tests.DataExchange;

public sealed class CustomFieldBatchBridgeHardeningTests
{
    private static CustomField CreateDefinition(
        Guid tenantId,
        string entityTypeKey,
        string key,
        FieldSensitivity sensitivity = FieldSensitivity.None,
        CustomFieldValueType valueType = CustomFieldValueType.Text
    ) =>
        new()
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            EntityTypeKey = entityTypeKey,
            Key = key,
            LabelEn = key,
            LabelAr = key,
            ValueType = valueType,
            Sensitivity = sensitivity,
        };

    [Fact]
    public async Task ValidateBatch_EnforcesCanonicalSensitivePermission_RejectNeverStrip_AndActiveTenantKey()
    {
        var tenantId = Guid.NewGuid();
        var secretDef = CreateDefinition(
            tenantId,
            "crm.lead",
            "salary_band",
            FieldSensitivity.Confidential
        );
        var restrictedDef = CreateDefinition(
            tenantId,
            "crm.lead",
            "internal_score",
            FieldSensitivity.None
        );

        var defs = Substitute.For<ICustomFieldRepository>();
        defs.GetActiveByEntityTypeAsync("crm.lead", Arg.Any<CancellationToken>())
            .Returns([secretDef, restrictedDef]);

        var vals = Substitute.For<ICustomFieldValueRepository>();

        var restrictions = Substitute.For<ICustomFieldRestrictionResolver>();
        restrictions
            .ResolveStrictAsync("crm.leads", Arg.Any<CancellationToken>())
            .Returns(
                (
                    true,
                    (IReadOnlySet<string>)
                        new HashSet<string>(["internal_score"], StringComparer.OrdinalIgnoreCase)
                )
            );

        var textHandler = Substitute.For<IValueTypeHandler>();
        textHandler.Parse(Arg.Any<string?>()).Returns(ci => (ci.ArgAt<string?>(0), true));
        textHandler.IsEmpty(Arg.Any<object?>()).Returns(false);
        textHandler
            .Validate(Arg.Any<object?>(), Arg.Any<CustomField>())
            .Returns(ci => Result.Success<object?>(ci.ArgAt<object?>(0)));

        var registry = Substitute.For<IValueTypeHandlerRegistry>();
        registry
            .TryGet(Arg.Any<CustomFieldValueType>(), out Arg.Any<IValueTypeHandler?>())
            .Returns(ci =>
            {
                ci[1] = textHandler;
                return true;
            });

        var uow = Substitute.For<ICustomFieldsUnitOfWork>();

        // 1. Legacy "custom_fields.sensitive.view" must NOT grant confidential access
        var legacyPermUser = Substitute.For<ICurrentUser>();
        legacyPermUser.TenantId.Returns(tenantId);
        legacyPermUser.EffectiveTenantId.Returns(tenantId);
        legacyPermUser.HasPermission("custom_fields.sensitive.view").Returns(true);
        legacyPermUser.HasPermission("custom-fields.view-sensitive").Returns(false);

        var bridgeLegacy = new CustomFieldBatchDataExchangeBridge(
            defs,
            vals,
            restrictions,
            registry,
            uow,
            legacyPermUser,
            NullLogger<CustomFieldBatchDataExchangeBridge>.Instance
        );

        var row = new CustomFieldBatchValidationItem(
            2,
            new Dictionary<string, string?>(StringComparer.OrdinalIgnoreCase)
            {
                ["cf:salary_band"] = "150000",
                ["cf:internal_score"] = "99",
            }
        );

        var valErrors = await bridgeLegacy.ValidateBatchAsync(
            "crm.lead",
            "crm.leads",
            new HashSet<string>(
                ["cf:salary_band", "cf:internal_score"],
                StringComparer.OrdinalIgnoreCase
            ),
            [row]
        );
        valErrors
            .Should()
            .Contain(e =>
                e.ColumnKey == "cf:salary_band" && e.ErrorCode == "CUSTOM_FIELD_FORBIDDEN"
            );
        valErrors
            .Should()
            .Contain(e =>
                e.ColumnKey == "cf:internal_score" && e.ErrorCode == "CUSTOM_FIELD_FORBIDDEN"
            );

        // 2. Authorized sensitive user WITHOUT active TenantEncryptionKey fails closed (never plaintext)
        var authorizedUser = Substitute.For<ICurrentUser>();
        authorizedUser.TenantId.Returns(tenantId);
        authorizedUser.EffectiveTenantId.Returns(tenantId);
        authorizedUser.HasPermission("custom-fields.view-sensitive").Returns(true);

        var noRestrictions = Substitute.For<ICustomFieldRestrictionResolver>();
        noRestrictions
            .ResolveStrictAsync("crm.leads", Arg.Any<CancellationToken>())
            .Returns(
                (true, (IReadOnlySet<string>)new HashSet<string>(StringComparer.OrdinalIgnoreCase))
            );

        var enc = Substitute.For<IFieldEncryptionService>();
        var tenantKeys = Substitute.For<ITenantEncryptionKeyRepository>();
        tenantKeys
            .GetByTenantIdAsync(tenantId, Arg.Any<CancellationToken>())
            .Returns((CustomFieldTenantEncryptionKey?)null);

        var bridgeNoKey = new CustomFieldBatchDataExchangeBridge(
            defs,
            vals,
            noRestrictions,
            registry,
            uow,
            authorizedUser,
            NullLogger<CustomFieldBatchDataExchangeBridge>.Instance,
            enc,
            tenantKeys
        );

        var noKeyErrors = await bridgeNoKey.ValidateBatchAsync(
            "crm.lead",
            "crm.leads",
            new HashSet<string>(["cf:salary_band"], StringComparer.OrdinalIgnoreCase),
            [row]
        );
        noKeyErrors.Should().Contain(e => e.ErrorCode == "CUSTOM_FIELDS_ENCRYPTION_KEY_REQUIRED");
    }

    [Fact]
    public async Task ApplyBatchPatchAndExport_ValidatesReferences_PreservesHiddenFields_AndOmitsUnauthorizedConfidentialExports()
    {
        var tenantId = Guid.NewGuid();
        var entityId = Guid.NewGuid();
        var refDef = CreateDefinition(
            tenantId,
            "crm.lead",
            "sponsor_ref",
            FieldSensitivity.None,
            CustomFieldValueType.EntityReference
        );
        var hiddenDef = CreateDefinition(
            tenantId,
            "crm.lead",
            "locked_note",
            FieldSensitivity.None,
            CustomFieldValueType.Text
        );
        var confidentialDef = CreateDefinition(
            tenantId,
            "crm.lead",
            "vip_pin",
            FieldSensitivity.Confidential,
            CustomFieldValueType.Text
        );

        var defs = Substitute.For<ICustomFieldRepository>();
        defs.GetActiveByEntityTypeAsync("crm.lead", Arg.Any<CancellationToken>())
            .Returns([refDef, hiddenDef, confidentialDef]);

        var storedConfidential = new CustomFieldValue
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            EntityTypeKey = "crm.lead",
            OwnerEntityId = entityId,
            CustomFieldId = confidentialDef.Id,
            ValueText = "CIPHERTEXT",
        };
        var storedHidden = new CustomFieldValue
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            EntityTypeKey = "crm.lead",
            OwnerEntityId = entityId,
            CustomFieldId = hiddenDef.Id,
            ValueText = "ORIGINAL_PRESERVED",
        };
        var vals = Substitute.For<ICustomFieldValueRepository>();
        vals.GetByOwnersAsync(
                "crm.lead",
                Arg.Any<IReadOnlyCollection<Guid>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns([storedConfidential, storedHidden]);

        var restrictions = Substitute.For<ICustomFieldRestrictionResolver>();
        restrictions
            .ResolveStrictAsync("crm.leads", Arg.Any<CancellationToken>())
            .Returns(
                (true, (IReadOnlySet<string>)new HashSet<string>(StringComparer.OrdinalIgnoreCase))
            );

        var refHandler = Substitute.For<IValueTypeHandler, IReferenceValidatingValueTypeHandler>();
        refHandler.Parse(Arg.Any<string?>()).Returns(ci => (ci.ArgAt<string?>(0), true));
        refHandler.IsEmpty(Arg.Any<object?>()).Returns(false);
        refHandler
            .Validate(Arg.Any<object?>(), refDef)
            .Returns(ci => Result.Success<object?>(ci.ArgAt<object?>(0)));
        ((IReferenceValidatingValueTypeHandler)refHandler)
            .ValidateReferenceAsync(
                Arg.Any<object?>(),
                refDef,
                Arg.Any<ReferenceOwnerContext>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(Error.Validation("REF_INVALID", "Referenced sponsor does not exist."));

        var textHandler = Substitute.For<IValueTypeHandler>();
        textHandler.Parse(Arg.Any<string?>()).Returns(ci => (ci.ArgAt<string?>(0), true));
        textHandler.IsEmpty(Arg.Any<object?>()).Returns(false);
        textHandler
            .Validate(Arg.Any<object?>(), Arg.Any<CustomField>())
            .Returns(ci => Result.Success<object?>(ci.ArgAt<object?>(0)));

        var registry = Substitute.For<IValueTypeHandlerRegistry>();
        registry
            .TryGet(CustomFieldValueType.EntityReference, out Arg.Any<IValueTypeHandler?>())
            .Returns(ci =>
            {
                ci[1] = refHandler;
                return true;
            });
        registry
            .TryGet(CustomFieldValueType.Text, out Arg.Any<IValueTypeHandler?>())
            .Returns(ci =>
            {
                ci[1] = textHandler;
                return true;
            });

        var ruleLoader = Substitute.For<IFieldVisibilityRuleLoader>();
        ruleLoader
            .LoadAsync(
                Arg.Any<IReadOnlyList<CustomField>>(),
                Arg.Any<IReadOnlyDictionary<Guid, FieldVersion>?>(),
                Arg.Any<CancellationToken>()
            )
            .Returns([new FieldVisibilityRuleInput("locked_note", "{}", 1, Guid.NewGuid())]);

        var evaluator = Substitute.For<IFieldVisibilityEvaluator>();
        evaluator
            .Evaluate(
                Arg.Any<IReadOnlyList<FieldVisibilityRuleInput>>(),
                Arg.Any<IReadOnlyDictionary<string, object?>>()
            )
            .Returns(
                new FieldVisibilityResult(
                    new HashSet<string>(["locked_note"], StringComparer.OrdinalIgnoreCase),
                    []
                )
            );

        var userWithoutSensitive = Substitute.For<ICurrentUser>();
        userWithoutSensitive.TenantId.Returns(tenantId);
        userWithoutSensitive.EffectiveTenantId.Returns(tenantId);
        userWithoutSensitive.HasPermission("custom-fields.view-sensitive").Returns(false);

        var bridge = new CustomFieldBatchDataExchangeBridge(
            defs,
            vals,
            restrictions,
            registry,
            Substitute.For<ICustomFieldsUnitOfWork>(),
            userWithoutSensitive,
            NullLogger<CustomFieldBatchDataExchangeBridge>.Instance,
            visibilityRuleLoader: ruleLoader,
            visibilityEvaluator: evaluator
        );

        // Reference validation catches invalid reference & hidden field preserves stored value
        var patchErrors = await bridge.ApplyBatchPatchAsync(
            "crm.lead",
            "crm.leads",
            new HashSet<string>(
                ["cf:sponsor_ref", "cf:locked_note"],
                StringComparer.OrdinalIgnoreCase
            ),
            [
                new CustomFieldBatchRowInput(
                    2,
                    entityId,
                    new Dictionary<string, string?>(StringComparer.OrdinalIgnoreCase)
                    {
                        ["cf:sponsor_ref"] = "bad-guid",
                        ["cf:locked_note"] = "attempt-overwrite",
                    }
                ),
            ]
        );
        patchErrors.Should().Contain(e => e.ErrorCode == "CUSTOM_FIELD_REFERENCE_INVALID");
        storedHidden.ValueText.Should().Be("ORIGINAL_PRESERVED");

        // Export omits confidential column (no "[REDACTED]" sentinel) for caller without custom-fields.view-sensitive
        var exported = await bridge.GetExportValuesBatchAsync(
            "crm.lead",
            "crm.leads",
            [entityId],
            new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        );
        if (exported.TryGetValue(entityId, out var exportedCols))
        {
            exportedCols.Should().NotContainKey("cf:vip_pin");
        }
    }

    [Fact]
    public async Task CustomFieldRestrictionResolver_ResolveStrictAsync_FallsBackToDbQueryAndFailsClosedWhenUnavailable()
    {
        var tenantId = Guid.NewGuid();
        var adminId = Guid.NewGuid();
        var currentUser = Substitute.For<ICurrentUser>();
        currentUser.IsAuthenticated.Returns(true);
        currentUser.IsSuperAdmin.Returns(false);
        currentUser.IsSystemProtectedAdmin.Returns(false);
        currentUser.Id.Returns(adminId);
        currentUser.TenantId.Returns(tenantId);
        currentUser.EffectiveTenantId.Returns(tenantId);
        currentUser.RestrictedFields.Returns((IReadOnlyDictionary<string, List<string>>?)null);

        // DB fallback returns restricted fields when cache is null
        var dbQuery = Substitute.For<IFieldRestrictionQuery>();
        dbQuery
            .GetFieldsRestrictedByAnyoneAsync("crm.leads", Arg.Any<CancellationToken>())
            .Returns(
                (IReadOnlySet<string>)
                    new HashSet<string>(["cf:secret_margin"], StringComparer.OrdinalIgnoreCase)
            );

        var resolverWithDb = new CustomFieldRestrictionResolver(
            currentUser,
            NullLogger<CustomFieldRestrictionResolver>.Instance,
            dbQuery
        );
        var (resolvedOk, keys) = await resolverWithDb.ResolveStrictAsync("crm.leads");
        resolvedOk.Should().BeTrue();
        keys.Should().Contain("secret_margin");

        // When both cache/snapshot and DB fallback are unavailable, ResolveStrictAsync signals IsAvailable = false
        var resolverNoDb = new CustomFieldRestrictionResolver(
            currentUser,
            NullLogger<CustomFieldRestrictionResolver>.Instance,
            null
        );
        var (unavailableOk, _) = await resolverNoDb.ResolveStrictAsync("crm.leads");
        unavailableOk.Should().BeFalse();
    }

    [Fact]
    public void FieldEncryptionService_Decrypt_DoesNotFallbackToEmptyGuidDefaultTenantAad()
    {
        var masterKey = RandomNumberGenerator.GetBytes(32);
        var keyProvider = Substitute.For<IKeyManagementProvider>();
        keyProvider.GetActiveKeyId().Returns(1);
        keyProvider.GetMasterKey(1).Returns(masterKey);
        keyProvider.GetMinDecryptionVersion().Returns(1);
        keyProvider.GetKeyCatalog().Returns(new Dictionary<int, string> { [1] = "Primary" });

        var svc = new FieldEncryptionService(
            keyProvider,
            NullLogger<FieldEncryptionService>.Instance
        );
        var tenantSecret = Convert.ToBase64String(RandomNumberGenerator.GetBytes(32));
        var fieldId = Guid.NewGuid();

        // Ciphertext encrypted with Guid.Empty / "default" AAD must NOT decrypt under a real tenant's context
        var legacyEmptyAadCipher = svc.Encrypt(
            "SensitivePayload",
            Guid.Empty,
            "default",
            Guid.Empty,
            fieldId,
            1,
            tenantSecret
        );

        var decrypted = svc.Decrypt(
            legacyEmptyAadCipher,
            Guid.NewGuid(),
            "REAL_TENANT",
            Guid.NewGuid(),
            fieldId,
            tenantSecret
        );

        decrypted.Should().Be("[ENCRYPTED_VALUE_UNREADABLE]");
    }

    [Fact]
    public async Task ValidateBatch_InvokesReferenceValidatingHandler_AndRejectsUnreadableTargetBeforeCommit()
    {
        var tenantId = Guid.NewGuid();
        var refDef = CreateDefinition(
            tenantId,
            "crm.lead",
            "partner_ref",
            FieldSensitivity.None,
            CustomFieldValueType.EntityReference
        );

        var defs = Substitute.For<ICustomFieldRepository>();
        defs.GetActiveByEntityTypeAsync("crm.lead", Arg.Any<CancellationToken>()).Returns([refDef]);

        var vals = Substitute.For<ICustomFieldValueRepository>();

        var restrictions = Substitute.For<ICustomFieldRestrictionResolver>();
        restrictions
            .ResolveStrictAsync("crm.leads", Arg.Any<CancellationToken>())
            .Returns(
                (true, (IReadOnlySet<string>)new HashSet<string>(StringComparer.OrdinalIgnoreCase))
            );

        var refHandler = Substitute.For<IValueTypeHandler, IReferenceValidatingValueTypeHandler>();
        refHandler.Parse(Arg.Any<string?>()).Returns(ci => (ci.ArgAt<string?>(0), true));
        refHandler.IsEmpty(Arg.Any<object?>()).Returns(false);
        refHandler
            .Validate(Arg.Any<object?>(), refDef)
            .Returns(ci => Result.Success<object?>(ci.ArgAt<object?>(0)));
        ((IReferenceValidatingValueTypeHandler)refHandler)
            .ValidateReferenceAsync(
                Arg.Any<object?>(),
                refDef,
                Arg.Any<ReferenceOwnerContext>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(Error.Validation("REF_FORBIDDEN", "Caller cannot read referenced record."));

        var registry = Substitute.For<IValueTypeHandlerRegistry>();
        registry
            .TryGet(CustomFieldValueType.EntityReference, out Arg.Any<IValueTypeHandler?>())
            .Returns(ci =>
            {
                ci[1] = refHandler;
                return true;
            });

        var currentUser = Substitute.For<ICurrentUser>();
        currentUser.TenantId.Returns(tenantId);
        currentUser.EffectiveTenantId.Returns(tenantId);

        var bridge = new CustomFieldBatchDataExchangeBridge(
            defs,
            vals,
            restrictions,
            registry,
            Substitute.For<ICustomFieldsUnitOfWork>(),
            currentUser,
            NullLogger<CustomFieldBatchDataExchangeBridge>.Instance
        );

        var row = new CustomFieldBatchValidationItem(
            2,
            new Dictionary<string, string?>(StringComparer.OrdinalIgnoreCase)
            {
                ["cf:partner_ref"] = Guid.NewGuid().ToString(),
            }
        );

        var errors = await bridge.ValidateBatchAsync(
            "crm.lead",
            "crm.leads",
            new HashSet<string>(["cf:partner_ref"], StringComparer.OrdinalIgnoreCase),
            [row]
        );

        errors
            .Should()
            .ContainSingle(e =>
                e.RowNumber == 2
                && e.ColumnKey == "cf:partner_ref"
                && e.ErrorCode == "CUSTOM_FIELD_REFERENCE_INVALID"
            );
    }
}
