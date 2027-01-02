using Core.Application.DataExchange;

namespace Core.Application.Abstractions.CanonicalContracts;

/// <summary>
/// Stable quarantine disposition codes ordered from highest to lowest primary precedence.
/// </summary>
public enum CanonicalQuarantineReason
{
    /// <summary>Cross-tenant match or missing authoritative tenant scope detected.</summary>
    TenantScopeMismatch = 1,

    /// <summary>Payload or contract attempted to map forbidden secret or credential material.</summary>
    ForbiddenSecretField = 2,

    /// <summary>Source system is blank or not authorized for the target canonical contract.</summary>
    UnsupportedSourceSystem = 3,

    /// <summary>Declared source schema version is invalid or incompatible with the contract version.</summary>
    IncompatibleSourceVersion = 4,

    /// <summary>A single scoped external identifier resolved to multiple distinct internal entities.</summary>
    AmbiguousExternalIdentifierMatch = 5,

    /// <summary>Multiple external identifiers in the same payload resolved to different internal entities.</summary>
    CrossEntityExternalIdentifierConflict = 6,

    /// <summary>Multiple distinct values or scope versions appeared for the same source namespace in one payload.</summary>
    ConflictingExternalIdentifierInPayload = 7,

    /// <summary>The exact same scoped external identifier appeared more than once in one payload.</summary>
    DuplicateExternalIdentifierInPayload = 8,

    /// <summary>Payload omitted external identifiers when the processor required at least one.</summary>
    MissingExternalIdentifier = 9,

    /// <summary>Payload failed deterministic contract, typing, UTC, reference-data, or constraint validation.</summary>
    InvalidPayload = 10,
}

/// <summary>
/// Terminal processing outcome produced by <see cref="ICanonicalQuarantineProcessor"/>.
/// </summary>
public enum CanonicalDisposition
{
    /// <summary>Payload passed validation with zero conflicts and at most one unambiguous entity match.</summary>
    Accepted = 1,

    /// <summary>Payload was quarantined for manual resolution; automatic merge/overwrite/drop is prohibited.</summary>
    Quarantined = 2,
}

/// <summary>
/// Caller-supplied lookup outcome resolving one <see cref="CanonicalExternalIdentifier"/> inside a tenant store.
/// </summary>
/// <param name="Identifier">External identifier queried by the caller.</param>
/// <param name="TenantId">Authoritative tenant scope that produced the match list.</param>
/// <param name="MatchedInternalEntityIds">Distinct internal entity IDs currently mapped to the identifier.</param>
public sealed record CanonicalExternalIdentifierMatch(
    CanonicalExternalIdentifier Identifier,
    Guid TenantId,
    IReadOnlyList<Guid> MatchedInternalEntityIds
);

/// <summary>
/// Immutable, privacy-safe quarantine record produced whenever an inbound canonical payload is invalid
/// or carries ambiguous/conflicting external identifiers. Never silently merges, overwrites, or drops data.
/// </summary>
public sealed record CanonicalQuarantineRecord(
    Guid QuarantineId,
    Guid TenantId,
    string ContractKey,
    CanonicalSourceVersion Source,
    string? CorrelationId,
    CanonicalQuarantineReason Reason,
    IReadOnlyList<CanonicalQuarantineReason> SecondaryReasons,
    IReadOnlyList<string> IssueCodes,
    IReadOnlyList<string> AffectedFieldKeys,
    IReadOnlyList<string> IdentifierFingerprints,
    string RedactedDiagnosticSummary,
    DateTime QuarantinedAtUtc,
    bool RequiresManualResolution,
    bool AllowsAutomaticMerge
);

/// <summary>
/// Complete pure evaluation result returned by <see cref="ICanonicalQuarantineProcessor"/>.
/// </summary>
public sealed record CanonicalProcessingDecision(
    CanonicalDisposition Disposition,
    Guid? ResolvedInternalEntityId,
    bool IsNewRecordCandidate,
    CanonicalValidatedRecord? ValidatedRecord,
    CanonicalQuarantineRecord? QuarantineRecord
);

