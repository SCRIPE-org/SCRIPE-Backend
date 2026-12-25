using System.Text.RegularExpressions;
using Core.Application.Common;
using Hrms.Application.DTOs;

namespace Hrms.Application.Common;

public static partial class PersonalRecordMaskingHelper
{
    public static bool IsMaskedPlaceholder(string? value) =>
        !string.IsNullOrWhiteSpace(value) && value.Contains('*', StringComparison.Ordinal);

    public static bool IsValidMaskedShape(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
            return false;
        var trimmed = value.Trim();
        return HeadTailMaskRegex().IsMatch(trimmed);
    }

    public static bool TryResolveSensitiveField(
        string? submitted,
        string? existingRaw,
        Func<string?, string?> maskFunc,
        bool canViewSensitive,
        string fieldLabel,
        out string? resolved,
        out Error? error,
        bool isFieldProvided = true,
        bool isExplicitClear = false
    )
    {
        error = null;

        if (isExplicitClear)
        {
            if (!canViewSensitive)
            {
                resolved = null;
                error = Error.Forbidden(
                    "SensitiveFieldClearForbidden",
                    $"You do not have permission to clear {fieldLabel}."
                );
                return false;
            }

            resolved = null;
            return true;
        }

        if (!isFieldProvided)
        {
            resolved = existingRaw;
            return true;
        }

        var trimmed = string.IsNullOrWhiteSpace(submitted) ? null : submitted.Trim();

        if (IsMaskedPlaceholder(trimmed))
        {
            if (
                !string.IsNullOrWhiteSpace(existingRaw)
                && string.Equals(trimmed, maskFunc(existingRaw), StringComparison.Ordinal)
            )
            {
                resolved = existingRaw;
                return true;
            }

            resolved = null;
            error = Error.Validation(
                "InvalidMaskedValue",
                $"{fieldLabel} cannot contain masked placeholder characters ('*')."
            );
            return false;
        }

        if (!canViewSensitive && !string.IsNullOrWhiteSpace(existingRaw) && trimmed is null)
        {
            resolved = existingRaw;
            return true;
        }

        resolved = trimmed;
        return true;
    }

    [GeneratedRegex(@"^(?:[A-Za-z0-9]{0,4}\*+[^*\s]{0,4}|\*+)$")]
    private static partial Regex HeadTailMaskRegex();

    public static StaffPersonalRecordResponse ApplyMasking(
        StaffPersonalRecordResponse response,
        bool canViewSensitive
    )
    {
        if (canViewSensitive)
        {
            return response with { IsMasked = false };
        }

        return response with
        {
            NationalId = MaskNationalId(response.NationalId),
            SocialInsuranceNumber = MaskGeneric(response.SocialInsuranceNumber, visibleTail: 3),
            TaxId = MaskGeneric(response.TaxId, visibleTail: 3),
            BankAccountNumber = MaskGeneric(response.BankAccountNumber, visibleTail: 4),
            Iban = MaskIban(response.Iban),
            IsMasked = true,
        };
    }

    public static string? MaskNationalId(string? nationalId)
    {
        if (string.IsNullOrWhiteSpace(nationalId))
            return nationalId;
        var trimmed = nationalId.Trim();
        // Egyptian National ID & generic identifiers: zero prefix digits exposed.
        // Prevents recovering Century, Date of Birth (YYMMDD), or Governorate code from exposed prefixes.
        // Retains minimal trailing characters (last 4 digits) for verification if length permits.
        return MaskGeneric(trimmed, visibleHead: 0, visibleTail: 4);
    }

    public static string? MaskIban(string? iban)
    {
        if (string.IsNullOrWhiteSpace(iban))
            return iban;
        var trimmed = iban.Trim();
        if (trimmed.Length <= 8)
        {
            return new string('*', trimmed.Length);
        }

        // Keep first 4 (country + check digits), mask middle, keep last 4
        var head = trimmed[..4];
        var tail = trimmed[^4..];
        var middleMask = new string('*', Math.Max(4, trimmed.Length - 8));
        return $"{head}{middleMask}{tail}";
    }

    public static string? MaskIdentifier(string? value) =>
        MaskGeneric(value, visibleHead: 0, visibleTail: 4);

    public static string? MaskGeneric(string? value, int visibleHead = 0, int visibleTail = 4)
    {
        if (string.IsNullOrWhiteSpace(value))
            return value;
        var trimmed = value.Trim();
        if (trimmed.Length <= visibleHead + visibleTail)
        {
            return new string('*', trimmed.Length);
        }

        var head = visibleHead > 0 ? trimmed[..visibleHead] : string.Empty;
        var tail = visibleTail > 0 ? trimmed[^visibleTail..] : string.Empty;
        var maskLen = trimmed.Length - visibleHead - visibleTail;
        return $"{head}{new string('*', maskLen)}{tail}";
    }
}
