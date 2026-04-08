using Core.Application.Abstractions;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace Core.Infrastructure.Persistence;

/// <summary>
/// EF Core ValueConverter for deterministic field encryption.
/// Transparent to handlers — they see plaintext, DB stores deterministic ciphertext.
///
/// Usage in entity configuration:
///   builder.Property(x => x.Email)
///       .HasConversion(new DeterministicEncryptedStringConverter(encryptionService))
///       .HasMaxLength(512);
///
/// Enables exact-match queries: WHERE Email = encrypt("john@email.com")
/// </summary>
public class DeterministicEncryptedStringConverter : ValueConverter<string?, string?>
{
    public DeterministicEncryptedStringConverter(IFieldEncryptionService encryptionService)
        : base(
            v => v == null ? null : encryptionService.EncryptDeterministic(v),
            v => v == null ? null : encryptionService.TryDecryptDeterministic(v) ?? v
        )
    {
    }
}

/// <summary>
/// EF Core ValueConverter for random (non-deterministic) field encryption.
/// Transparent to handlers — they see plaintext, DB stores random ciphertext.
///
/// Usage in entity configuration:
///   builder.Property(x => x.NationalId)
///       .HasConversion(new RandomEncryptedStringConverter(encryptionService))
///       .HasMaxLength(512);
///
/// NOT searchable — each encryption produces different output.
/// Maximum security for fields that are never queried.
/// </summary>
public class RandomEncryptedStringConverter : ValueConverter<string?, string?>
{
    public RandomEncryptedStringConverter(IFieldEncryptionService encryptionService)
        : base(
            v => v == null ? null : encryptionService.EncryptRandom(v),
            v => v == null ? null : encryptionService.TryDecryptRandom(v) ?? v
        )
    {
    }
}