/// <summary>
/// Pure quarantine evaluator for invalid canonical payloads and ambiguous or conflicting external identifiers.
/// </summary>
public interface ICanonicalQuarantineProcessor
{
    /// <summary>
    /// Evaluates one inbound envelope against its canonical contract and observed tenant identifier matches.
    /// </summary>
    CanonicalProcessingDecision Evaluate(
        CanonicalContractEnvelope envelope,
        CanonicalEntityContract contract,
        IReadOnlyList<CanonicalExternalIdentifierMatch> existingMatches,
        DateTime utcNow,
        bool requireExternalIdentifier = true
    );
}

/// <summary>
/// Stateless quarantine processor enforcing zero silent merge, zero silent overwrite,
/// zero cross-tenant identifier leakage, and redacted diagnostic output with SHA-256 ID fingerprints.
/// </summary>
public sealed class CanonicalQuarantineProcessor : ICanonicalQuarantineProcessor
{
    private const string ExternalIdMissingCode = "CANONICAL_EXTERNAL_ID_MISSING";
    private const string ExternalIdDuplicateCode = "CANONICAL_EXTERNAL_ID_DUPLICATE";
    private const string ExternalIdConflictCode = "CANONICAL_EXTERNAL_ID_CONFLICT";
    private const string ExternalIdAmbiguousMatchCode = "CANONICAL_EXTERNAL_ID_AMBIGUOUS_MATCH";
    private const string ExternalIdCrossEntityConflictCode =
        "CANONICAL_EXTERNAL_ID_CROSS_ENTITY_CONFLICT";
    private const string ExternalIdMatchUnrelatedCode = "CANONICAL_EXTERNAL_ID_MATCH_UNRELATED";
    private const string TenantScopeMismatchCode = "CANONICAL_TENANT_SCOPE_MISMATCH";

    private static readonly Guid QuarantineIdNamespace = Guid.Parse(
        "c3e1b7e4-5c4d-4d8a-9b1f-2a7d6e4c8b10"
    );

    private readonly ICanonicalMappingValidator _validator;

    public CanonicalQuarantineProcessor()
        : this(new CanonicalMappingValidator()) { }

    public CanonicalQuarantineProcessor(ICanonicalMappingValidator validator)
    {
        ArgumentNullException.ThrowIfNull(validator);
        _validator = validator;
    }

    /// <inheritdoc />
    public CanonicalProcessingDecision Evaluate(
        CanonicalContractEnvelope envelope,
        CanonicalEntityContract contract,
        IReadOnlyList<CanonicalExternalIdentifierMatch> existingMatches,
        DateTime utcNow,
        bool requireExternalIdentifier = true
    ) => Evaluate(envelope, contract, existingMatches, utcNow, null, requireExternalIdentifier);

