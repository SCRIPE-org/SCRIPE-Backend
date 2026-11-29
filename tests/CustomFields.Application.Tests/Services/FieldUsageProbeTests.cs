using CustomFields.Application.Services;
using CustomFields.Domain.Entities;
using CustomFields.Domain.Enums;
using CustomFields.Domain.Interfaces;

namespace CustomFields.Application.Tests.Services;

/// <summary>
/// Tests for the concrete <see cref="FieldUsageProbe"/> — Wave 6 row 6.3.
///
/// WHY THIS FILE EXISTS
/// --------------------
/// Every other test in this wave substitutes <see cref="IFieldUsageProbe"/>, which left the real
/// implementation's own contract unasserted. Mutation testing found it: flipping
/// <c>IsPlatformWideScope</c> to <c>true</c> on the caller-scoped path, and inventing an
/// <c>AffectedTenantCount</c> the method never measured, both survived. Neither is a cosmetic defect
/// — <c>IsPlatformWideScope</c> is the only thing stopping a caller-scoped count from being read as a
/// platform-wide total, and for a platform-owned field those differ by orders of magnitude.
///
/// The security assertion in here is the negative one: the caller-scoped path must never reach a
/// cross-tenant repository method.
/// </summary>
public sealed class FieldUsageProbeTests
{
    private static readonly Guid FieldId = Guid.Parse("cccccccc-cccc-cccc-cccc-cccccccccccc");
    private static readonly Guid TenantId = Guid.Parse("dddddddd-dddd-dddd-dddd-dddddddddddd");

    private readonly IEntityFieldValueRepository _values =
        Substitute.For<IEntityFieldValueRepository>();
    private readonly ICustomFieldValueRepository _legacy =
        Substitute.For<ICustomFieldValueRepository>();
    private readonly FieldUsageProbe _sut;

    public FieldUsageProbeTests()
    {
        _values
            .CountByEntityTypeForDefinitionAsync(FieldId, Arg.Any<CancellationToken>())
            .Returns(
                new[]
                {
                    new FieldUsageByEntityType("staff", 100),
                    new FieldUsageByEntityType("player", 30),
                }
            );
        _values
            .CountByEntityTypeForDefinitionIgnoringTenantAsync(
                FieldId,
                Arg.Any<CancellationToken>()
            )
            .Returns(new[] { new FieldUsageByEntityType("staff", 40_000) });
        _values
            .CountDistinctTenantsForDefinitionIgnoringTenantAsync(
                FieldId,
                Arg.Any<CancellationToken>()
            )
            .Returns(12);
        _legacy.CountForFieldAsync(FieldId, Arg.Any<CancellationToken>()).Returns(3);
        _legacy
            .CountForFieldIgnoringTenantAsync(FieldId, Arg.Any<CancellationToken>())
            .Returns(900);

        _sut = new FieldUsageProbe(_values, _legacy);
    }

    private static CustomField Field(Guid? tenantId) =>
        new()
        {
            Id = FieldId,
            TenantId = tenantId,
            EntityTypeKey = "staff",
            Key = "jersey_size",
            ValueType = CustomFieldValueType.Text,
        };

    // ── Caller-scoped ───────────────────────────────────────────────────────────────────────────

    [Fact]
    public async Task ProbeCallerScoped_ShouldLabelItselfAsCallerScoped()
    {
        // The flag that stops the number below being read as a platform-wide total.
        var snapshot = await _sut.ProbeCallerScopedAsync(Field(TenantId));

        snapshot.IsPlatformWideScope.Should().BeFalse();
    }

    [Fact]
    public async Task ProbeCallerScoped_ShouldLeaveTheTenantCountNull()
    {
        // Null rather than 1: this method never counted tenants, and reporting a figure it did not
        // measure is worse than reporting none. A client showing "1 organisation affected" for a
        // platform-owned field used by twelve would be actively misleading.
        var snapshot = await _sut.ProbeCallerScopedAsync(Field(TenantId));

        snapshot.AffectedTenantCount.Should().BeNull();
    }

