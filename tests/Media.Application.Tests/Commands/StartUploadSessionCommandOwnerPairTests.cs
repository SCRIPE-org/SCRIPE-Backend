using System;
using System.IO;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using AstraFlow.Assertions;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Domain.Abstractions;
using Media.Application.Abstractions;
using Media.Application.Commands;
using Media.Domain.Entities;
using NSubstitute;
using Xunit;

namespace Media.Application.Tests.Commands;

/// <summary>
/// <see cref="StartUploadSessionCommand"/>/<see cref="UploadChunkCommand"/> is the second of the
/// two upload surfaces that can attach a file to a record — the chunked one, distinct from (and
/// carrying its own copy of the same gate as) <c>UploadsController</c>'s <c>/uploads/image</c>
/// and <c>/uploads/video</c>. Before this task's chunked-flow fix, <c>UploadChunkCommandHandler</c>
/// built its <c>MediaFile</c> row directly with no owner columns at all, so a File/Image
/// custom-field value pointing at a chunk-uploaded file was refused identically to one pointing at
/// a pre-fix <c>/uploads/image</c> file.
///
/// <para>
/// The owner pair is resolved once, at session start, and carried through the session's on-disk
/// metadata (<see cref="UploadSessionMetadata"/>) to the row <c>UploadChunkCommandHandler</c>
/// creates when the last chunk lands — these tests hold the resolution half; the metadata-to-row
/// carry-through is covered in <c>UploadChunkCommandHandlerTests</c>.
/// </para>
/// </summary>
public sealed class StartUploadSessionCommandOwnerPairTests : IDisposable
{
    private const string OwnerTypeKey = "hrms.staff-member";
    private const string OwnerPermissionResource = "staff-members";
    private const string EncryptedOwnerId = "ENC-owner-id";

    private readonly IFeatureChecker _featureChecker = Substitute.For<IFeatureChecker>();
    private readonly IMediaStorageUsageReader _storageUsage =
        Substitute.For<IMediaStorageUsageReader>();
    private readonly IRepository<MediaFolder, Guid> _folders = Substitute.For<
        IRepository<MediaFolder, Guid>
    >();
    private readonly ICurrentUser _currentUser = Substitute.For<ICurrentUser>();
    private readonly IEntityTypeRegistry _entityTypes = Substitute.For<IEntityTypeRegistry>();
    private readonly IEntityExistenceRegistry _existence =
        Substitute.For<IEntityExistenceRegistry>();
    private readonly IIdEncryptionService _idEncryption = Substitute.For<IIdEncryptionService>();
    private readonly ILocalizer _localizer = Substitute.For<ILocalizer>();
    private readonly StartUploadSessionCommandHandler _handler;

    private readonly Guid _tenantId = Guid.NewGuid();
    private readonly Guid _ownerId = Guid.NewGuid();
    private string? _createdSessionDir;