    // Keep the validator's issues separate from synthetic identifier/tenant diagnostics.
    // A corrective review must never authorize a field from the combined display keys.
    internal CanonicalProcessingDecision Evaluate(
        CanonicalContractEnvelope envelope,
        CanonicalEntityContract contract,
        IReadOnlyList<CanonicalExternalIdentifierMatch> existingMatches,
        DateTime utcNow,
        HashSet<string>? invalidFields,
        bool requireExternalIdentifier = true
    )
    {
        ArgumentNullException.ThrowIfNull(envelope);
        ArgumentNullException.ThrowIfNull(contract);
        ArgumentNullException.ThrowIfNull(existingMatches);

        if (utcNow.Kind != DateTimeKind.Utc)
            throw new ArgumentException("utcNow must carry DateTimeKind.Utc.", nameof(utcNow));

        var reasons = new HashSet<CanonicalQuarantineReason>();
        var issueCodes = new HashSet<string>(StringComparer.Ordinal);
        var affectedFields = new HashSet<string>(StringComparer.Ordinal);
        var idFingerprints = new HashSet<string>(StringComparer.Ordinal);

        var validation = invalidFields is not null && _validator is CanonicalMappingValidator
            ? CanonicalMappingValidator.ValidateDetailed(envelope, contract, utcNow, invalidFields)
            : _validator.ValidateDetailed(envelope, contract, utcNow);
        if (!validation.IsValid)
        {
            foreach (var issue in validation.Issues)
            {
                issueCodes.Add(issue.Code);
                affectedFields.Add(CanonicalDiagnosticSanitizer.SanitizeFieldKey(issue.FieldKey));
                reasons.Add(MapIssueToQuarantineReason(issue.Code));
            }
        }

        var declaredIdentifiers = InspectPayloadIdentifiers(
            envelope.ExternalIdentifiers,
            requireExternalIdentifier,
            reasons,
            issueCodes,
            affectedFields,
            idFingerprints
        );

        var resolvedEntityIds = InspectExistingMatches(
            envelope.TenantId,
            declaredIdentifiers,
            existingMatches,
            reasons,
            issueCodes,
            affectedFields
        );

        if (reasons.Count > 0)
        {
            var orderedReasons = reasons.OrderBy(r => (int)r).ToArray();
            var primaryReason = orderedReasons[0];
            var secondaryReasons = orderedReasons.Length > 1 ? orderedReasons[1..] : [];
            var sortedCodes = issueCodes.OrderBy(c => c, StringComparer.Ordinal).ToArray();
            var sortedFields = affectedFields.OrderBy(f => f, StringComparer.Ordinal).ToArray();
            var sortedFingerprints = idFingerprints.OrderBy(f => f, StringComparer.Ordinal).ToArray();
            var safeContractKey = CanonicalDiagnosticSanitizer.SanitizeFieldKey(contract.ContractKey);
            var safeSourceSystem = CanonicalDiagnosticSanitizer.OpaqueToken(envelope.Source?.SourceSystem);
            var safeSource = new CanonicalSourceVersion(
                safeSourceSystem,
                CanonicalDiagnosticSanitizer.OpaqueToken(envelope.Source?.SchemaName),
                envelope.Source?.ContractVersion ?? new CanonicalContractVersion(-1, -1, -1),
                envelope.Source?.SourceRecordVersion is string revision
                    ? CanonicalDiagnosticSanitizer.OpaqueToken(revision)
                    : null
            );
            var safeCorrelationId = string.IsNullOrWhiteSpace(envelope.CorrelationId)
                ? null
                : CanonicalDiagnosticSanitizer.OpaqueToken(envelope.CorrelationId);

            var quarantineId = ComputeDeterministicQuarantineId(
                envelope.TenantId,
                safeContractKey,
                safeSourceSystem,
                envelope.Source?.ContractVersion.ToString() ?? "invalid",
                orderedReasons,
                sortedCodes,
                sortedFields,
                sortedFingerprints,
                safeCorrelationId
            );

            var summary = BuildRedactedSummary(
                primaryReason,
                safeContractKey,
                safeSourceSystem,
                envelope.Source?.ContractVersion,
                sortedCodes,
                sortedFields,
                sortedFingerprints
            );

            var quarantineRecord = new CanonicalQuarantineRecord(
                QuarantineId: quarantineId,
                TenantId: envelope.TenantId,
                ContractKey: safeContractKey,
                Source: safeSource,
                CorrelationId: safeCorrelationId,
                Reason: primaryReason,
                SecondaryReasons: secondaryReasons,
                IssueCodes: sortedCodes,
                AffectedFieldKeys: sortedFields,
                IdentifierFingerprints: sortedFingerprints,
                RedactedDiagnosticSummary: summary,
                QuarantinedAtUtc: DateTime.SpecifyKind(utcNow, DateTimeKind.Utc),
                RequiresManualResolution: true,
                AllowsAutomaticMerge: false
            );

            return new CanonicalProcessingDecision(
                Disposition: CanonicalDisposition.Quarantined,
                ResolvedInternalEntityId: null,
                IsNewRecordCandidate: false,
                ValidatedRecord: null,
                QuarantineRecord: quarantineRecord
            );
        }

        Guid? resolvedId = resolvedEntityIds.Count == 1 ? resolvedEntityIds.First() : null;
        return new CanonicalProcessingDecision(
            Disposition: CanonicalDisposition.Accepted,
            ResolvedInternalEntityId: resolvedId,
            IsNewRecordCandidate: resolvedEntityIds.Count == 0,
            ValidatedRecord: validation.Record,
            QuarantineRecord: null
        );
    }

    private readonly record struct IdentifierScope(string Provider, string Namespace, Guid? AccountId);

