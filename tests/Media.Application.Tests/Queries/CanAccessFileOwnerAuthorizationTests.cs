using System.Linq.Expressions;
using AstraFlow.Assertions;
using Core.Application.Abstractions;
using Core.Domain.Abstractions;
using Media.Application.Queries;
using Media.Domain.Entities;
using NSubstitute;
using Xunit;

namespace Media.Application.Tests.Queries;

/// <summary>
/// P-2. <c>CanAccessFileQuery</c> is the single chokepoint both download paths route through
/// (<c>DownloadsController</c> at the direct download and again at the session-creation call), so
/// owner authorization is enforced here once rather than at each call site.
///
/// <para>
/// The property under test: being able to view SOME media in a tenant must not mean being able to
/// fetch a document attached to a record the caller cannot open. For a youth sports product that
/// document is about a minor, which is why every branch below defaults to refusal.
/// </para>
/// </summary>
public class CanAccessFileOwnerAuthorizationTests
{
    private const string Path = "media/abc123.pdf";
    private const string OwnerType = "hrms.staff-member";
    private static readonly Guid OwnerId = Guid.NewGuid();

    private readonly IRepository<MediaFile, Guid> _files = Substitute.For<
        IRepository<MediaFile, Guid>
    >();
    private readonly IEntityReadAuthorizer _authorizer = Substitute.For<IEntityReadAuthorizer>();
    private readonly IDownloadService _downloads = Substitute.For<IDownloadService>();

    private DownloadQueryHandler Handler() => new(_downloads, _files, _authorizer);

    private void Rows(params MediaFile[] rows) =>
        _files
            .FindAsync(Arg.Any<Expression<Func<MediaFile, bool>>>(), Arg.Any<CancellationToken>())
            .Returns((IReadOnlyList<MediaFile>)rows);

    private static MediaFile File(string? ownerType = null, Guid? ownerId = null) =>
        new()
        {
            Id = Guid.NewGuid(),
            StoragePath = Path,
            PublicUrl = "/api/files/" + Path,
            OwnerEntityTypeKey = ownerType,
            OwnerEntityId = ownerId,
        };

    private Task<bool> Ask() => Handler().Handle(new CanAccessFileQuery(Path), default);

    // ── Library media keeps working exactly as before ─────────────────────────────────────────

    [Fact]
    public async Task An_ownerless_file_is_reachable_on_the_tenant_filter_alone()
    {
        // Folder assets and tenant branding have no owning record and must not start requiring one.
        Rows(File());

        (await Ask()).Should().BeTrue();
        await _authorizer
            .DidNotReceive()
            .CanReadAsync(Arg.Any<string>(), Arg.Any<Guid>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task A_path_matching_nothing_is_refused()
    {
        Rows();

        (await Ask()).Should().BeFalse();
    }

    // ── Owned media delegates the decision ───────────────────────────────────────────────────

    [Fact]
    public async Task An_owned_file_is_reachable_when_the_caller_can_read_the_owning_record()
    {
        Rows(File(OwnerType, OwnerId));
        _authorizer.CanReadAsync(OwnerType, OwnerId, Arg.Any<CancellationToken>()).Returns(true);

        (await Ask()).Should().BeTrue();
    }

    [Fact]
    public async Task An_owned_file_is_refused_when_the_caller_cannot_read_the_owning_record()
    {
        // The whole point of P-2. Before the owner columns existed, this caller would have been
        // granted the file on medias.view plus the tenant filter alone.
        Rows(File(OwnerType, OwnerId));
        _authorizer.CanReadAsync(OwnerType, OwnerId, Arg.Any<CancellationToken>()).Returns(false);

        (await Ask()).Should().BeFalse();
    }

    [Fact]
    public async Task The_owning_record_is_authorized_by_its_own_type_and_id()
    {
        // Not by the file's id, and not by a hardcoded type. Passing the wrong identifiers would make
        // every check answer about the wrong record.
        Rows(File(OwnerType, OwnerId));
        _authorizer
            .CanReadAsync(Arg.Any<string>(), Arg.Any<Guid>(), Arg.Any<CancellationToken>())
            .Returns(true);

        await Ask();

        await _authorizer
            .Received(1)
            .CanReadAsync(OwnerType, OwnerId, Arg.Any<CancellationToken>());
    }

    // ── Deny by default ──────────────────────────────────────────────────────────────────────

    [Theory]
    [InlineData(OwnerType, null)]
    [InlineData(null, true)]
    [InlineData("", true)]
    [InlineData("   ", true)]
    public async Task A_half_recorded_owner_is_refused_rather_than_treated_as_ownerless(
        string? ownerType,
        bool? hasId
    )
    {
        // The opposite of the obvious reading, and deliberately so. A row with one half of an owner
        // plainly INTENDS to be owned, so falling back to "no owner, allow" would let a half-written
        // or tampered row skip the very check it was meant to be subject to — and with no id there is
        // nothing to authorize against, so there is no safe way to allow it.
        //
        // MediaFileOwner makes this unreachable through the registration API; this covers a direct
        // database write or a future bug on some other path.
        Rows(File(ownerType, hasId == true ? OwnerId : null));
        _authorizer
            .CanReadAsync(Arg.Any<string>(), Arg.Any<Guid>(), Arg.Any<CancellationToken>())
            .Returns(true);

        (await Ask()).Should().BeFalse();
    }

    [Fact]
    public async Task An_owner_id_of_all_zeroes_is_refused()
    {
        Rows(File(OwnerType, Guid.Empty));
        _authorizer
            .CanReadAsync(Arg.Any<string>(), Arg.Any<Guid>(), Arg.Any<CancellationToken>())
            .Returns(true);

        (await Ask()).Should().BeFalse();
    }

    [Fact]
    public async Task A_blank_requested_path_is_refused_without_a_query()
    {
        (await Handler().Handle(new CanAccessFileQuery("  "), default)).Should().BeFalse();

        await _files
            .DidNotReceive()
            .FindAsync(Arg.Any<Expression<Func<MediaFile, bool>>>(), Arg.Any<CancellationToken>());
    }

    // ── More than one row can match one path ─────────────────────────────────────────────────

    [Fact]
    public async Task An_ownerless_row_grants_access_even_when_another_matching_row_is_owned()
    {
        // StoragePath can match one row while PublicUrl matches another. Considering only the first
        // candidate would deny a caller who is entitled through the second.
        Rows(File(OwnerType, OwnerId), File());
        _authorizer
            .CanReadAsync(Arg.Any<string>(), Arg.Any<Guid>(), Arg.Any<CancellationToken>())
            .Returns(false);

        (await Ask()).Should().BeTrue();
    }

    [Fact]
    public async Task One_authorized_owner_among_several_grants_access()
    {
        var reachable = Guid.NewGuid();
        Rows(File(OwnerType, OwnerId), File(OwnerType, reachable));
        _authorizer.CanReadAsync(OwnerType, OwnerId, Arg.Any<CancellationToken>()).Returns(false);
        _authorizer.CanReadAsync(OwnerType, reachable, Arg.Any<CancellationToken>()).Returns(true);

        (await Ask()).Should().BeTrue();
    }

    [Fact]
    public async Task Several_unreachable_owners_are_all_refused()
    {
        Rows(File(OwnerType, OwnerId), File(OwnerType, Guid.NewGuid()));
        _authorizer
            .CanReadAsync(Arg.Any<string>(), Arg.Any<Guid>(), Arg.Any<CancellationToken>())
            .Returns(false);

        (await Ask()).Should().BeFalse();
    }
}