    [Fact]
    public async Task ProbeCallerScoped_ShouldNeverTouchACrossTenantRepositoryMethod()
    {
        // THE SECURITY ASSERTION. A caller-scoped probe reaching a cross-tenant count would hand one
        // tenant another tenant's row counts, and the flag above would label it as their own.
        await _sut.ProbeCallerScopedAsync(Field(TenantId));

        await _values
            .DidNotReceive()
            .CountByEntityTypeForDefinitionIgnoringTenantAsync(
                Arg.Any<Guid>(),
                Arg.Any<CancellationToken>()
            );
        await _values
            .DidNotReceive()
            .CountDistinctTenantsForDefinitionIgnoringTenantAsync(
                Arg.Any<Guid>(),
                Arg.Any<CancellationToken>()
            );
        await _legacy
            .DidNotReceive()
            .CountForFieldIgnoringTenantAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task ProbeCallerScoped_ShouldSumTheBreakdownIntoTheTotal()
    {
        var snapshot = await _sut.ProbeCallerScopedAsync(Field(TenantId));

        snapshot.TotalValueCount.Should().Be(130);
        snapshot.ByEntityType.Should().HaveCount(2);
    }

    [Fact]
    public async Task ProbeCallerScoped_ShouldKeepTheLegacyCountSeparate()
    {
        // Not summed into the total: the two tables can drift -- the reconciliation report exists
        // because they do -- so a combined figure would match neither and could not be verified
        // against either.
        var snapshot = await _sut.ProbeCallerScopedAsync(Field(TenantId));

        snapshot.LegacyValueCount.Should().Be(3);
        snapshot.TotalValueCount.Should().Be(130);
    }

    // ── Platform-wide ───────────────────────────────────────────────────────────────────────────

    [Fact]
    public async Task ProbePlatformWide_ShouldLabelItselfAsPlatformWideAndCountTenants()
    {
        var snapshot = await _sut.ProbePlatformWideAsync(Field(tenantId: null));

        snapshot.IsPlatformWideScope.Should().BeTrue();
        snapshot.TotalValueCount.Should().Be(40_000);
        snapshot.LegacyValueCount.Should().Be(900);
        snapshot.AffectedTenantCount.Should().Be(12);
    }

    [Fact]
    public async Task ProbePlatformWide_ShouldNotUseTheTenantScopedCounts()
    {
        // Using them would return roughly zero for a platform-owned field -- the definition has no
        // tenant, but its values belong to tenants -- and the deletion gate reading that number would
        // wave through the most destructive delete the product offers.
        await _sut.ProbePlatformWideAsync(Field(tenantId: null));

        await _values
            .DidNotReceive()
            .CountByEntityTypeForDefinitionAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>());
        await _legacy
            .DidNotReceive()
            .CountForFieldAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>());
    }

    // ── Ownership is reported independently of scope ─────────────────────────────────────────────

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task IsPlatformOwned_ShouldReflectTheFieldNotTheScope(bool platformOwned)
    {
        // Two independent facts. A tenant admin asking about a platform-owned field gets a
        // caller-scoped count of a platform-owned field, and needs to be told both -- otherwise the
        // count reads as the whole picture.
        var field = Field(platformOwned ? null : TenantId);

        var snapshot = await _sut.ProbeCallerScopedAsync(field);

        snapshot.IsPlatformOwned.Should().Be(platformOwned);
        snapshot.IsPlatformWideScope.Should().BeFalse();
    }

    // ── HasValues ───────────────────────────────────────────────────────────────────────────────

    [Fact]
    public async Task HasValues_ShouldBeTrue_WhenOnlyTheLegacyTableHoldsRows()
    {
        // The shape of a definition created before Wave 1's twin backfill. A gate reading only the
        // new table would report the delete as free.
        _values
            .CountByEntityTypeForDefinitionAsync(FieldId, Arg.Any<CancellationToken>())
            .Returns(Array.Empty<FieldUsageByEntityType>());

        var snapshot = await _sut.ProbeCallerScopedAsync(Field(TenantId));

        snapshot.TotalValueCount.Should().Be(0);
        snapshot.HasValues.Should().BeTrue();
    }

    [Fact]
    public async Task HasValues_ShouldBeFalse_OnlyWhenBothTablesAreEmpty()
    {
        _values
            .CountByEntityTypeForDefinitionAsync(FieldId, Arg.Any<CancellationToken>())
            .Returns(Array.Empty<FieldUsageByEntityType>());
        _legacy.CountForFieldAsync(FieldId, Arg.Any<CancellationToken>()).Returns(0);

        var snapshot = await _sut.ProbeCallerScopedAsync(Field(TenantId));

        snapshot.HasValues.Should().BeFalse();
    }
}
