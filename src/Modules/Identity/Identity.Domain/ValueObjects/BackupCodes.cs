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

    /// <summary>
    /// Creates a <see cref="BackupCodes"/> value object from an existing list of hashed backup codes.
    /// </summary>
    /// <param name="hashedCodes">The collection of hashed backup codes.</param>
    /// <returns>A new <see cref="BackupCodes"/> instance wrapping the provided hashes.</returns>
    public static BackupCodes Create(List<string> hashedCodes)
    {
        return new BackupCodes(hashedCodes);
    }

    /// <summary>
    /// Creates an empty <see cref="BackupCodes"/> value object with no codes.
    /// </summary>
    /// <returns>An empty <see cref="BackupCodes"/> instance.</returns>
    public static BackupCodes CreateEmpty()
    {
        return new BackupCodes(new List<string>());
    }

    /// <summary>
    /// Deserializes a JSON array string into a <see cref="BackupCodes"/> value object,
    /// returning an empty instance if the payload is null, empty, or invalid JSON.
    /// </summary>
    /// <param name="json">The serialized JSON string containing hashed backup codes.</param>
    /// <returns>The deserialized <see cref="BackupCodes"/> instance.</returns>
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

    /// <summary>
    /// Serializes the remaining hashed backup codes into a JSON array string.
    /// </summary>
    /// <returns>A JSON string representing the remaining hashed backup codes.</returns>
    public string Serialize()
    {
        return JsonSerializer.Serialize(_hashedCodes);
    }

    /// <summary>
    /// Determines whether the specified hashed backup code exists in this collection.
    /// </summary>
    /// <param name="hashedCode">The hashed backup code to check.</param>
    /// <returns><c>true</c> if the hashed code is present; otherwise, <c>false</c>.</returns>
    public bool Contains(string hashedCode)
    {
        return _hashedCodes.Contains(hashedCode);
    }

    /// <summary>
    /// Validates and removes the specified hashed backup code so it cannot be reused.
    /// </summary>
    /// <param name="hashedCode">The hashed backup code to consume.</param>
    /// <returns><c>true</c> if the code was found and removed; otherwise, <c>false</c>.</returns>
    public bool Consume(string hashedCode)
    {
        if (_hashedCodes.Contains(hashedCode))
        {
            _hashedCodes.Remove(hashedCode);
            return true;
        }
        return false;
    }

    /// <summary>
    /// Gets the read-only list of remaining hashed backup codes.
    /// </summary>
    public IReadOnlyList<string> HashedCodes => _hashedCodes.AsReadOnly();

    /// <summary>
    /// Returns the ordered sequence of hashed backup codes used for structural equality comparisons.
    /// </summary>
    /// <returns>An ordered sequence of equality components.</returns>
    protected override IEnumerable<object?> GetEqualityComponents()
    {
        foreach (var code in _hashedCodes.OrderBy(x => x))
        {
            yield return code;
        }
    }
}
