using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using CustomFields.Application.Abstractions;
using CustomFields.Application.OptionSets;
using CustomFields.Application.Tests.TestSupport;
using CustomFields.Domain.Enums;
using CustomFields.Domain.Interfaces;
using CustomFields.Infrastructure.Persistence;
using CustomFields.Infrastructure.Persistence.Repositories;
using CustomFields.Infrastructure.Persistence.Seeding;
using Microsoft.EntityFrameworkCore;

namespace CustomFields.Application.Tests.OptionSets;

/// <summary>
/// The ownership boundary for the vendored platform option sets: every tenant can read them, nobody
/// can change them.
///
/// <para>
/// <b>Read is tested end to end, refusal is tested at the handler.</b> "A tenant can read a platform
/// set" is a claim about the ambient tenant query filter and the read handlers together, so it is
/// exercised against real repositories over a database the real seeder populated -- substituting the
/// repositories would test the assertion against itself. Refusal is a branch in a handler and needs
/// no database to prove.
/// </para>
///
/// <para>
/// <c>OptionSetMutationGuardTests</c> already covers the system-managed refusal on all five mutating
/// paths for a TENANT principal. What is added here is the Super Admin case -- the one principal the
/// ownership guard lets straight through, so <c>IsSystemManaged</c> is the only thing standing
/// between a Super Admin and an ISO country list.
/// </para>
/// </summary>
public class PlatformOptionSetOwnershipTests
{
    private static readonly Guid TenantId = Guid.NewGuid();
    private static readonly DateTime SeededAt = new(2026, 8, 22, 9, 0, 0, DateTimeKind.Utc);

    /// <summary>
    /// A round-tripping id cipher, not a stub returning a fixed string: the read handlers encrypt an
    /// id on the way out and decrypt one on the way in, and a fake that lost the value between those
    /// two would make every by-id read resolve to the same row.
    /// </summary>
    private static IIdEncryptionService RoundTrippingCipher()
    {
        var enc = Substitute.For<IIdEncryptionService>();
        enc.Encrypt(Arg.Any<Guid>()).Returns(call => call.Arg<Guid>().ToString());
        enc.TryDecrypt(Arg.Any<string>())
            .Returns(call => Guid.TryParse(call.Arg<string>(), out var id) ? id : (Guid?)null);
        return enc;
    }

    private static async Task<string> SeedAsync(string db)
    {
        await using var seedContext = CustomFieldsTestDbContextFactory.Create(
            tenantId: null,
            databaseName: db
        );
        await PlatformOptionSetSeeder.SeedAsync(seedContext, SeededAt);
        return db;
    }

    // ── A tenant can READ ───────────────────────────────────────────────────────────────────────

