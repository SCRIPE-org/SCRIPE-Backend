using System.Text.Json;
using Core.Application.Common;

namespace Core.Application.Abstractions.CanonicalContracts;

/// <summary>
/// A source-owned, immutable snapshot of one review proposal. The revision must change
/// when the source row, proposal, target binding, contract or review state changes.
/// A unit change requires both a new contract version and a new case revision, even
/// if an earlier input would still produce the same quarantine reason.
/// Neither this object nor the raw payloads are request DTOs or audit records.
/// </summary>
public sealed record CanonicalCorrectionCase(
    Guid CaseId,
    Guid Revision,
    Guid ReviewerId,
    bool IsPending,
    CanonicalQuarantineRecord Original,
    CanonicalContractEnvelope OriginalEnvelope,
    CanonicalContractVersion OriginalContractVersion,
    IReadOnlyList<CanonicalExternalIdentifierMatch> OriginalMatches,
    CanonicalEntityContract CurrentContract,
    CanonicalSourceVersion CurrentSource,
    IReadOnlyList<CanonicalExternalIdentifierMatch> CurrentMatches,
    Guid ExpectedTargetId,
    IReadOnlyDictionary<string, JsonElement> ProposedChanges,
    IReadOnlySet<string> EditableFields
)
{
    public override string ToString() => nameof(CanonicalCorrectionCase);
}

/// <summary>
/// The source owner must evaluate current reviewer authority, tenant, resource, row and
/// field access before reading a case. Denied, missing or inaccessible cases return null.
/// The owner supplies current authoritative matches, never a client-selected target.
/// </summary>
public interface ICanonicalCorrectionSource
{
    Task<CanonicalCorrectionCase?> ReadAuthorizedAsync(
        Guid tenantId,
        Guid reviewerId,
        Guid caseId,
        CancellationToken ct
    );
}

/// <summary>
/// Evidence of review only. The source owner must atomically recheck permissions and
/// consume the pending (TenantId, CaseId, Revision) once before any domain effect.
/// The original quarantine remains immutable. This receipt is not a write grant.
/// </summary>
public sealed record CanonicalCorrectionLineage(
    Guid TenantId,
    Guid CaseId,
    Guid Revision,
    Guid OriginalQuarantineId,
    Guid ReviewerId,
    DateTime ReviewedAtUtc,
    CanonicalContractVersion ContractVersion,
    Guid TargetId,
    int CorrectedFieldCount
);

