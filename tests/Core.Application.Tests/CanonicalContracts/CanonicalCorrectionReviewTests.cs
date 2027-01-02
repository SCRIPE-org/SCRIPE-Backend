using System.Text.Json;
using Core.Application.Abstractions;
using Core.Application.Abstractions.CanonicalContracts;
using NSubstitute;

namespace Core.Application.Tests.CanonicalContracts;

public sealed class CanonicalCorrectionReviewTests
{
    private static readonly DateTime Now = new(2027, 1, 1, 10, 0, 0, DateTimeKind.Utc);
    private static readonly Guid Tenant = Guid.NewGuid();
    private static readonly Guid Steward = Guid.NewGuid();
    private static readonly Guid Target = Guid.NewGuid();
    private static readonly Guid CaseId = Guid.NewGuid();
    private static readonly Guid Revision = Guid.NewGuid();
    private const string PrivateValue = "PRIVATE-SOURCE-ROW";
    private readonly ICurrentUser _actor = Substitute.For<ICurrentUser>();
    private readonly IDateTimeProvider _clock = Substitute.For<IDateTimeProvider>();

    public CanonicalCorrectionReviewTests()
    {
        _actor.IsAuthenticated.Returns(true);
        _actor.Id.Returns(Steward);
        _actor.TenantId.Returns(Tenant);
        _actor.EffectiveTenantId.Returns(Tenant);
        _clock.UtcNow.Returns(Now);
    }

    private static CanonicalCorrectionCase CreateCase(bool ambiguous = false)
    {
        var version = new CanonicalContractVersion(1, 0, 0);
        var contract = new CanonicalEntityContract(
            "order",
            version,
            [new("quantity", CanonicalFieldKind.WholeNumber, true, false, MinDecimal: 1)],
            new HashSet<string> { "shop" }
        );
        var identifier = new CanonicalExternalIdentifier("shop", "order", PrivateValue, AccountId: Guid.NewGuid());
        var envelope = new CanonicalContractEnvelope(
            Tenant,
            "order",
            new CanonicalSourceVersion("shop", "orders", version, "row-v1"),
            [identifier],
            new Dictionary<string, JsonElement>
            {
                ["quantity"] = JsonSerializer.SerializeToElement(ambiguous ? 1 : 0),
            },
            "private-correlation"
        );
        CanonicalExternalIdentifierMatch[] before =
        [
            new(identifier, Tenant, ambiguous ? [Target, Guid.NewGuid()] : [Target]),
        ];
        var original = new CanonicalQuarantineProcessor().Evaluate(envelope, contract, before, Now.AddMinutes(-2));
        var changes = new Dictionary<string, JsonElement>();
        if (!ambiguous)
            changes.Add("quantity", JsonSerializer.SerializeToElement(2));

        return new CanonicalCorrectionCase(
            CaseId,
            Revision,
            Steward,
            true,
            Assert.IsType<CanonicalQuarantineRecord>(original.QuarantineRecord),
            envelope,
            version,
            before,
            contract,
            envelope.Source,
            [new(identifier, Tenant, [Target])],
            Target,
            changes,
            new HashSet<string> { "quantity" }
        );
    }

