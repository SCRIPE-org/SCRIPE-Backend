using Core.Application.Common;
using Core.Application.Localization;
using Venue.Domain.ConflictEngine;

namespace Venue.Application.Services;

/// <summary>
/// Maps a rejected <see cref="ConflictEvaluation"/> (a domain-level identifier, not the wire-level
/// API error taxonomy — see <see cref="ConflictReasonCode"/>'s own doc comment) to the typed,
/// localized <see cref="Error"/> a command handler returns. Extracted from
/// <c>CreateHoldCommandHandler</c> as its own small, focused mapping so that handler stays about
/// orchestration.
/// </summary>
public static class ConflictRejectionMapper
{
    /// <summary>
    /// Translates a domain-level <see cref="ConflictEvaluation"/> rejection into a localized <see cref="Error"/>.
    /// </summary>
    public static Error ToError(ConflictEvaluation evaluation, ILocalizer l) =>
        evaluation.ReasonCode switch
        {
            ConflictReasonCode.AvailabilityNotOpen => Error.Conflict(
                ErrorCodes.OperationConflict,
                l["booking.availabilityNotOpen"]
            ),
            ConflictReasonCode.ExclusiveOverlap or ConflictReasonCode.SharedCapacityExceeded =>
                Error.Conflict(ErrorCodes.OperationConflict, l["booking.resourceUnavailable"]),
            ConflictReasonCode.CapacityPolicyMissing => Error.Validation(
                ErrorCodes.ValidationFailed,
                l["booking.capacityPolicyMissing"]
            ),
            _ => Error.Conflict(ErrorCodes.OperationConflict, evaluation.Explanation),
        };
}