/// <summary>
/// Replays a quarantined row and evaluates a steward's existing proposal against the
/// source's current contract and owner-selected identity. Performs no persistence.
/// </summary>
public sealed class CanonicalCorrectionReview(
    ICanonicalCorrectionSource source,
    ICurrentUser actor,
    IDateTimeProvider clock
)
{
    private readonly CanonicalQuarantineProcessor _processor = new();

    public async Task<Result<CanonicalCorrectionLineage>> ReviewAsync(
        Guid caseId,
        Guid expectedRevision,
        CancellationToken ct = default
    )
    {
        if (
            caseId == Guid.Empty
            || expectedRevision == Guid.Empty
            || !actor.IsAuthenticated
            || actor.Id is not Guid reviewerId
            || reviewerId == Guid.Empty
            || actor.TenantId is not Guid tenantId
            || tenantId == Guid.Empty
            || actor.EffectiveTenantId != tenantId
        )
            return Denied();

        var review = await source.ReadAuthorizedAsync(tenantId, reviewerId, caseId, ct);
        ct.ThrowIfCancellationRequested();
        if (
            review is null
            || review.CaseId != caseId
            || review.ReviewerId != reviewerId
            || review.Original?.TenantId != tenantId
            || review.OriginalEnvelope?.TenantId != tenantId
            || review.EditableFields is null
            || review.ProposedChanges is null
            || !actor.IsAuthenticated
            || actor.Id != reviewerId
            || actor.TenantId != tenantId
            || actor.EffectiveTenantId != tenantId
        )
            return Denied();

        var now = clock.UtcNow;
        var original = review.Original;
        var contract = review.CurrentContract;
        var envelope = review.OriginalEnvelope;
        if (
            !review.IsPending
            || review.Revision != expectedRevision
            || original.QuarantineId == Guid.Empty
            || !original.RequiresManualResolution
            || original.AllowsAutomaticMerge
            || original.QuarantinedAtUtc.Kind != DateTimeKind.Utc
            || now.Kind != DateTimeKind.Utc
            || now < original.QuarantinedAtUtc
            || envelope.Fields is null
            || envelope.CapturedAtUtc is { Kind: not DateTimeKind.Utc }
            || envelope.Source is null
            || string.IsNullOrWhiteSpace(envelope.Source.SourceRecordVersion)
            || review.CurrentSource != envelope.Source
            || review.OriginalMatches is null
            || contract?.SupportedSourceSystems is not { Count: > 0 }
            || contract.ContractVersion != review.OriginalContractVersion
            || contract.ContractKey != envelope.TargetContractKey
            || review.ExpectedTargetId == Guid.Empty
        )
            return Stale();

        // Reject a substituted origin, version, identifier or decision. Replay uses the
        // original observation, not the steward's newer, disambiguated lookup.
        var replay = _processor.Evaluate(
            envelope,
            contract,
            review.OriginalMatches,
            original.QuarantinedAtUtc,
            out var validationIssues
        ).QuarantineRecord;
        if (
            replay is null
            || replay.QuarantineId != original.QuarantineId
            || replay.Source != original.Source
            || replay.ContractKey != original.ContractKey
            || replay.Reason != original.Reason
        )
            return Stale();

        // Limit this path to a single existing owner-resolved identity. Never infer
        // a new record or change identifiers, tenant, account, source or schema.
        if (
            envelope.ExternalIdentifiers is not [var key]
            || key is null
            || key.AccountId is null
            || review.CurrentMatches is not [var match]
            || match is null
            || match.TenantId != tenantId
            || match.Identifier != key
            || match.MatchedInternalEntityIds is not [var target]
            || target != review.ExpectedTargetId
            || review.OriginalMatches is not [var previous]
            || previous is null
            || previous.TenantId != tenantId
            || previous.Identifier != key
            || previous.MatchedInternalEntityIds is null
            || !previous.MatchedInternalEntityIds.Contains(target)
        )
            return Stale();

        // Match payload spelling the same way as the validator. Do not pick a winner
        // when the source supplied more than one case variant. Grants remain ordinal.
        var fields = new Dictionary<string, JsonElement>(StringComparer.OrdinalIgnoreCase);
        foreach (var (keyName, element) in envelope.Fields)
        {
            if (!fields.TryAdd(keyName, element))
                return Denied();
        }

        foreach (var (name, value) in review.ProposedChanges)
        {
            var descriptor = contract.Fields.FirstOrDefault(f => f.FieldKey == name);
            if (
                descriptor is null
                || descriptor.Kind is CanonicalFieldKind.ExternalIdentifier
                    or CanonicalFieldKind.StructuredArray
                    or CanonicalFieldKind.StructuredObject
                || descriptor.Sensitivity == CanonicalSensitivityLevel.SecretCredential
                || !review.EditableFields.Contains(name, StringComparer.Ordinal)
                || !validationIssues.Any(issue =>
                    issue.FieldKey == name
                    && issue.Code is not (
                        CanonicalContractErrorCodes.FieldAmbiguous
                        or CanonicalContractErrorCodes.FieldUnknown
                        or CanonicalContractErrorCodes.FieldForbiddenSecret
                        or CanonicalContractErrorCodes.ContractInvalid
                        or CanonicalContractErrorCodes.ContractMismatch
                        or CanonicalContractErrorCodes.SourceUnsupported
                        or CanonicalContractErrorCodes.SourceVersionInvalid
                        or CanonicalContractErrorCodes.SourceVersionIncompatible
                        or CanonicalContractErrorCodes.TenantRequired
                    )
                )
                || value.ValueKind == JsonValueKind.Undefined
            )
                return Denied();

            fields[name] = value;
        }

        var corrected = _processor.Evaluate(
            envelope with { Fields = fields },
            contract,
            review.CurrentMatches,
            now
        );
        if (
            corrected.Disposition != CanonicalDisposition.Accepted
            || corrected.IsNewRecordCandidate
            || corrected.ResolvedInternalEntityId != target
        )
            return Error.Validation("Canonical.CorrectionInvalid", "The proposed correction is invalid.");

        return Result.Success(
            new CanonicalCorrectionLineage(
                tenantId,
                caseId,
                expectedRevision,
                original.QuarantineId,
                reviewerId,
                now,
                contract.ContractVersion,
                target,
                review.ProposedChanges.Count
            )
        );
    }

    private static Error Denied() =>
        Error.Forbidden("Canonical.ReviewDenied", "This correction is unavailable for review.");

    private static Error Stale() =>
        Error.Conflict("Canonical.ReviewStale", "An active proposal with matching source state is required.");
}