    private CanonicalCorrectionReview Review(CanonicalCorrectionCase? snapshot)
    {
        var source = Substitute.For<ICanonicalCorrectionSource>();
        source.ReadAuthorizedAsync(Tenant, Steward, CaseId, Arg.Any<CancellationToken>()).Returns(snapshot);
        return new CanonicalCorrectionReview(source, _actor, _clock);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ReturnsReviewLineageWithoutMutatingOrDisclosingTheOriginal(bool ambiguous)
    {
        var snapshot = CreateCase(ambiguous);
        var before = JsonSerializer.Serialize(snapshot.Original);
        var result = await Review(snapshot).ReviewAsync(CaseId, Revision);
        Assert.True(result.IsSuccess);
        var receipt = result.Value;
        Assert.Equal(snapshot.Original.QuarantineId, receipt.OriginalQuarantineId);
        Assert.Equal(Tenant, receipt.TenantId);
        Assert.Equal(Steward, receipt.ReviewerId);
        Assert.Equal(CaseId, receipt.CaseId);
        Assert.Equal(Revision, receipt.Revision);
        Assert.Equal(Target, receipt.TargetId);
        Assert.Equal(Now, receipt.ReviewedAtUtc);
        Assert.Equal(ambiguous ? 0 : 1, receipt.CorrectedFieldCount);
        Assert.Equal(before, JsonSerializer.Serialize(snapshot.Original));
        Assert.Equal(ambiguous ? 1 : 0, snapshot.OriginalEnvelope.Fields["quantity"].GetInt32());
        Assert.DoesNotContain(PrivateValue, JsonSerializer.Serialize(receipt), StringComparison.Ordinal);
        Assert.DoesNotContain("private-correlation", JsonSerializer.Serialize(receipt), StringComparison.Ordinal);
    }

    [Fact]
    public async Task RequiresAuthenticatedEffectiveTenantAndFreshOwnerAuthority()
    {
        var snapshot = CreateCase();
        var review = Review(snapshot);
        _actor.EffectiveTenantId.Returns(Guid.NewGuid());
        Assert.True((await review.ReviewAsync(CaseId, Revision)).IsFailure);
        _actor.EffectiveTenantId.Returns(Tenant);
        _actor.IsAuthenticated.Returns(false);
        Assert.True((await review.ReviewAsync(CaseId, Revision)).IsFailure);
        _actor.IsAuthenticated.Returns(true);
        Assert.True((await Review(null).ReviewAsync(CaseId, Revision)).IsFailure);
        var cases = new[]
        {
            snapshot with { ReviewerId = Guid.NewGuid() },
            snapshot with { CaseId = Guid.NewGuid() },
            snapshot with { Original = snapshot.Original with { TenantId = Guid.NewGuid() } },
            snapshot with { OriginalEnvelope = snapshot.OriginalEnvelope with { TenantId = Guid.NewGuid() } },
            snapshot with { EditableFields = new HashSet<string>() },
        };
        foreach (var item in cases)
            Assert.Equal("Canonical.ReviewDenied", (await Review(item).ReviewAsync(CaseId, Revision)).Error.Code);
    }

    [Fact]
    public async Task RefusesContextSwitchWhileTheOwnerReadsTheCase()
    {
        var source = Substitute.For<ICanonicalCorrectionSource>();
        var snapshot = CreateCase();
        source.ReadAuthorizedAsync(Tenant, Steward, CaseId, Arg.Any<CancellationToken>())
            .Returns(_ =>
            {
                _actor.EffectiveTenantId.Returns(Guid.NewGuid());
                return Task.FromResult<CanonicalCorrectionCase?>(snapshot);
            });
        var result = await new CanonicalCorrectionReview(source, _actor, _clock).ReviewAsync(CaseId, Revision);
        Assert.Equal("Canonical.ReviewDenied", result.Error.Code);
    }

    [Fact]
    public async Task RejectsClosedOrStaleDecisionAndVersionDrift()
    {
        var snapshot = CreateCase();
        var original = snapshot.OriginalEnvelope;
        var changedSource = original.Source with { SourceRecordVersion = "row-v2" };
        var cases = new[]
        {
            snapshot with { IsPending = false },
            snapshot with { Revision = Guid.NewGuid() },
            snapshot with { Original = snapshot.Original with { QuarantineId = Guid.NewGuid() } },
            snapshot with { CurrentSource = changedSource },
            snapshot with { CurrentSource = changedSource, OriginalEnvelope = original with { Source = changedSource } },
            snapshot with { CurrentContract = snapshot.CurrentContract with { ContractVersion = new(1, 1, 0) } },
        };
        foreach (var item in cases)
            Assert.Equal("Canonical.ReviewStale", (await Review(item).ReviewAsync(CaseId, Revision)).Error.Code);
    }

    [Fact]
    public async Task NeverReassignsAccountCreatesOrAcceptsAmbiguousOwnerMatches()
    {
        var snapshot = CreateCase(true);
        var match = snapshot.CurrentMatches[0];
        var swapped = match.Identifier with { AccountId = Guid.NewGuid() };
        var unrelated = Guid.NewGuid();
        var cases = new[]
        {
            snapshot with { CurrentMatches = [] },
            snapshot with { CurrentMatches = snapshot.OriginalMatches },
            snapshot with { CurrentMatches = [match with { TenantId = Guid.NewGuid() }] },
            snapshot with { CurrentMatches = [match with { Identifier = swapped }] },
            snapshot with
            {
                ExpectedTargetId = unrelated,
                CurrentMatches = [match with { MatchedInternalEntityIds = [unrelated] }],
            },
        };
        foreach (var item in cases)
            Assert.Equal("Canonical.ReviewStale", (await Review(item).ReviewAsync(CaseId, Revision)).Error.Code);
    }

    [Fact]
    public async Task RevalidatesCorrectedValueAndRejectsExtraFields()
    {
        var snapshot = CreateCase();
        var changes = new Dictionary<string, JsonElement> { ["quantity"] = JsonSerializer.SerializeToElement(-1) };
        var review = Review(snapshot with { ProposedChanges = changes });
        Assert.Equal("Canonical.CorrectionInvalid", (await review.ReviewAsync(CaseId, Revision)).Error.Code);
        changes.Add("accountId", JsonSerializer.SerializeToElement(PrivateValue));
        Assert.Equal("Canonical.ReviewDenied", (await review.ReviewAsync(CaseId, Revision)).Error.Code);
    }

    private static CanonicalCorrectionCase WithOriginalFields(
        CanonicalCorrectionCase snapshot,
        Dictionary<string, JsonElement> fields,
        CanonicalEntityContract? contract = null
    )
    {
        var original = snapshot.OriginalEnvelope with { Fields = fields };
        contract ??= snapshot.CurrentContract;
        var decision = new CanonicalQuarantineProcessor().Evaluate(
            original,
            contract,
            snapshot.OriginalMatches,
            snapshot.Original.QuarantinedAtUtc
        );
        return snapshot with
        {
            CurrentContract = contract,
            OriginalEnvelope = original,
            Original = Assert.IsType<CanonicalQuarantineRecord>(decision.QuarantineRecord),
        };
    }

    [Fact]
    public async Task AmbiguousIdentifierDiagnosticDoesNotAuthorizeEditingAValidNamesake()
    {
        var snapshot = CreateCase(ambiguous: true);
        const string name = "externalIdentifiers";
        var contract = snapshot.CurrentContract with
        {
            Fields = [new(name, CanonicalFieldKind.WholeNumber, true, false)],
        };
        var review = WithOriginalFields(
            snapshot,
            new Dictionary<string, JsonElement> { [name] = JsonSerializer.SerializeToElement(5) },
            contract
        ) with
        {
            EditableFields = new HashSet<string> { name },
            ProposedChanges = new Dictionary<string, JsonElement> { [name] = JsonSerializer.SerializeToElement(9) },
        };
        Assert.Contains(name, review.Original.AffectedFieldKeys);
        var result = await Review(review).ReviewAsync(CaseId, Revision);
        Assert.Equal("Canonical.ReviewDenied", result.Error.Code);
    }

    [Fact]
    public async Task CanonicalCorrectionReplacesOneDifferentlyCasedPayloadKeyButRequiresExactAuthority()
    {
        var snapshot = WithOriginalFields(
            CreateCase(),
            new Dictionary<string, JsonElement> { ["Quantity"] = JsonSerializer.SerializeToElement(0) }
        );
        var result = await Review(snapshot).ReviewAsync(CaseId, Revision);
        Assert.True(result.IsSuccess);
        Assert.Equal(1, result.Value.CorrectedFieldCount);
        Assert.Equal("Quantity", Assert.Single(snapshot.OriginalEnvelope.Fields).Key);
        Assert.Equal(0, snapshot.OriginalEnvelope.Fields["Quantity"].GetInt32());

        var wrongGrant = snapshot with
        {
            EditableFields = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "Quantity" },
        };
        var wrongName = snapshot with
        {
            ProposedChanges = new Dictionary<string, JsonElement> { ["Quantity"] = JsonSerializer.SerializeToElement(2) },
        };
        Assert.Equal("Canonical.ReviewDenied", (await Review(wrongGrant).ReviewAsync(CaseId, Revision)).Error.Code);
        Assert.Equal("Canonical.ReviewDenied", (await Review(wrongName).ReviewAsync(CaseId, Revision)).Error.Code);
    }