    public StartUploadSessionCommandOwnerPairTests()
    {
        // The happy path, so each test breaks exactly one thing.
        _currentUser.EffectiveTenantId.Returns(_tenantId);
        _currentUser.HasPermission($"{OwnerPermissionResource}.update").Returns(true);

        _entityTypes
            .Get(
                Arg.Is<string>(k =>
                    string.Equals(k, OwnerTypeKey, StringComparison.OrdinalIgnoreCase)
                )
            )
            .Returns(
                new EntityTypeItem(
                    OwnerTypeKey,
                    "Hrms",
                    "Staff Member",
                    "عضو الفريق",
                    OwnerPermissionResource
                )
            );

        _idEncryption.TryDecrypt(EncryptedOwnerId).Returns(_ownerId);
        _existence
            .ExistsAsync(OwnerTypeKey, _ownerId, _tenantId, Arg.Any<CancellationToken>())
            .Returns(true);

        // Unlimited, so the happy-path tests reach the metadata write instead of tripping a
        // quota error unrelated to what this file is testing.
        _featureChecker
            .GetLimitAsync(Arg.Any<Guid>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(-1);

        _handler = new StartUploadSessionCommandHandler(
            _featureChecker,
            _storageUsage,
            _folders,
            _currentUser,
            _entityTypes,
            _existence,
            _idEncryption,
            _localizer
        );
    }

    public void Dispose()
    {
        if (_createdSessionDir is not null && Directory.Exists(_createdSessionDir))
        {
            Directory.Delete(_createdSessionDir, recursive: true);
        }
    }

    private static StartUploadSessionCommand Command(
        string? ownerTypeKey = null,
        string? ownerId = null
    ) =>
        new(
            Guid.NewGuid(),
            "evidence.pdf",
            "application/pdf",
            1024,
            1,
            null,
            ownerTypeKey,
            ownerId
        );

    private async Task<UploadSessionMetadata> ReadPersistedMetadataAsync(Guid sessionId)
    {
        _createdSessionDir = Path.Combine(
            Directory.GetCurrentDirectory(),
            "wwwroot",
            "temp",
            sessionId.ToString()
        );
        var json = await File.ReadAllTextAsync(Path.Combine(_createdSessionDir, "metadata.json"));
        return JsonSerializer.Deserialize<UploadSessionMetadata>(json)!;
    }

    // ── The absent pair: today's behaviour for every existing caller ────────────────────

    /// <summary>
    /// Turns red on: making the owner pair mandatory, or running any arm of the gate before the
    /// neither-half short-circuit in <c>ResolveOwnerAsync</c>.
    /// </summary>
    [Fact]
    public async Task NoOwnerFields_PersistsNullOwnerMetadata_AndRunsNoGate()
    {
        var result = await _handler.Handle(Command(), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        var metadata = await ReadPersistedMetadataAsync(result.Value.SessionId);
        metadata.OwnerEntityTypeKey.Should().BeNull();
        metadata.OwnerEntityId.Should().BeNull();

        _entityTypes.DidNotReceiveWithAnyArgs().Get(default!);
        _idEncryption.DidNotReceiveWithAnyArgs().TryDecrypt(default!);
        await _existence
            .DidNotReceiveWithAnyArgs()
            .ExistsAsync(default!, default, default, default);
        _currentUser.DidNotReceiveWithAnyArgs().HasPermission(default!);
    }

    // ── The supplied pair: accepted ─────────────────────────────────────────────────────

    /// <summary>
    /// Turns red on: passing the caller's raw <c>OwnerEntityTypeKey</c> instead of
    /// <c>entityType.Key</c> into the persisted metadata, or persisting the encrypted id instead
    /// of the decrypted one.
    /// </summary>
    [Fact]
    public async Task WithValidOwnerPair_PersistsTheCanonicalKeyAndDecryptedId()
    {
        // Deliberately mis-cased: IEntityTypeRegistry resolves case-insensitively.
        var result = await _handler.Handle(
            Command("HRMS.Staff-Member", EncryptedOwnerId),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
        var metadata = await ReadPersistedMetadataAsync(result.Value.SessionId);
        metadata.OwnerEntityTypeKey.Should().Be(OwnerTypeKey);
        metadata.OwnerEntityId.Should().Be(_ownerId);

        await _existence
            .Received(1)
            .ExistsAsync(OwnerTypeKey, _ownerId, _tenantId, Arg.Any<CancellationToken>());
    }

    // ── The supplied pair: refused ──────────────────────────────────────────────────────

    /// <summary>Turns red on: dropping the <c>entityTypes.Get(...) is null</c> arm.</summary>
    [Fact]
    public async Task WithUnregisteredEntityType_IsRefusedBeforeASessionIsCreated()
    {
        var result = await _handler.Handle(
            Command("not.a.registered.type", EncryptedOwnerId),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.InvalidFormat);
    }

    /// <summary>Turns red on: dropping the <c>TryDecrypt</c> null/empty arm, or accepting a raw Guid.</summary>
    [Fact]
    public async Task WithAnIdThatDoesNotDecrypt_IsRefusedBeforeASessionIsCreated()
    {
        _idEncryption.TryDecrypt("garbage").Returns((Guid?)null);

        var result = await _handler.Handle(
            Command(OwnerTypeKey, "garbage"),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.InvalidId);
        await _existence
            .DidNotReceiveWithAnyArgs()
            .ExistsAsync(default!, default, default, default);
    }

    /// <summary>An id that decrypts to the all-zero Guid is refused on the same arm.</summary>
    [Fact]
    public async Task WithAnIdThatDecryptsToEmpty_IsRefused()
    {
        _idEncryption.TryDecrypt("zero").Returns(Guid.Empty);

        var result = await _handler.Handle(Command(OwnerTypeKey, "zero"), CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.InvalidId);
    }

    /// <summary>
    /// Turns red on: dropping the <c>existence.ExistsAsync</c> arm, or passing a tenant id from
    /// anywhere other than <c>ICurrentUser.EffectiveTenantId</c>.
    /// </summary>
    [Fact]
    public async Task WhenTheRecordDoesNotExistForThisCaller_IsRefusedBeforeASessionIsCreated()
    {
        _existence
            .ExistsAsync(OwnerTypeKey, _ownerId, _tenantId, Arg.Any<CancellationToken>())
            .Returns(false);

        var result = await _handler.Handle(
            Command(OwnerTypeKey, EncryptedOwnerId),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.NotFound);
    }

    /// <summary>
    /// Existence proves tenancy but not write authority — see
    /// <c>UploadsController.ResolveUploadOwnerAsync</c>'s remarks for why update permission on
    /// the owning type's own resource is required. Turns red on: dropping the
    /// <c>HasPermission($"{PermissionResource}.update")</c> arm, or checking a different resource.
    /// </summary>
    [Fact]
    public async Task WithoutUpdatePermissionOnTheOwningRecord_IsRefused()
    {
        _currentUser.HasPermission($"{OwnerPermissionResource}.update").Returns(false);

        var result = await _handler.Handle(
            Command(OwnerTypeKey, EncryptedOwnerId),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.Forbidden);

        // Refused before the id was even decrypted.
        _idEncryption.DidNotReceiveWithAnyArgs().TryDecrypt(default!);
    }

    // ── The half-supplied pair ──────────────────────────────────────────────────────────

    /// <summary>
    /// Turns red on: replacing the half-supplied refusal with a fallthrough that treats a
    /// half-supplied pair as absent.
    /// </summary>
    [Theory]
    [InlineData(OwnerTypeKey, null)]
    [InlineData(null, EncryptedOwnerId)]
    [InlineData(OwnerTypeKey, "")]
    [InlineData("  ", EncryptedOwnerId)]
    public async Task WithAHalfSuppliedOwnerPair_IsRefused(string? key, string? id)
    {
        var result = await _handler.Handle(Command(key, id), CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.Required);
    }
}
