using AstraFlow.Mapper;
using Core.Application.Abstractions;

namespace Core.Application.Security;

/// <summary>
/// Connects AstraFlow secure ID mapping to the configured NEXORA ID encryption service.
/// </summary>
public sealed class NexoraSecureIdCodec : ISecureIdCodec
{
    private readonly IIdEncryptionService _idEncryption;

    /// <summary>
    /// Creates a secure ID codec backed by the application ID encryption service.
    /// </summary>
    /// <param name="idEncryption">The configured ID encryption service.</param>
    public NexoraSecureIdCodec(IIdEncryptionService idEncryption)
    {
        _idEncryption = idEncryption;
    }

    /// <inheritdoc />
    public string Encrypt(Guid id) => _idEncryption.Encrypt(id);

    /// <inheritdoc />
    public Guid? TryDecrypt(string? encryptedId) =>
        string.IsNullOrWhiteSpace(encryptedId) ? null : _idEncryption.TryDecrypt(encryptedId);
}
