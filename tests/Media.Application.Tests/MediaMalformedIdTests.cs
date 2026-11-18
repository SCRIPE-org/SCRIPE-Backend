using AstraFlow.Mapper;
using Core.Application.Abstractions;
using AstraFlow.Mapper;
using AstraFlow.Testing;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Infrastructure.Services;
using Media.Application.Abstractions;
using Media.Application.Commands;
using Media.Application.Queries;
using Media.Domain.Interfaces;
using Microsoft.Extensions.Options;
using NSubstitute;

namespace Media.Application.Tests;

/// <summary>
/// Encrypted-id boundary regression coverage for the Media module (recovery
/// Batch 1). Same defect class as the Custom Fields incident: all three
/// id-taking handlers call the THROWING <see cref="IIdEncryptionService.Decrypt"/>,
/// so a malformed, tampered, stale (rotated-key) or foreign-purpose id produces
/// an uncontrolled HTTP 500 instead of the typed NotFound the handler already
/// intends to return.
///
/// The <c>if (id == Guid.Empty)</c> guard beneath each call is dead code for
/// malformed input: the real service throws before it can return anything.
///
/// These tests use the REAL <see cref="IdEncryptionService"/>. A substitute
/// configured to return <c>Guid.Empty</c> would only prove the substitute — that
/// is exactly how this defect shipped undetected across the codebase.
///
/// Contract: reports/system-recovery/SCRIPE_Encrypted_Id_Safe_Decode_Contract.md
/// case A (singular lookup) and case C (destructive: no mutation on failure).
/// </summary>
public sealed class MediaMalformedIdTests
{
    private readonly IIdEncryptionService _realIdEncryption = new IdEncryptionService(
        Options.Create(new IdEncryptionOptions())
    );

    /// <summary>An id encrypted under a DIFFERENT key — models key rotation and a stale bookmarked id.</summary>
    private readonly IIdEncryptionService _rotatedKeyEncryption = new IdEncryptionService(
        Options.Create(
            new IdEncryptionOptions { Key = "a-completely-different-recovery-test-key-0001" }
        )
    );

    public static TheoryData<string> BadIds() =>
        new()
        {
            "not-a-valid-encrypted-payload!!", // malformed base64
            "undefined", // the literal the frontend sends when a value is missing
            "", // empty payload -> "too short"
            "AAAA", // valid base64, invalid protected payload
        };

    private static ILocalizer Localizer()
    {
        var localizer = Substitute.For<ILocalizer>();
        localizer["entity.invalidId", Arg.Any<object>()].Returns("Invalid id");
        return localizer;
    }

    [Fact]
    public void RealIdEncryptionService_Decrypt_ThrowsOnMalformedInput()
    {
        // Precondition for every test below: Decrypt() throws, it does not
        // return Guid.Empty, so the existing guard cannot catch this.
        var act = () => _realIdEncryption.Decrypt("not-a-valid-encrypted-payload!!");
        act.Should().Throw<Exception>();
    }

    [Fact]
    public void RealIdEncryptionService_Decrypt_ThrowsOnIdEncryptedUnderAnotherKey()
    {
        var stale = _rotatedKeyEncryption.Encrypt(Guid.NewGuid());
        var act = () => _realIdEncryption.Decrypt(stale);
        act.Should().Throw<Exception>();
    }

    [Theory]
    [MemberData(nameof(BadIds))]
    public async Task GetMediasById_ReturnsInvalidId_NotThrow(string badId)
    {
        var handler = new GetMediasByIdQueryHandler(
            Substitute.For<IMediasRepository>(),
            _realIdEncryption,
            new SecureIdMapper(new TestSecureIdCodec()),
            Localizer()
        );

        var act = async () =>
            await handler.Handle(new GetMediasByIdQuery(badId), CancellationToken.None);
        await act.Should().NotThrowAsync();

        var result = await handler.Handle(new GetMediasByIdQuery(badId), CancellationToken.None);
        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.InvalidId);
    }

    [Theory]
    [MemberData(nameof(BadIds))]
    public async Task UpdateMedias_ReturnsInvalidId_AndDoesNotMutate(string badId)
    {
        var repository = Substitute.For<IMediasRepository>();
        var unitOfWork = Substitute.For<IMediaUnitOfWork>();

        var handler = new UpdateMediasCommandHandler(
            repository,
            _realIdEncryption,
            unitOfWork,
            Localizer()
        );
        var command = new UpdateMediasCommand(badId, "name", null, true);

        var act = async () => await handler.Handle(command, CancellationToken.None);
        await act.Should().NotThrowAsync();

        var result = await handler.Handle(command, CancellationToken.None);
        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.InvalidId);
        await unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Theory]
    [MemberData(nameof(BadIds))]
    public async Task DeleteMedias_ReturnsInvalidId_AndDoesNotMutate(string badId)
    {
        var repository = Substitute.For<IMediasRepository>();
        var unitOfWork = Substitute.For<IMediaUnitOfWork>();

        var handler = new DeleteMediasCommandHandler(
            repository,
            _realIdEncryption,
            unitOfWork,
            Localizer()
        );
        var command = new DeleteMediasCommand(badId);

        var act = async () => await handler.Handle(command, CancellationToken.None);
        await act.Should().NotThrowAsync();

        var result = await handler.Handle(command, CancellationToken.None);
        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.InvalidId);
        repository.DidNotReceive().Delete(Arg.Any<Media.Domain.Entities.Medias>());
        await unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task GetMediasById_StaleIdFromRotatedKey_ReturnsInvalidId_NotThrow()
    {
        var stale = _rotatedKeyEncryption.Encrypt(Guid.NewGuid());

        var handler = new GetMediasByIdQueryHandler(
            Substitute.For<IMediasRepository>(),
            _realIdEncryption,
            new SecureIdMapper(new TestSecureIdCodec()),
            Localizer()
        );

        var act = async () =>
            await handler.Handle(new GetMediasByIdQuery(stale), CancellationToken.None);
        await act.Should().NotThrowAsync();

        var result = await handler.Handle(new GetMediasByIdQuery(stale), CancellationToken.None);
        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.InvalidId);
    }

    [Fact]
    public async Task GetMediasById_WellFormedEncryptedGuidEmpty_ReturnsInvalidId()
    {
        // A well-formed payload that decodes to the zero guid is never a real
        // entity id; the contract requires it to be rejected on the same branch.
        var encryptedEmpty = _realIdEncryption.Encrypt(Guid.Empty);

        var handler = new GetMediasByIdQueryHandler(
            Substitute.For<IMediasRepository>(),
            _realIdEncryption,
            new SecureIdMapper(new TestSecureIdCodec()),
            Localizer()
        );

        var result = await handler.Handle(
            new GetMediasByIdQuery(encryptedEmpty),
            CancellationToken.None
        );
        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.InvalidId);
    }
}