    private readonly record struct IdentifierKey(IdentifierScope Scope, string Value, string Version)
    {
        public static IdentifierKey From(CanonicalExternalIdentifier id) =>
            new(
                new(
                    id.SourceSystem.Trim().ToLowerInvariant(),
                    id.Namespace.Trim().ToLowerInvariant(),
                    id.AccountId
                ),
                id.Value,
                id.ScopeVersion ?? string.Empty
            );
    }

    private static HashSet<IdentifierKey> InspectPayloadIdentifiers(
        IReadOnlyList<CanonicalExternalIdentifier>? identifiers,
        bool requireExternalIdentifier,
        HashSet<CanonicalQuarantineReason> reasons,
        HashSet<string> issueCodes,
        HashSet<string> affectedFields,
        HashSet<string> idFingerprints
    )
    {
        var declaredExactKeys = new HashSet<IdentifierKey>();
        var declaredScopes = new HashSet<IdentifierScope>();

        if (identifiers is null || identifiers.Count == 0)
        {
            if (requireExternalIdentifier)
            {
                reasons.Add(CanonicalQuarantineReason.MissingExternalIdentifier);
                issueCodes.Add(ExternalIdMissingCode);
                affectedFields.Add("externalIdentifiers");
            }

            return declaredExactKeys;
        }

        foreach (var identifier in identifiers)
        {
            if (
                identifier is null
                || string.IsNullOrWhiteSpace(identifier.SourceSystem)
                || string.IsNullOrWhiteSpace(identifier.Namespace)
                || string.IsNullOrWhiteSpace(identifier.Value)
                || identifier.AccountId == Guid.Empty
            )
            {
                reasons.Add(CanonicalQuarantineReason.InvalidPayload);
                issueCodes.Add(CanonicalContractErrorCodes.ExternalIdentifierInvalid);
                affectedFields.Add("externalIdentifiers");
                continue;
            }

            idFingerprints.Add(identifier.ToRedactedFingerprint());

            var exactKey = IdentifierKey.From(identifier);
            if (!declaredExactKeys.Add(exactKey))
            {
                reasons.Add(CanonicalQuarantineReason.DuplicateExternalIdentifierInPayload);
                issueCodes.Add(ExternalIdDuplicateCode);
                affectedFields.Add("externalIdentifiers");
                continue;
            }

            if (!declaredScopes.Add(exactKey.Scope))
            {
                reasons.Add(CanonicalQuarantineReason.ConflictingExternalIdentifierInPayload);
                issueCodes.Add(ExternalIdConflictCode);
                affectedFields.Add("externalIdentifiers");
            }
        }

        return declaredExactKeys;
    }

    private static HashSet<Guid> InspectExistingMatches(
        Guid envelopeTenantId,
        HashSet<IdentifierKey> declaredExactKeys,
        IReadOnlyList<CanonicalExternalIdentifierMatch> existingMatches,
        HashSet<CanonicalQuarantineReason> reasons,
        HashSet<string> issueCodes,
        HashSet<string> affectedFields
    )
    {
        var distinctEntityIds = new HashSet<Guid>();
        var eligibleMatches = new Dictionary<IdentifierKey, HashSet<Guid>>();

        foreach (var match in existingMatches)
        {
            if (
                match is null
                || match.Identifier is null
                || match.MatchedInternalEntityIds is null
                || string.IsNullOrWhiteSpace(match.Identifier.SourceSystem)
                || string.IsNullOrWhiteSpace(match.Identifier.Namespace)
                || string.IsNullOrWhiteSpace(match.Identifier.Value)
                || match.Identifier.AccountId == Guid.Empty
            )
            {
                reasons.Add(CanonicalQuarantineReason.InvalidPayload);
                issueCodes.Add(CanonicalContractErrorCodes.ExternalIdentifierInvalid);
                affectedFields.Add("externalIdentifiers");
                continue;
            }

            if (match.TenantId != envelopeTenantId || match.TenantId == Guid.Empty)
            {
                reasons.Add(CanonicalQuarantineReason.TenantScopeMismatch);
                issueCodes.Add(TenantScopeMismatchCode);
                affectedFields.Add("tenantId");
                continue;
            }

            var exactKey = IdentifierKey.From(match.Identifier);
            if (!declaredExactKeys.Contains(exactKey))
            {
                reasons.Add(CanonicalQuarantineReason.InvalidPayload);
                issueCodes.Add(ExternalIdMatchUnrelatedCode);
                affectedFields.Add("externalIdentifiers");
                continue;
            }

            foreach (var entityId in match.MatchedInternalEntityIds)
            {
                if (entityId == Guid.Empty)
                {
                    reasons.Add(CanonicalQuarantineReason.InvalidPayload);
                    issueCodes.Add(CanonicalContractErrorCodes.ExternalIdentifierInvalid);
                    affectedFields.Add("externalIdentifiers");
                    continue;
                }

                if (!eligibleMatches.TryGetValue(exactKey, out var ids))
                    eligibleMatches[exactKey] = ids = [];

                ids.Add(entityId);
                distinctEntityIds.Add(entityId);
            }
        }

        if (eligibleMatches.Values.Any(ids => ids.Count > 1))
        {
            reasons.Add(CanonicalQuarantineReason.AmbiguousExternalIdentifierMatch);
            issueCodes.Add(ExternalIdAmbiguousMatchCode);
            affectedFields.Add("externalIdentifiers");
        }

        if (distinctEntityIds.Count > 1 && eligibleMatches.Count > 1)
        {
            reasons.Add(CanonicalQuarantineReason.CrossEntityExternalIdentifierConflict);
            issueCodes.Add(ExternalIdCrossEntityConflictCode);
            affectedFields.Add("externalIdentifiers");
        }

        return distinctEntityIds;
    }

