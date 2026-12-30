using API.Controllers;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace Media.Application.Tests;

/// <summary>
/// /uploads/image and /uploads/video are the two paths that can attach an uploaded file to a
/// record by writing <c>MediaFile</c>'s owner pair. Until this task nothing wrote that pair
/// anywhere in the solution: <c>MediaFileRegistration.Owner</c> existed, every one of the six
/// call sites omitted it, and <c>MediaFileRegistrar</c> did not copy it onto the row — so the
/// Wave 3.4 owner-pair fence refused every File and Image custom-field write, and the P-2
/// owner-scoped branch of <c>CanAccessFileQuery</c> was unreachable.
///
/// <para>
/// The owner pair is OPTIONAL and its absence must stay byte-for-byte what it was: a
/// library-style asset (tenant branding, folder assets) with a null pair, no extra query and
/// no extra permission. When SUPPLIED it is an authorization-bearing claim about another
/// module's record, so it runs the same gate <c>SaveEntityCustomFieldValuesCommandHandler</c>
/// runs — registered type, update permission on that type's own permission resource,
/// encrypted-id decryption, tenant-scoped existence — and these tests hold each arm of it.
/// </para>
///
/// <para>
/// Unit-level, constructing the controller directly the way <c>DownloadsControllerTests</c>
/// does: <c>[OperationalUserOnly]</c> and the rest of the pipeline are not in play here, which is the
/// point — every refusal below is enforced by the action body itself, not by an attribute a
/// future route change could drop.
/// </para>
/// </summary>
public sealed class UploadsControllerOwnerPairTests
{
    private const string OwnerTypeKey = "hrms.staff-member";
    private const string OwnerPermissionResource = "staff-members";
    private const string EncryptedOwnerId = "ENC-owner-id";
    private const string SavedUrl = "/api/files/image/waiver_abc.png";

    private readonly IUploadService _uploadService = Substitute.For<IUploadService>();
    private readonly IFileService _fileService = Substitute.For<IFileService>();
    private readonly IMediaFileRegistrar _registrar = Substitute.For<IMediaFileRegistrar>();
    private readonly ICurrentUser _currentUser = Substitute.For<ICurrentUser>();
    private readonly IEntityTypeRegistry _entityTypes = Substitute.For<IEntityTypeRegistry>();
    private readonly IEntityExistenceRegistry _existence =
        Substitute.For<IEntityExistenceRegistry>();
    private readonly IIdEncryptionService _idEncryption = Substitute.For<IIdEncryptionService>();
    private readonly ILocalizer _localizer = Substitute.For<ILocalizer>();
    private readonly UploadsController _controller;

    private readonly Guid _tenantId = Guid.NewGuid();
    private readonly Guid _ownerId = Guid.NewGuid();