    [Fact]
    public async Task RejectsCaseCollisionsWithoutChoosingAWinningValue()
    {
        var snapshot = WithOriginalFields(
            CreateCase(),
            new Dictionary<string, JsonElement>
            {
                ["Quantity"] = JsonSerializer.SerializeToElement(0),
                ["quantity"] = JsonSerializer.SerializeToElement(3),
            }
        );
        Assert.Equal("Canonical.ReviewDenied", (await Review(snapshot).ReviewAsync(CaseId, Revision)).Error.Code);
    }

    [Fact]
    public async Task CanSupplyAMissingRequiredFieldWithAnExactGrant()
    {
        var snapshot = WithOriginalFields(CreateCase(), new Dictionary<string, JsonElement>());
        Assert.True((await Review(snapshot).ReviewAsync(CaseId, Revision)).IsSuccess);
    }

    [Fact]
    public async Task LongFieldRequiresExactGrantAndNeverLeaksIntoDiagnostics()
    {
        var original = CreateCase();
        var name = new string('q', 80);
        var descriptor = original.CurrentContract.Fields.Single() with { FieldKey = name };
        var contract = original.CurrentContract with { Fields = [descriptor] };
        var snapshot = WithOriginalFields(original, new Dictionary<string, JsonElement>(), contract) with
        {
            ProposedChanges = new Dictionary<string, JsonElement> { [name] = JsonSerializer.SerializeToElement(2) },
            EditableFields = new HashSet<string> { name },
        };

        var report = new CanonicalMappingValidator().ValidateDetailed(snapshot.OriginalEnvelope, contract, Now);
        var diagnostic = Assert.Single(report.Issues).FieldKey;
        Assert.StartsWith("<key:sha256:", diagnostic);
        Assert.DoesNotContain(name, JsonSerializer.Serialize(report));
        Assert.DoesNotContain(name, JsonSerializer.Serialize(snapshot.Original));
        Assert.True((await Review(snapshot).ReviewAsync(CaseId, Revision)).IsSuccess);
        var wrong = snapshot with { EditableFields = new HashSet<string> { diagnostic } };
        Assert.Equal("Canonical.ReviewDenied", (await Review(wrong).ReviewAsync(CaseId, Revision)).Error.Code);
    }

