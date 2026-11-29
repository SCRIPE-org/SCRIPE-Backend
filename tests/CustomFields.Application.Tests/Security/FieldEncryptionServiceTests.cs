using System.Security.Cryptography;
using System.Text;
using AstraFlow.Assertions;
using CustomFields.Application.Abstractions;
using CustomFields.Domain.Enums;
using CustomFields.Infrastructure.Services;
using Microsoft.Extensions.Logging;
using NSubstitute;

namespace CustomFields.Application.Tests.Security;

public sealed class FieldEncryptionServiceTests
{
    private readonly IKeyManagementProvider _keyProvider = Substitute.For<IKeyManagementProvider>();
    private readonly ILogger<FieldEncryptionService> _logger = Substitute.For<
        ILogger<FieldEncryptionService>
    >();
    private readonly FieldEncryptionService _service;
    private readonly byte[] _masterKey1;
    private readonly byte[] _masterKey2;

    public FieldEncryptionServiceTests()
    {
        _masterKey1 = RandomNumberGenerator.GetBytes(32);
        _masterKey2 = RandomNumberGenerator.GetBytes(32);

        _keyProvider.GetActiveKeyId().Returns(1);
        _keyProvider.GetMasterKey(1).Returns(_masterKey1);
        _keyProvider.GetMasterKey(2).Returns(_masterKey2);
        _keyProvider.GetMinDecryptionVersion().Returns(1);
        _keyProvider
            .GetKeyCatalog()
            .Returns(new Dictionary<int, string> { [1] = "Primary-2026", [2] = "Secondary-2026" });

        _service = new FieldEncryptionService(_keyProvider, _logger);
    }

    [Fact]
    public void Encrypt_And_Decrypt_V2_Roundtrip_ShouldRestorePlaintext()
    {
        var tenantId = Guid.NewGuid();
        var tenantCode = "TENANT_ALPHA";
        var ownerId = Guid.NewGuid();
        var fieldId = Guid.NewGuid();
        var tenantVersion = 1;
        var tenantSecret = Convert.ToBase64String(RandomNumberGenerator.GetBytes(32));
        var plaintext = "TopSecretCustomerMedicalData#2026";

        var cipher = _service.Encrypt(
            plaintext,
            tenantId,
            tenantCode,
            ownerId,
            fieldId,
            tenantVersion,
            tenantSecret
        );

        cipher.Should().NotBeNullOrEmpty();
        _service.DetectFormat(cipher).Should().Be(EncryptionPayloadFormat.EnvelopeV2Binary);
        _service.ParsePlatformKeyId(cipher).Should().Be(1);
        _service.ParseTenantKeyVersion(cipher).Should().Be(1);

        var decrypted = _service.Decrypt(
            cipher,
            tenantId,
            tenantCode,
            ownerId,
            fieldId,
            tenantSecret
        );
        decrypted.Should().Be(plaintext);
    }

    [Fact]
    public void Decrypt_With_Tampered_OwnerId_ShouldReturnUnreadable()
    {
        var tenantId = Guid.NewGuid();
        var tenantCode = "TENANT_BETA";
        var ownerId = Guid.NewGuid();
        var fieldId = Guid.NewGuid();
        var tenantVersion = 1;
        var tenantSecret = Convert.ToBase64String(RandomNumberGenerator.GetBytes(32));
        var plaintext = "ConfidentialSalaryData-85000";

        var cipher = _service.Encrypt(
            plaintext,
            tenantId,
            tenantCode,
            ownerId,
            fieldId,
            tenantVersion,
            tenantSecret
        );

        // Attempt decryption with wrong ownerId (AAD mismatch)
        var tamperedOwnerId = Guid.NewGuid();
        var decrypted = _service.Decrypt(
            cipher,
            tenantId,
            tenantCode,
            tamperedOwnerId,
            fieldId,
            tenantSecret
        );
        decrypted.Should().Be("[ENCRYPTED_VALUE_UNREADABLE]");
        _service
            .CanDecrypt(cipher, tenantId, tenantCode, tamperedOwnerId, fieldId, tenantSecret)
            .Should()
            .BeFalse();
    }

    [Fact]
    public void Decrypt_With_Tampered_FieldId_ShouldReturnUnreadable()
    {
        var tenantId = Guid.NewGuid();
        var tenantCode = "TENANT_GAMMA";
        var ownerId = Guid.NewGuid();
        var fieldId = Guid.NewGuid();
        var tenantVersion = 1;
        var tenantSecret = Convert.ToBase64String(RandomNumberGenerator.GetBytes(32));

        var cipher = _service.Encrypt(
            "BankRouting987654321",
            tenantId,
            tenantCode,
            ownerId,
            fieldId,
            tenantVersion,
            tenantSecret
        );

        var tamperedFieldId = Guid.NewGuid();
        var decrypted = _service.Decrypt(
            cipher,
            tenantId,
            tenantCode,
            ownerId,
            tamperedFieldId,
            tenantSecret
        );
        decrypted.Should().Be("[ENCRYPTED_VALUE_UNREADABLE]");
        _service
            .CanDecrypt(cipher, tenantId, tenantCode, ownerId, tamperedFieldId, tenantSecret)
            .Should()
            .BeFalse();
    }

    [Fact]
    public void TenantSecret_Encryption_Roundtrip_ShouldSucceed()
    {
        var rawSecret = Convert.ToBase64String(RandomNumberGenerator.GetBytes(32));

        var encrypted = _service.EncryptTenantSecret(rawSecret, platformKeyId: 1);
        encrypted.Should().NotBeNullOrEmpty();

        var decrypted = _service.DecryptTenantSecret(encrypted, platformKeyId: 1);
        decrypted.Should().Be(rawSecret);
    }

    [Fact]
    public void Decrypt_Should_Handle_KeyRotation_Gracefully()
    {
        var tenantId = Guid.NewGuid();
        var tenantCode = "TENANT_DELTA";
        var ownerId = Guid.NewGuid();
        var fieldId = Guid.NewGuid();
        var tenantVersion = 1;
        var tenantSecret = Convert.ToBase64String(RandomNumberGenerator.GetBytes(32));
        var plaintext = "PreservedDataAcrossRotation";

        // Encrypt with platform key 1
        var cipher = _service.Encrypt(
            plaintext,
            tenantId,
            tenantCode,
            ownerId,
            fieldId,
            tenantVersion,
            tenantSecret
        );

        // Now simulate platform rotating to active key 2
        _keyProvider.GetActiveKeyId().Returns(2);

        // Decryption of cipher (which has keyId 1) should still succeed because key 1 is in catalog and >= MinDecryptionVersion
        var decrypted = _service.Decrypt(
            cipher,
            tenantId,
            tenantCode,
            ownerId,
            fieldId,
            tenantSecret
        );
        decrypted.Should().Be(plaintext);
    }

    [Fact]
    public void Plaintext_Or_Null_ShouldBePassedThroughSafely()
    {
        _service.IsEncrypted(null).Should().BeFalse();
        _service.IsEncrypted("regular plain string").Should().BeFalse();
        _service
            .Decrypt("regular plain string", Guid.NewGuid(), "T1", Guid.NewGuid(), Guid.NewGuid())
            .Should()
            .Be("regular plain string");
    }
}
