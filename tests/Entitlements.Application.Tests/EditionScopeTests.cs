using AstraFlow.Assertions;
using Entitlements.Domain.Entities;
using Entitlements.Domain.Enums;

namespace Entitlements.Application.Tests;

public sealed class EditionScopeTests
{
    [Fact]
    public void NewEdition_DefaultsToCommercialAndNotInternal()
    {
        var edition = new Edition { Name = "sports-pro" };

        edition.Scope.Should().Be(EditionScope.Commercial);
        edition.IsInternal.Should().BeFalse();
    }

    [Fact]
    public void InternalEdition_WithBillingDisabled_IsNotFreeAndPreservesIsSystem()
    {
        var internalEdition = new Edition
        {
            Name = "scripe-internal",
            IsSystem = true,
            Scope = EditionScope.Internal,
            AllowTrial = false,
            AllowMonthly = false,
            AllowYearly = false,
            AllowLifetime = false,
            IsContactSalesOnly = false,
            IsSelfServiceEnabled = false,
        };

        internalEdition.Scope.Should().Be(EditionScope.Internal);
        internalEdition.IsInternal.Should().BeTrue();
        internalEdition.IsSystem.Should().BeTrue();
        internalEdition.IsFree.Should().BeFalse();

        var freeCommercial = new Edition
        {
            Name = "sports-starter",
            IsSystem = true,
            Scope = EditionScope.Commercial,
            AllowTrial = false,
            AllowMonthly = false,
            AllowYearly = false,
            AllowLifetime = false,
            IsContactSalesOnly = false,
        };

        freeCommercial.IsInternal.Should().BeFalse();
        freeCommercial.IsSystem.Should().BeTrue();
        freeCommercial.IsFree.Should().BeTrue();
    }
}