    private static CanonicalQuarantineReason MapIssueToQuarantineReason(string code) =>
        code switch
        {
            CanonicalContractErrorCodes.TenantRequired => CanonicalQuarantineReason.TenantScopeMismatch,
            CanonicalContractErrorCodes.FieldForbiddenSecret =>
                CanonicalQuarantineReason.ForbiddenSecretField,
            CanonicalContractErrorCodes.SourceUnsupported =>
                CanonicalQuarantineReason.UnsupportedSourceSystem,
            CanonicalContractErrorCodes.SourceVersionInvalid
            or CanonicalContractErrorCodes.SourceVersionIncompatible =>
                CanonicalQuarantineReason.IncompatibleSourceVersion,
            _ => CanonicalQuarantineReason.InvalidPayload,
        };

    private static Guid ComputeDeterministicQuarantineId(
        Guid tenantId,
        string safeContractKey,
        string safeSourceSystem,
        string sourceVersion,
        CanonicalQuarantineReason[] orderedReasons,
        string[] sortedCodes,
        string[] sortedFields,
        string[] sortedFingerprints,
        string? safeCorrelationId
    )
    {
        var canonicalKey = string.Join(
            '\u001F',
            tenantId.ToString("D"),
            safeContractKey,
            safeSourceSystem,
            sourceVersion,
            string.Join(',', orderedReasons.Select(r => ((int)r).ToString(System.Globalization.CultureInfo.InvariantCulture))),
            string.Join(',', sortedCodes),
            string.Join(',', sortedFields),
            string.Join(',', sortedFingerprints),
            safeCorrelationId ?? string.Empty
        );

        return DeterministicGuid.CreateV5(QuarantineIdNamespace, canonicalKey);
    }

    private static string BuildRedactedSummary(
        CanonicalQuarantineReason primaryReason,
        string safeContractKey,
        string safeSourceSystem,
        CanonicalContractVersion? sourceVersion,
        string[] sortedCodes,
        string[] sortedFields,
        string[] sortedFingerprints
    )
    {
        var versionText = sourceVersion?.IsValid == true ? sourceVersion.Value.ToString() : "invalid";
        var codesPreview = sortedCodes.Length > 0 ? string.Join(", ", sortedCodes.Take(5)) : "none";
        var fieldsPreview = sortedFields.Length > 0 ? string.Join(", ", sortedFields.Take(5)) : "none";
        var idsPreview = sortedFingerprints.Length > 0
            ? string.Join(", ", sortedFingerprints.Take(3))
            : "none";

        var rawSummary =
            $"Quarantined [{primaryReason}] for contract '{safeContractKey}' (source '{safeSourceSystem}' v{versionText}): codes=[{codesPreview}], fields=[{fieldsPreview}], ids=[{idsPreview}]. Manual resolution required; auto-merge disabled.";

        return CanonicalDiagnosticSanitizer.SanitizeSummaryText(rawSummary);
    }
}