    public UploadsControllerOwnerPairTests()
    {
        // The happy path, so each test below can break exactly one thing. Named permission
        // rather than a blanket permit: a gate rewritten to consult the wrong resource must
        // fail these tests instead of sailing through them.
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

        _fileService.GenerateUniqueFileName(Arg.Any<string>()).Returns("waiver_abc.png");
        _fileService
            .SaveFileAsync(
                Arg.Any<Stream>(),
                Arg.Any<string>(),
                Arg.Any<string>(),
                Arg.Any<string?>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(SavedUrl);

        _controller = new UploadsController(
            _uploadService,
            _fileService,
            _registrar,
            _currentUser,
            _entityTypes,
            _existence,
            _idEncryption,
            _localizer
        );
    }

    private static IFormFile PngFile()
    {
        var file = Substitute.For<IFormFile>();
        file.FileName.Returns("waiver.png");
        file.ContentType.Returns("image/png");
        file.Length.Returns(1024);
        file.OpenReadStream().Returns(_ => new MemoryStream([1, 2, 3, 4]));
        return file;
    }

    private static IFormFile Mp4File()
    {
        var file = Substitute.For<IFormFile>();
        file.FileName.Returns("drill.mp4");
        file.ContentType.Returns("video/mp4");
        file.Length.Returns(2048);
        file.OpenReadStream().Returns(_ => new MemoryStream([1, 2, 3, 4]));
        return file;
    }

    /// <summary>Captures the single registration the action makes, or null if it made none.</summary>
    private MediaFileRegistration? CapturedRegistration()
    {
        var calls = _registrar
            .ReceivedCalls()
            .Where(c => c.GetMethodInfo().Name == nameof(IMediaFileRegistrar.RegisterAsync))
            .ToList();
        return calls.Count == 0 ? null : (MediaFileRegistration?)calls[^1].GetArguments()[0];
    }

    private async Task AssertNothingWasStoredAsync()
    {
        await _fileService
            .DidNotReceive()
            .SaveFileAsync(
                Arg.Any<Stream>(),
                Arg.Any<string>(),
                Arg.Any<string>(),
                Arg.Any<string?>(),
                Arg.Any<CancellationToken>()
            );
        await _registrar
            .DidNotReceive()
            .RegisterAsync(Arg.Any<MediaFileRegistration>(), Arg.Any<CancellationToken>());
    }

    private static ErrorResponse ErrorBodyOf(IActionResult result, int expectedStatus)
    {
        var objectResult = result.Should().BeOfTypeAndWhich<ObjectResult>().Subject;
        objectResult.StatusCode.Should().Be(expectedStatus);
        return objectResult.Value.Should().BeOfTypeAndWhich<ErrorResponse>().Subject;
    }

    // ── The absent pair: today's behaviour for every existing caller ────────────────────

    /// <summary>
    /// The pre-P-2 shape. Registers with a null Owner, and — just as importantly — never
    /// touches the registry, the decrypter, the existence checker or the permission set,
    /// because an upload with no owner pair makes no claim about any record.
    ///
    /// Turns red on: making the owner pair mandatory, or running any arm of the gate before
    /// the <c>form.IsAbsent</c> short-circuit in <c>ResolveUploadOwnerAsync</c>.
    /// </summary>
    [Fact]
    public async Task UploadImage_WithNoOwnerFields_RegistersWithNoOwnerAndRunsNoGate()
    {
        var result = await _controller.UploadImage(
            PngFile(),
            new MediaUploadOwnerForm(),
            CancellationToken.None
        );

        result
            .Should()
            .BeOfTypeAndWhich<OkObjectResult>()
            .Which.Value.Should()
            .BeOfTypeAndWhich<MediaUploadResult>()
            .Which.Url.Should()
            .Be(SavedUrl);

        var registration = CapturedRegistration();
        registration.Should().NotBeNull();
        registration!.Owner.Should().BeNull();
        registration.TenantId.Should().Be(_tenantId);

        _entityTypes.DidNotReceiveWithAnyArgs().Get(default!);
        _idEncryption.DidNotReceiveWithAnyArgs().TryDecrypt(default!);
        await _existence
            .DidNotReceiveWithAnyArgs()
            .ExistsAsync(default!, default, default, default);
        _currentUser.DidNotReceiveWithAnyArgs().HasPermission(default!);
    }

    /// <summary>
    /// An entirely absent complex parameter. MVC constructs one for a top-level
    /// <c>[FromForm]</c> parameter, so in practice the action receives an all-null instance
    /// rather than null — but the action must not depend on that, since the two spellings of
    /// "no owner" have to behave identically.
    /// </summary>
    [Fact]
    public async Task UploadImage_WithNullOwnerParameter_BehavesAsNoOwner()
    {
        var result = await _controller.UploadImage(PngFile(), null, CancellationToken.None);

        result.Should().BeOfType<OkObjectResult>();
        CapturedRegistration()!.Owner.Should().BeNull();
    }

    /// <summary>
    /// Empty strings are what a form serializer emits for "no value". Treating them as
    /// supplied would turn every such upload into a half-supplied 400.
    /// </summary>
    [Fact]
    public async Task UploadImage_WithBlankOwnerFields_BehavesAsNoOwner()
    {
        var owner = new MediaUploadOwnerForm { OwnerEntityTypeKey = "", OwnerEntityId = "   " };

        var result = await _controller.UploadImage(PngFile(), owner, CancellationToken.None);

        result.Should().BeOfType<OkObjectResult>();
        CapturedRegistration()!.Owner.Should().BeNull();
    }

    // ── The supplied pair: accepted ─────────────────────────────────────────────────────

    /// <summary>
    /// The whole point of the change: a validated pair reaches the registrar as one
    /// <c>MediaFileOwner</c>, which <c>MediaFileRegistrar</c> then writes to both columns.
    /// The key stored is the REGISTRY'S canonical spelling, not the caller's — the same key
    /// is handed to <c>IEntityExistenceRegistry</c>, whose per-module checkers switch on the
    /// exact string, and it is later compared against the record being edited.
    ///
    /// Turns red on: passing <c>form.OwnerEntityTypeKey</c> instead of <c>entityType.Key</c>
    /// into either <c>ExistsAsync</c> or the <c>MediaFileOwner</c>.
    /// </summary>
    [Fact]
    public async Task UploadImage_WithValidOwnerPair_RegistersTheCanonicalKeyAndDecryptedId()
    {
        // Deliberately mis-cased: IEntityTypeRegistry resolves case-insensitively.
        var owner = new MediaUploadOwnerForm
        {
            OwnerEntityTypeKey = "HRMS.Staff-Member",
            OwnerEntityId = EncryptedOwnerId,
        };

        var result = await _controller.UploadImage(PngFile(), owner, CancellationToken.None);

        result.Should().BeOfType<OkObjectResult>();

        var registration = CapturedRegistration();
        registration.Should().NotBeNull();
        registration!.Owner.Should().NotBeNull();
        registration.Owner!.EntityTypeKey.Should().Be(OwnerTypeKey);
        registration.Owner.EntityId.Should().Be(_ownerId);

        // Existence was checked against the trusted tenant context, not anything from the body.
        await _existence
            .Received(1)
            .ExistsAsync(OwnerTypeKey, _ownerId, _tenantId, Arg.Any<CancellationToken>());
    }

    /// <summary>The video endpoint takes the same pair on the same terms.</summary>
    [Fact]
    public async Task UploadVideo_WithValidOwnerPair_RegistersTheOwner()
    {
        var owner = new MediaUploadOwnerForm
        {
            OwnerEntityTypeKey = OwnerTypeKey,
            OwnerEntityId = EncryptedOwnerId,
        };

        var result = await _controller.UploadVideo(Mp4File(), owner, CancellationToken.None);

        result.Should().BeOfType<OkObjectResult>();
        CapturedRegistration()!.Owner.Should().Be(new MediaFileOwner(OwnerTypeKey, _ownerId));
    }

    // ── The supplied pair: refused ──────────────────────────────────────────────────────

    /// <summary>
    /// A key no module registered. Mirrors the custom-field save handler's first gate, code
    /// and message included, so the two paths cannot disagree about what a bad owner
    /// reference is. 422 because <c>ErrorResponse.FromError</c> maps Validation there.
    ///
    /// Turns red on: dropping the <c>_entityTypes.Get(...) is null</c> arm from
    /// <c>ResolveUploadOwnerAsync</c>.
    /// </summary>
    [Fact]
    public async Task UploadImage_WithUnregisteredEntityType_IsRefusedBeforeAnythingIsStored()
    {
        var owner = new MediaUploadOwnerForm
        {
            OwnerEntityTypeKey = "not.a.registered.type",
            OwnerEntityId = EncryptedOwnerId,
        };

        var result = await _controller.UploadImage(PngFile(), owner, CancellationToken.None);

        ErrorBodyOf(result, StatusCodes.Status422UnprocessableEntity)
            .ErrorCode.Should()
            .Be(ErrorCodes.InvalidFormat);
        await AssertNothingWasStoredAsync();
    }

    /// <summary>
    /// An id that does not decrypt — a raw Guid, a truncated token, a tampered one. Refused
    /// as NotFound/INVALID_ID rather than echoed back, exactly as the custom-field handler
    /// does, so a probe learns nothing from the difference between "malformed" and "absent".
    ///
    /// Turns red on: dropping the <c>TryDecrypt</c> null/empty arm, or accepting a raw Guid.
    /// </summary>
    [Fact]
    public async Task UploadImage_WithAnIdThatDoesNotDecrypt_IsRefusedBeforeAnythingIsStored()
    {
        _idEncryption.TryDecrypt("garbage").Returns((Guid?)null);
        var owner = new MediaUploadOwnerForm
        {
            OwnerEntityTypeKey = OwnerTypeKey,
            OwnerEntityId = "garbage",
        };

        var result = await _controller.UploadImage(PngFile(), owner, CancellationToken.None);

        ErrorBodyOf(result, StatusCodes.Status404NotFound)
            .ErrorCode.Should()
            .Be(ErrorCodes.InvalidId);
        await AssertNothingWasStoredAsync();

        // Never reached the existence check with a garbage id.
        await _existence
            .DidNotReceiveWithAnyArgs()
            .ExistsAsync(default!, default, default, default);
    }

    /// <summary>
    /// A well-formed encrypted id that decrypts to the all-zero Guid. Refused on the same
    /// arm, because Guid.Empty is never a real row and letting it through would put a
    /// sentinel value in the owner column.
    /// </summary>
    [Fact]
    public async Task UploadImage_WithAnIdThatDecryptsToEmpty_IsRefused()
    {
        _idEncryption.TryDecrypt("zero").Returns(Guid.Empty);
        var owner = new MediaUploadOwnerForm
        {
            OwnerEntityTypeKey = OwnerTypeKey,
            OwnerEntityId = "zero",
        };

        var result = await _controller.UploadImage(PngFile(), owner, CancellationToken.None);

        ErrorBodyOf(result, StatusCodes.Status404NotFound)
            .ErrorCode.Should()
            .Be(ErrorCodes.InvalidId);
        await AssertNothingWasStoredAsync();
    }

    /// <summary>
    /// A registered type and a decryptable id naming a record that does not exist FOR THIS
    /// CALLER — the tenant-scoped existence check, run with ICurrentUser.EffectiveTenantId.
    /// This is the arm that stops one tenant attaching a file to another tenant's record,
    /// and it is also what makes the owner pair trustworthy to the two authorizers that
    /// later read it.
    ///
    /// Turns red on: dropping the <c>_existence.ExistsAsync</c> arm, or passing a tenant id
    /// from anywhere other than <c>ICurrentUser</c>.
    /// </summary>
    [Fact]
    public async Task UploadImage_WhenTheRecordDoesNotExistForThisCaller_IsRefusedBeforeAnythingIsStored()
    {
        _existence
            .ExistsAsync(OwnerTypeKey, _ownerId, _tenantId, Arg.Any<CancellationToken>())
            .Returns(false);
        var owner = new MediaUploadOwnerForm
        {
            OwnerEntityTypeKey = OwnerTypeKey,
            OwnerEntityId = EncryptedOwnerId,
        };

        var result = await _controller.UploadImage(PngFile(), owner, CancellationToken.None);

        ErrorBodyOf(result, StatusCodes.Status404NotFound)
            .ErrorCode.Should()
            .Be(ErrorCodes.NotFound);
        await AssertNothingWasStoredAsync();
    }

    /// <summary>
    /// Existence proves tenancy but not write authority. Attaching a file to a record widens
    /// who may read that file — <c>CanAccessFileQuery</c>'s P-2 branch grants the download to
    /// anyone who can READ the owning record, with no second permission check anywhere — so
    /// minting the claim requires update permission on the owning type's own resource, the
    /// same permission the custom-field save path demands.
    ///
    /// Turns red on: dropping the <c>HasPermission($"{PermissionResource}.update")</c> arm,
    /// or checking a different resource (e.g. "medias.update", or Custom Fields' own).
    /// </summary>
    [Fact]
    public async Task UploadImage_WithoutUpdatePermissionOnTheOwningRecord_IsRefused()
    {
        _currentUser.HasPermission($"{OwnerPermissionResource}.update").Returns(false);
        var owner = new MediaUploadOwnerForm
        {
            OwnerEntityTypeKey = OwnerTypeKey,
            OwnerEntityId = EncryptedOwnerId,
        };

        var result = await _controller.UploadImage(PngFile(), owner, CancellationToken.None);

        ErrorBodyOf(result, StatusCodes.Status403Forbidden)
            .ErrorCode.Should()
            .Be(ErrorCodes.Forbidden);
        await AssertNothingWasStoredAsync();

        // Refused before the id was even decrypted: an unauthorized caller learns nothing
        // about whether the id it guessed was well-formed.
        _idEncryption.DidNotReceiveWithAnyArgs().TryDecrypt(default!);
    }

    // ── The half-supplied pair ──────────────────────────────────────────────────────────

    /// <summary>
    /// One half only, in both directions. Refused with a plain 400 — a malformed request
    /// shape, in the same style as this controller's "No file provided" — and never
    /// half-honoured. Silently dropping the supplied half would return 200 for an upload the
    /// caller believes is attached to a record, and the resulting unowned row is the WEAKER
    /// state: <c>CanAccessFileQuery</c> reads a null pair as "tenant filter alone decides".
    ///
    /// Turns red on: replacing the <c>IsHalfSupplied</c> refusal with a fallthrough that
    /// treats a half-supplied pair as absent, or with two loose optionals that let one half
    /// reach <c>MediaFileRegistration</c>.
    /// </summary>
    [Theory]
    [InlineData(OwnerTypeKey, null)]
    [InlineData(null, EncryptedOwnerId)]
    [InlineData(OwnerTypeKey, "")]
    [InlineData("  ", EncryptedOwnerId)]
    public async Task UploadImage_WithAHalfSuppliedOwnerPair_IsRefusedWith400(
        string? key,
        string? id
    )
    {
        var owner = new MediaUploadOwnerForm { OwnerEntityTypeKey = key, OwnerEntityId = id };

        var result = await _controller.UploadImage(PngFile(), owner, CancellationToken.None);

        result.Should().BeOfType<BadRequestObjectResult>();
        await AssertNothingWasStoredAsync();
    }

    /// <summary>The video endpoint refuses a half-supplied pair identically.</summary>
    [Fact]
    public async Task UploadVideo_WithAHalfSuppliedOwnerPair_IsRefusedWith400()
    {
        var owner = new MediaUploadOwnerForm { OwnerEntityTypeKey = OwnerTypeKey };

        var result = await _controller.UploadVideo(Mp4File(), owner, CancellationToken.None);

        result.Should().BeOfType<BadRequestObjectResult>();
        await AssertNothingWasStoredAsync();
    }

    // ── Ordering: the file checks still come first ──────────────────────────────────────

    /// <summary>
    /// A rejected file type is still reported as a rejected file type, not as an owner
    /// problem — the pre-existing validation must keep its place ahead of the new gate, so a
    /// caller with two mistakes hears about the one they can see.
    /// </summary>
    [Fact]
    public async Task UploadImage_WithADisallowedExtension_StillFailsOnTheFileNotTheOwner()
    {
        var file = Substitute.For<IFormFile>();
        file.FileName.Returns("payload.exe");
        file.ContentType.Returns("application/octet-stream");
        file.Length.Returns(64);

        var owner = new MediaUploadOwnerForm { OwnerEntityTypeKey = OwnerTypeKey };

        var result = await _controller.UploadImage(file, owner, CancellationToken.None);

        result
            .Should()
            .BeOfTypeAndWhich<BadRequestObjectResult>()
            .Which.Value!.ToString()
            .Should()
            .Contain("not allowed");
        await AssertNothingWasStoredAsync();
    }
}
