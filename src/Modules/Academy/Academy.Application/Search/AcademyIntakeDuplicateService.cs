using Academy.Application.Abstractions;
using Academy.Application.Policies;
using Academy.Domain.Entities;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Search;

namespace Academy.Application.Search;

/// <summary>
/// Input payload for Step 1 of Academy Athlete Intake duplicate-candidate screening.
/// </summary>
public sealed record AcademyDuplicateCheckRequest(
    string? FullName,
    string? Email,
    string? Phone,
    string? PhoneRegionCode = "SA",
    int MaximumResults = 10
);

/// <summary>
/// Permission-safe duplicate candidate match returned for Academy intake screening.
/// Deliberately returns a coarse match kind and similarity score without leaking raw phone numbers,
/// emails, or national identifiers.
/// </summary>
public sealed record AcademyDuplicateCandidateDto(
    string EncryptedAthleteId,
    string DisplayNameEn,
    string DisplayNameAr,
    string? MembershipNumber,
    ContactDuplicateMatchKind MatchKind,
    int Score,
    int ProfileVersion
);

/// <summary>
/// Scores potential duplicate Academy athlete profiles during intake using
/// <see cref="ContactDuplicateCandidateScorer"/>, enforcing tenant scope, operational branch
/// isolation, <c>!IsDeleted</c>, and FLS/youth-safeguarding authority on phone matching.
/// </summary>
public interface IAcademyIntakeDuplicateService
{
    /// <summary>
    /// Finds and ranks authorized potential duplicate athletes within the caller's tenant and branch scope.
    /// </summary>
    Task<Result<IReadOnlyList<AcademyDuplicateCandidateDto>>> FindCandidatesAsync(
        AcademyDuplicateCheckRequest request,
        CancellationToken ct = default
    );
}

