using Identity.Domain.Enums;

namespace Identity.Application.Abstractions;

/// <summary>
/// Result metadata emitted by <see cref="IPasswordMutationService"/> after a password change is staged or committed.
/// </summary>
/// <param name="PrincipalId">Identifier of the updated <see cref="Identity.Domain.Entities.Admin"/> or <see cref="Identity.Domain.Entities.CustomerAccount"/>.</param>
/// <param name="PrincipalType">Kind of principal updated.</param>
/// <param name="ChangedAtUtc">UTC timestamp stamped onto <c>PasswordLastChanged</c>.</param>
/// <param name="RevocationCutoffUtc">Revocation cutoff returned by <see cref="Core.Application.Abstractions.IAccountRevocationCache.MarkRevokedAsync"/> so new access tokens issued afterwards use <c>iat &gt; cutoff</c>.</param>
public sealed record PasswordMutationOutcome(
    Guid PrincipalId,
    PasswordPrincipalType PrincipalType,
    DateTime ChangedAtUtc,
    DateTimeOffset? RevocationCutoffUtc
);
