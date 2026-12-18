using System.Security.Cryptography;
using System.Text;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Domain.Entities;
using Identity.Application.Abstractions;

namespace Identity.Application.Commands.Account;

/// <summary>
/// Shared optimistic concurrency helpers for Account Console commands and queries.
/// </summary>
public static class AccountConcurrencyHelper
{
    /// <summary>
    /// Computes a deterministic concurrency token across a user's notification preference rows.
    /// </summary>
    /// <param name="preferences">Notification preference rows belonging to an administrator.</param>
    /// <returns>
    /// <see langword="null"/> when empty, the single row's <c>RowVersion</c> for one row,
    /// or a SHA-256 aggregate digest over ordered row IDs and versions for multiple rows.
    /// </returns>
    public static byte[]? ComputeNotificationToken(
        IReadOnlyList<NotificationPreference> preferences
    )
    {
        if (preferences.Count == 0)
            return null;

        var ordered = preferences.OrderBy(static p => p.Id).ToArray();

        if (ordered.Length == 1)
            return ordered[0].RowVersion is { Length: > 0 } single ? [.. single] : null;

        using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        foreach (var pref in ordered)
        {
            hash.AppendData(pref.Id.ToByteArray());
            if (pref.RowVersion is { Length: > 0 })
                hash.AppendData(pref.RowVersion);
            else
                hash.AppendData(Encoding.UTF8.GetBytes(pref.ModifiedAt?.Ticks.ToString() ?? "0"));
        }

        return hash.GetHashAndReset();
    }

    /// <summary>
    /// Returns <see langword="true"/> when <paramref name="current"/> matches <paramref name="expected"/>.
    /// </summary>
    /// <param name="current">Current persisted row version token.</param>
    /// <param name="expected">Expected row version token submitted by the client.</param>
    /// <returns><see langword="true"/> if both tokens are non-empty and byte-equal; otherwise <see langword="false"/>.</returns>
    public static bool MatchesVersion(byte[]? current, byte[]? expected) =>
        expected is { Length: > 0 }
        && current is { Length: > 0 }
        && current.SequenceEqual(expected);

    /// <summary>
    /// Saves unit-of-work changes and translates store concurrency exceptions into an HTTP 409 conflict error.
    /// </summary>
    /// <param name="unitOfWork">Identity unit of work committing pending changes.</param>
    /// <param name="conflictMessage">User-facing conflict message returned on concurrent modification.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns><see langword="null"/> when committed cleanly, or a conflict <see cref="Error"/>.</returns>
    public static async Task<Error?> SaveChangesOrConflictAsync(
        IIdentityUnitOfWork unitOfWork,
        string conflictMessage,
        CancellationToken ct
    )
    {
        try
        {
            await unitOfWork.SaveChangesAsync(ct);
            return null;
        }
        catch (Exception ex) when (ex.GetType().Name == "DbUpdateConcurrencyException")
        {
            return Error.Conflict(ErrorCodes.ConcurrencyConflict, $"CONFLICT: {conflictMessage}");
        }
    }

    /// <summary>
    /// Saves unit-of-work changes, mapping optimistic concurrency failures and (on first-insert races)
    /// unique-constraint <c>DbUpdateException</c> failures to HTTP 409 <see cref="ErrorCodes.ConcurrencyConflict"/>.
    /// </summary>
    public static async Task<Error?> SaveChangesOrConflictOnInsertRaceAsync(
        IIdentityUnitOfWork unitOfWork,
        bool allowDuplicateInsertConflict,
        string conflictMessage,
        CancellationToken ct
    )
    {
        try
        {
            await unitOfWork.SaveChangesAsync(ct);
            return null;
        }
        catch (Exception ex) when (ex.GetType().Name == "DbUpdateConcurrencyException")
        {
            return Error.Conflict(ErrorCodes.ConcurrencyConflict, $"CONFLICT: {conflictMessage}");
        }
        catch (Exception ex)
            when (allowDuplicateInsertConflict
                && ex.GetType().Name == "DbUpdateException"
                && IsUniqueConstraintViolation(ex)
            )
        {
            return Error.Conflict(ErrorCodes.ConcurrencyConflict, $"CONFLICT: {conflictMessage}");
        }
    }

    private static bool IsUniqueConstraintViolation(Exception ex)
    {
        for (var current = ex; current is not null; current = current.InnerException)
        {
            var sqlState = current.GetType().GetProperty("SqlState")?.GetValue(current) as string;
            if (string.Equals(sqlState, "23505", StringComparison.Ordinal))
                return true;

            var numberObj = current.GetType().GetProperty("Number")?.GetValue(current);
            if (numberObj is int num && num is 2601 or 2627 or 1)
                return true;

            var msg = current.Message;
            if (
                msg.Contains("UNIQUE constraint failed", StringComparison.OrdinalIgnoreCase)
                || msg.Contains("duplicate key", StringComparison.OrdinalIgnoreCase)
                || msg.Contains("unique constraint", StringComparison.OrdinalIgnoreCase)
                || msg.Contains("ORA-00001", StringComparison.OrdinalIgnoreCase)
                || msg.Contains("23505", StringComparison.OrdinalIgnoreCase)
            )
            {
                return true;
            }
        }

        return false;
    }
}