    [Fact]
    public async Task ATenantSeesEveryPlatformSetInTheList()
    {
        // This is what TenantId == null MEANS: inherited by every tenant. A vendored country list
        // that a tenant could not see would be useless, and IsSystemManaged would be doing the wrong
        // job -- it exists to stop editing, not to stop reading.
        var db = await SeedAsync(Guid.NewGuid().ToString("N"));

        await using var context = CustomFieldsTestDbContextFactory.Create(TenantId, db);
        var handler = new GetOptionSetsQueryHandler(
            new OptionSetRepository(context),
            new OptionSetVersionRepository(context),
            RoundTrippingCipher()
        );

        var result = await handler.Handle(new GetOptionSetsQuery(), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result
            .Value.Select(s => s.StableKey)
            .Should()
            .BeEquivalentTo(
                PlatformOptionSetCatalog.CountriesStableKey,
                PlatformOptionSetCatalog.CurrenciesStableKey,
                PlatformOptionSetCatalog.LanguagesStableKey
            );

        // Reported to the client as platform-owned and system-managed, so the admin UI can render the
        // set as read-only rather than offering an edit that the API would refuse.
        result.Value.Should().OnlyContain(s => s.IsPlatformOwned);
        result.Value.Should().OnlyContain(s => s.IsSystemManaged);
        result.Value.Should().OnlyContain(s => s.PublishedVersionNumber == 1);
    }

    [Fact]
    public async Task ATenantCanReadAPlatformSetsDetailAndItsPublishedItems()
    {
        // The read a field's bind screen actually performs. If this were refused, the set would be
        // listed and unusable.
        var db = await SeedAsync(Guid.NewGuid().ToString("N"));

        await using var context = CustomFieldsTestDbContextFactory.Create(TenantId, db);
        var cipher = RoundTrippingCipher();
        var sets = new OptionSetRepository(context);
        var versions = new OptionSetVersionRepository(context);
        var items = new OptionSetItemRepository(context);
        var localizer = Substitute.For<ILocalizer>();

        var countries = await context.OptionSets.SingleAsync(s =>
            s.StableKey == PlatformOptionSetCatalog.CountriesStableKey
        );

        var detail = await new GetOptionSetByIdQueryHandler(
            sets,
            versions,
            items,
            cipher,
            CurrentUser(TenantId),
            localizer
        ).Handle(new GetOptionSetByIdQuery(countries.Id.ToString()), CancellationToken.None);

        detail.IsSuccess.Should().BeTrue();
        detail.Value.Set.StableKey.Should().Be(PlatformOptionSetCatalog.CountriesStableKey);
        var publishedId = detail
            .Value.Versions.Single(v => v.Status == FieldVersionStatus.Published)
            .Id;

        var version = await new GetOptionSetVersionQueryHandler(
            versions,
            items,
            cipher,
            CurrentUser(TenantId),
            localizer
        ).Handle(new GetOptionSetVersionQuery(publishedId), CancellationToken.None);

        version.IsSuccess.Should().BeTrue();
        version.Value.Items.Should().HaveCount(Core.Domain.ReferenceData.Iso3166.All.Count);
        version.Value.Items.Should().Contain(i => i.Key == "EG");
    }

    // ── Nobody can WRITE, Super Admin included ──────────────────────────────────────────────────

    [Fact]
    public async Task ASuperAdminCannotEditASystemManagedPlatformSetsMetadata()
    {
        // The Super Admin case is the one that matters. The ownership guard is "_currentUser.TenantId
        // .HasValue && ..." -- a Super Admin's ambient tenant is null, so that guard does not fire at
        // all and IsSystemManaged is the entire defence.
        var fixture = new SuperAdminFixture();

        var result = await fixture
            .UpdateSet()
            .Handle(
                new UpdateOptionSetCommand("set", "My own countries", null, null),
                CancellationToken.None
            );

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.Forbidden);
        await fixture.Uow.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task ASuperAdminCannotDeleteASystemManagedPlatformSet()
    {
        var fixture = new SuperAdminFixture();

        var result = await fixture
            .DeleteSet()
            .Handle(new DeleteOptionSetCommand("set"), CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.Forbidden);
        await fixture.Uow.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task ASuperAdminCannotAddAVersionToASystemManagedPlatformSet()
    {
        // Adding a version IS editing the list -- it is how a set's contents change. Allowing it
        // would let a Super Admin publish a country list the code that maps those keys has never
        // seen.
        var fixture = new SuperAdminFixture();

        var result = await fixture
            .AddVersion()
            .Handle(
                new CreateOptionSetVersionCommand(
                    "set",
                    [new OptionSetItemInput("XX", "Somewhere")]
                ),
                CancellationToken.None
            );

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.Forbidden);
        await fixture.Uow.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task ASuperAdminCannotEditTheItemsOfASystemManagedPlatformSet()
    {
        var fixture = new SuperAdminFixture();
        fixture.GivenPlatformVersion();

        var result = await fixture
            .EditDraft()
            .Handle(
                new UpdateOptionSetVersionCommand(
                    "version",
                    [new OptionSetItemInput("XX", "Somewhere")]
                ),
                CancellationToken.None
            );

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.Forbidden);
        await fixture.Uow.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task ASuperAdminCannotPublishAVersionOfASystemManagedPlatformSet()
    {
        var fixture = new SuperAdminFixture();
        fixture.GivenPlatformVersion();

        var result = await fixture
            .Publish()
            .Handle(new PublishOptionSetVersionCommand("version"), CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.Forbidden);
        await fixture.Uow.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    // ── Helpers ─────────────────────────────────────────────────────────────────────────────────

    private static ICurrentUser CurrentUser(Guid? tenantId, bool superAdmin = false)
    {
        var user = Substitute.For<ICurrentUser>();
        user.TenantId.Returns(tenantId);
        user.IsSuperAdmin.Returns(superAdmin);
        return user;
    }

    /// <summary>
    /// A platform-owned, system-managed set as a Super Admin sees it: ambient tenant null, so the
    /// ownership guard is inert by design and only <c>IsSystemManaged</c> refuses.
    /// </summary>
    private sealed class SuperAdminFixture
    {
        private static readonly Guid SetId = Guid.NewGuid();
        private static readonly Guid VersionId = Guid.NewGuid();

        private readonly IOptionSetRepository _sets = Substitute.For<IOptionSetRepository>();
        private readonly IOptionSetVersionRepository _versions =
            Substitute.For<IOptionSetVersionRepository>();
        private readonly IOptionSetItemRepository _items =
            Substitute.For<IOptionSetItemRepository>();
        private readonly IIdEncryptionService _enc = Substitute.For<IIdEncryptionService>();
        private readonly ICurrentUser _currentUser = CurrentUser(null, superAdmin: true);
        private readonly IDateTimeProvider _clock = Substitute.For<IDateTimeProvider>();
        private readonly ILocalizer _l = Substitute.For<ILocalizer>();

        public ICustomFieldsUnitOfWork Uow { get; } = Substitute.For<ICustomFieldsUnitOfWork>();

        public SuperAdminFixture()
        {
            _enc.TryDecrypt("set").Returns(SetId);
            _enc.TryDecrypt("version").Returns(VersionId);
            _clock.UtcNow.Returns(SeededAt);

            _sets
                .GetByIdAsync(SetId, Arg.Any<CancellationToken>())
                .Returns(
                    new CustomFields.Domain.Entities.OptionSet
                    {
                        Id = SetId,
                        TenantId = null,
                        StableKey = PlatformOptionSetCatalog.CountriesStableKey,
                        LabelEn = "Countries (ISO 3166-1)",
                        IsSystemManaged = true,
                    }
                );
        }

        public void GivenPlatformVersion() =>
            _versions
                .GetByIdAsync(VersionId, Arg.Any<CancellationToken>())
                .Returns(
                    new CustomFields.Domain.Entities.OptionSetVersion
                    {
                        Id = VersionId,
                        TenantId = null,
                        OptionSetId = SetId,
                        VersionNumber = 1,
                        Status = FieldVersionStatus.Draft,
                    }
                );

        public UpdateOptionSetCommandHandler UpdateSet() => new(_sets, _enc, Uow, _currentUser, _l);

        public DeleteOptionSetCommandHandler DeleteSet() =>
            new(_sets, _versions, _enc, Uow, _currentUser, _l);

        public CreateOptionSetVersionCommandHandler AddVersion() =>
            new(_sets, _versions, _items, _enc, Uow, _currentUser, _l);

        public UpdateOptionSetVersionCommandHandler EditDraft() =>
            new(_sets, _versions, _items, _enc, Uow, _currentUser, _l);

        public PublishOptionSetVersionCommandHandler Publish() =>
            new(_sets, _versions, _items, _enc, Uow, _currentUser, _clock, _l);
    }
}
