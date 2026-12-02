using Core.Application.Abstractions;
using Core.Application.Localization;
using CustomFields.Application.Abstractions;
using CustomFields.Application.OptionSets;
using CustomFields.Domain.Entities;
using CustomFields.Domain.Interfaces;

namespace CustomFields.Application.Tests.OptionSets;

public sealed class CreateOptionSetCommandHandlerTests
{
    private readonly IOptionSetRepository _sets = Substitute.For<IOptionSetRepository>();
    private readonly IIdEncryptionService _enc = Substitute.For<IIdEncryptionService>();
    private readonly ICustomFieldsUnitOfWork _uow = Substitute.For<ICustomFieldsUnitOfWork>();
    private readonly ICurrentUser _currentUser = Substitute.For<ICurrentUser>();
    private readonly ILocalizer _l = Substitute.For<ILocalizer>();
    private readonly CreateOptionSetCommandHandler _handler;

    public CreateOptionSetCommandHandlerTests()
    {
        _handler = new CreateOptionSetCommandHandler(_sets, _enc, _uow, _currentUser, _l);
    }

    private static CreateOptionSetCommand Command(
        bool isGlobal = false,
        string key = "countries"
    ) => new(key, "Countries", "الدول", "ISO 3166 country list", isGlobal);

    [Fact]
    public async Task Handle_StampsTheCallersTenant_AndReturnsTheCreatedRowsEncryptedId()
    {
        var tenantId = Guid.NewGuid();
        _currentUser.TenantId.Returns(tenantId);

        Guid? encrypted = null;
        _enc.Encrypt(Arg.Do<Guid>(g => encrypted = g)).Returns("enc");

        OptionSet? captured = null;
        await _sets.AddAsync(Arg.Do<OptionSet>(s => captured = s), Arg.Any<CancellationToken>());

        var result = await _handler.Handle(Command(), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.Should().Be("enc");
        captured.Should().NotBeNull();
        captured!.TenantId.Should().Be(tenantId);
        captured.StableKey.Should().Be("countries");
        encrypted.Should().Be(captured.Id, "the returned id must be the CREATED row's own id");
        await _uow.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_NeverSetsIsSystemManaged_EvenForASuperAdmin()
    {
        // The flag means "uneditable through this API by anyone", so a request able to set it could
        // mint a set nobody can subsequently fix, with no API path back. It is seed-data only, which
        // is why the command has no parameter for it at all.
        _currentUser.IsSuperAdmin.Returns(true);
        _currentUser.TenantId.Returns((Guid?)null);
        _enc.Encrypt(Arg.Any<Guid>()).Returns("enc");

        OptionSet? captured = null;
        await _sets.AddAsync(Arg.Do<OptionSet>(s => captured = s), Arg.Any<CancellationToken>());

        await _handler.Handle(Command(isGlobal: true), CancellationToken.None);

        captured!.IsSystemManaged.Should().BeFalse();
    }

    [Fact]
    public async Task Handle_RefusesGlobal_WhenTheCallerIsNotASuperAdmin()
    {
        _currentUser.TenantId.Returns(Guid.NewGuid());
        _currentUser.IsSuperAdmin.Returns(false);

        var result = await _handler.Handle(Command(isGlobal: true), CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.Forbidden);
        await _sets.DidNotReceive().AddAsync(Arg.Any<OptionSet>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_CreatesAPlatformOwnedSet_WhenASuperAdminAsksForGlobal()
    {
        _currentUser.TenantId.Returns(Guid.NewGuid());
        _currentUser.IsSuperAdmin.Returns(true);
        _enc.Encrypt(Arg.Any<Guid>()).Returns("enc");

        OptionSet? captured = null;
        await _sets.AddAsync(Arg.Do<OptionSet>(s => captured = s), Arg.Any<CancellationToken>());

        var result = await _handler.Handle(Command(isGlobal: true), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        // Ownership is DERIVED from TenantId. There is no ownership enum by design.
        captured!.TenantId.Should().BeNull();
    }

    // ── The stable-key guard ────────────────────────────────────────────────────────────────────

    [Fact]
    public async Task Handle_RefusesADuplicateStableKey()
    {
        _currentUser.TenantId.Returns(Guid.NewGuid());
        _sets.StableKeyExistsAsync("countries", null, Arg.Any<CancellationToken>()).Returns(true);

        var result = await _handler.Handle(Command(), CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.Unique);
        await _sets.DidNotReceive().AddAsync(Arg.Any<OptionSet>(), Arg.Any<CancellationToken>());
        await _uow.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_RefusesADuplicateStableKey_ForAPlatformOwnedSet()
    {
        // THE CASE THIS GUARD EXISTS FOR. A platform-owned set gets no database uniqueness protection
        // on any provider: the (TenantId, StableKey) unique index is auto-filtered to non-null on
        // SqlServer and Oracle and NULL-distinct on PostgreSql. If this handler let the write through,
        // nothing else would stop it -- two rows would end up claiming the same portable identity and
        // a schema export would contain both.
        _currentUser.IsSuperAdmin.Returns(true);
        _currentUser.TenantId.Returns((Guid?)null);
        _sets.StableKeyExistsAsync("countries", null, Arg.Any<CancellationToken>()).Returns(true);

        var result = await _handler.Handle(Command(isGlobal: true), CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.Unique);
        await _sets.DidNotReceive().AddAsync(Arg.Any<OptionSet>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ChecksTheTrimmedKey_NotTheRawOne()
    {
        // Otherwise " countries" would slip past a guard that already holds "countries" and then be
        // stored trimmed, producing the duplicate the guard just approved.
        _currentUser.TenantId.Returns(Guid.NewGuid());
        _sets.StableKeyExistsAsync("countries", null, Arg.Any<CancellationToken>()).Returns(true);

        var result = await _handler.Handle(Command(key: "  countries  "), CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.Unique);
    }

    [Fact]
    public async Task Handle_RefusesABlankStableKey()
    {
        _currentUser.TenantId.Returns(Guid.NewGuid());

        var result = await _handler.Handle(Command(key: "   "), CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.Required);
    }
}
