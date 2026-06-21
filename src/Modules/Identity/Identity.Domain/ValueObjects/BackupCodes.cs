using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using Core.Domain.Primitives;

namespace Identity.Domain.ValueObjects;

/// <summary>
/// Value Object encapsulating the collection of hashed 2FA backup codes.
/// Enforces immutability and behavior for validating/consuming codes.
/// </summary>
public sealed class BackupCodes : ValueObject
{
    private readonly List<string> _hashedCodes;

    private BackupCodes(List<string> hashedCodes)
    {
        _hashedCodes = hashedCodes ?? new List<string>();
    }

    public static BackupCodes Create(List<string> hashedCodes)
    {
        return new BackupCodes(hashedCodes);
    }

    public static BackupCodes CreateEmpty()
    {
        return new BackupCodes(new List<string>());
    }

    public static BackupCodes Deserialize(string? json)
    {
        if (string.IsNullOrEmpty(json))
        {
            return CreateEmpty();
        }
        try
        {
            var list = JsonSerializer.Deserialize<List<string>>(json);
            return new BackupCodes(list ?? new List<string>());
        }
        catch
        {
            return CreateEmpty();
        }
    }

    public string Serialize()
    {
        return JsonSerializer.Serialize(_hashedCodes);
    }

    public bool Contains(string hashedCode)
    {
        return _hashedCodes.Contains(hashedCode);
    }

    public bool Consume(string hashedCode)
    {
        if (_hashedCodes.Contains(hashedCode))
        {
            _hashedCodes.Remove(hashedCode);
            return true;
        }
        return false;
    }

    public IReadOnlyList<string> HashedCodes => _hashedCodes.AsReadOnly();

    protected override IEnumerable<object?> GetEqualityComponents()
    {
        foreach (var code in _hashedCodes.OrderBy(x => x))
        {
            yield return code;
        }
    }
}