/// <inheritdoc />
public sealed class AcademyIntakeDuplicateService(
    IAcademyRepository<AcademyAthlete> athleteRepository,
    ICurrentUser currentUser,
    IOperationalScopeAccessResolver scopeAccessResolver,
    IRestrictedFieldsResolver restrictedFieldsResolver,
    IIdEncryptionService idEncryption
) : IAcademyIntakeDuplicateService
{
    private const string BranchOverridePermission = "branches.scope-override";

    /// <inheritdoc />
    public async Task<Result<IReadOnlyList<AcademyDuplicateCandidateDto>>> FindCandidatesAsync(
        AcademyDuplicateCheckRequest request,
        CancellationToken ct = default
    )
    {
        ArgumentNullException.ThrowIfNull(request);

        if (currentUser.TenantId is not { } tenantId || tenantId == Guid.Empty)
        {
            return Result.Failure<IReadOnlyList<AcademyDuplicateCandidateDto>>(
                Error.Forbidden("TenantContextRequired", "An active tenant context is required.")
            );
        }

        if (!currentUser.HasPermission("academy-athletes.view"))
        {
            return Result.Failure<IReadOnlyList<AcademyDuplicateCandidateDto>>(
                Error.Forbidden("Forbidden", "Missing 'academy-athletes.view' permission.")
            );
        }

        var hasQueryName = MultilingualSearchNormalizer.TryNormalize(
            request.FullName,
            out var normalizedName
        );
        var hasQueryEmail = ContactSearchNormalizer.TryNormalizeEmail(
            request.Email,
            out var normalizedEmail
        );
        var normalizedPhone = ContactSearchNormalizer.NormalizePhone(
            request.Phone,
            request.PhoneRegionCode
        );
        var hasQueryPhone =
            normalizedPhone.Status == PhoneSearchNormalizationStatus.RegionScopedDigits;

        if (!hasQueryName && !hasQueryEmail && !hasQueryPhone)
        {
            return Result.Success<IReadOnlyList<AcademyDuplicateCandidateDto>>([]);
        }

        var restricted = await restrictedFieldsResolver.GetRestrictedFieldsAsync(
            YouthSafeguardingPolicy.ResourceName,
            ct
        );
        var canUsePhoneField =
            !restricted.Contains("PhoneNumber")
            && !restricted.Contains("GuardianPhone")
            && YouthSafeguardingPolicy.HasGuardianPhoneAuthority(
                new YouthSafeguardingContext(currentUser, tenantId)
            );

        NormalizedSearchPhone? effectiveQueryPhone = canUsePhoneField && hasQueryPhone
            ? normalizedPhone
            : null;
        NormalizedSearchText? effectiveQueryName = hasQueryName ? normalizedName : null;
        NormalizedSearchEmail? effectiveQueryEmail = hasQueryEmail ? normalizedEmail : null;

        if (
            effectiveQueryName is null
            && effectiveQueryEmail is null
            && effectiveQueryPhone is null
        )
        {
            return Result.Success<IReadOnlyList<AcademyDuplicateCandidateDto>>([]);
        }

        var tenantAthletes = (
            await athleteRepository.FindAsync(
                a => a.TenantId == tenantId && !a.IsDeleted,
                ct
            )
        ).ToList();

        if (tenantAthletes.Count == 0)
        {
            return Result.Success<IReadOnlyList<AcademyDuplicateCandidateDto>>([]);
        }

        var branchIds = tenantAthletes
            .Where(a => a.PrimaryBranchId is { } b && b != Guid.Empty)
            .Select(a => a.PrimaryBranchId!.Value)
            .Distinct()
            .ToList();

        HashSet<Guid>? allowedBranches = null;
        if (branchIds.Count > 0)
        {
            var resolved = await scopeAccessResolver.GetAccessibleBranchIdsAsync(
                tenantId,
                branchIds,
                BranchOverridePermission,
                ct
            );
            allowedBranches = resolved?.ToHashSet();
        }

        var scopedAthletes = tenantAthletes
            .Where(a =>
                a.PrimaryBranchId is null
                || a.PrimaryBranchId == Guid.Empty
                || allowedBranches is null
                || allowedBranches.Contains(a.PrimaryBranchId.Value)
            )
            .OrderBy(a => a.Id)
            .ToList();

        if (scopedAthletes.Count == 0)
        {
            return Result.Success<IReadOnlyList<AcademyDuplicateCandidateDto>>([]);
        }

        var maxResults = Math.Clamp(
            request.MaximumResults,
            1,
            ContactDuplicateCandidateScorer.MaximumResultCount
        );
        var hideMembershipNumber = restricted.Contains("MembershipNumber");
        var collected = new List<(AcademyAthlete Athlete, ContactDuplicateCandidateMatch Match)>();

        for (
            var offset = 0;
            offset < scopedAthletes.Count;
            offset += ContactDuplicateCandidateScorer.MaximumCandidateCount
        )
        {
            var slice = scopedAthletes
                .Skip(offset)
                .Take(ContactDuplicateCandidateScorer.MaximumCandidateCount)
                .ToList();

            var inputs = slice
                .Select(a => BuildCandidateInput(a, request.PhoneRegionCode, canUsePhoneField))
                .ToList();

            if (
                ContactDuplicateCandidateScorer.TryScore(
                    effectiveQueryName,
                    effectiveQueryEmail,
                    effectiveQueryPhone,
                    inputs,
                    out var matches,
                    maxResults
                )
            )
            {
                foreach (var m in matches)
                {
                    collected.Add((slice[m.CandidateIndex], m));
                }
            }
        }

        var ranked = collected
            .OrderByDescending(x => x.Match.Score)
            .ThenBy(x => x.Match.Kind)
            .ThenBy(x => x.Athlete.Id)
            .Take(maxResults)
            .Select(x => new AcademyDuplicateCandidateDto(
                EncryptedAthleteId: idEncryption.Encrypt(x.Athlete.Id),
                DisplayNameEn: $"{x.Athlete.FirstNameEn} {x.Athlete.LastNameEn}".Trim(),
                DisplayNameAr: $"{x.Athlete.FirstNameAr} {x.Athlete.LastNameAr}".Trim(),
                MembershipNumber: hideMembershipNumber ? null : x.Athlete.MembershipNumber,
                MatchKind: x.Match.Kind,
                Score: x.Match.Score,
                ProfileVersion: x.Match.ProfileVersion
            ))
            .ToList();

        return Result.Success<IReadOnlyList<AcademyDuplicateCandidateDto>>(ranked);
    }

    private static ContactDuplicateCandidateInput BuildCandidateInput(
        AcademyAthlete athlete,
        string? regionCode,
        bool canUsePhoneField
    )
    {
        var fullName = $"{athlete.FirstNameEn} {athlete.LastNameEn}".Trim();
        if (string.IsNullOrWhiteSpace(fullName))
        {
            fullName = $"{athlete.FirstNameAr} {athlete.LastNameAr}".Trim();
        }

        NormalizedSearchText? normalizedName = MultilingualSearchNormalizer.TryNormalize(
            fullName,
            out var nameVal
        )
            ? nameVal
            : null;

        NormalizedSearchPhone? normalizedPhone = null;
        if (canUsePhoneField)
        {
            var rawPhone = athlete.IsMinor ? athlete.GuardianPhone : athlete.PhoneNumber;
            var candidatePhone = ContactSearchNormalizer.NormalizePhone(rawPhone, regionCode);
            if (candidatePhone.Status == PhoneSearchNormalizationStatus.RegionScopedDigits)
            {
                normalizedPhone = candidatePhone;
            }
        }

        return new ContactDuplicateCandidateInput(normalizedName, Email: null, normalizedPhone);
    }
}