    [Fact]
    public async Task ASharedDiagnosticLabelCannotAuthorizeAValidField()
    {
        var original = CreateCase();
        var descriptor = original.CurrentContract.Fields.Single();
        var contract = original.CurrentContract with
        {
            Fields = [descriptor, descriptor with { FieldKey = " quantity " }],
        };
        var fields = new Dictionary<string, JsonElement> { ["quantity"] = JsonSerializer.SerializeToElement(1) };
        var snapshot = WithOriginalFields(original, fields, contract);
        Assert.Equal("Canonical.ReviewDenied", (await Review(snapshot).ReviewAsync(CaseId, Revision)).Error.Code);
    }

    [Fact]
    public async Task CorrectionRespectsDeclaredUnitAndRevision()
    {
        var original = CreateCase();
        var kg = original.CurrentContract with
        {
            Fields = [original.CurrentContract.Fields.Single() with { Unit = "kg" }],
        };
        static Dictionary<string, JsonElement> Input(string unit) =>
            new() { ["quantity"] = JsonSerializer.SerializeToElement(new { value = 2, unit }) };
        var snapshot = WithOriginalFields(original, Input("g"), kg) with { ProposedChanges = Input("kg") };
        Assert.True((await Review(snapshot).ReviewAsync(CaseId, Revision)).IsSuccess);
        var wrong = snapshot with { ProposedChanges = Input("lb") };
        Assert.Equal("Canonical.CorrectionInvalid", (await Review(wrong).ReviewAsync(CaseId, Revision)).Error.Code);
        var changed = snapshot with
        {
            CurrentContract = kg with
            {
                ContractVersion = new CanonicalContractVersion(2, 0, 0),
                Fields = [kg.Fields.Single() with { Unit = "lb" }],
            },
            ProposedChanges = Input("lb"),
            Revision = Guid.NewGuid(),
        };
        Assert.Equal("Canonical.ReviewStale", (await Review(changed).ReviewAsync(CaseId, Revision)).Error.Code);
        Assert.Equal("Canonical.ReviewStale", (await Review(changed).ReviewAsync(CaseId, changed.Revision)).Error.Code);
    }
}
