using System.Reflection;
using AstraFlow.Assertions;
using Core.Application;
using Core.Application.Abstractions;
using Core.Application.Abstractions.Commercial;
using Core.Application.Abstractions.Personnel;
using Core.Application.Abstractions.Sports;
using Core.Application.Common;
using Core.Application.Events;
using Core.Application.Localization;
using Core.Application.Services;
using Core.Domain.Enums;
using Core.Domain.Events;
using Microsoft.Extensions.DependencyInjection;
using NSubstitute;

namespace Core.Application.Tests.Contracts;

public sealed class CommercialAndPersonnelContractsTests
{
    [Fact]
    public void CommercialAndScopeEnums_PreserveExplicitIntegerMappings()
    {
        ((int)CommercialSettlementMode.NativeFinance).Should().Be(0);
        ((int)CommercialSettlementMode.ExternalSettlement).Should().Be(1);
        ((int)CommercialSettlementMode.FreeNonCommercial).Should().Be(2);

        ((int)ExternalSettlementStatus.NotApplicable).Should().Be(0);
        ((int)ExternalSettlementStatus.PendingExternalReference).Should().Be(1);
        ((int)ExternalSettlementStatus.ExternallyConfirmed).Should().Be(2);

        ((int)OperationalScopeLevel.Tenant).Should().Be(0);
        ((int)OperationalScopeLevel.Branch).Should().Be(1);
        ((int)OperationalScopeLevel.Site).Should().Be(2);
        ((int)OperationalScopeLevel.Department).Should().Be(3);
        ((int)OperationalScopeLevel.FacilityResource).Should().Be(4);
        ((int)OperationalScopeLevel.Consolidated).Should().Be(5);

        ((int)CommercialSnapshotLineKind.ManualAdjustment).Should().Be(5);
        ((int)PersonnelSource.Hrms).Should().Be(0);
        ((int)PersonnelSource.PartyKernel).Should().Be(1);
    }

    [Fact]
    public void LegacyConstructors_WithAdditiveTrailingDefaults_RemainBackwardCompatible()
    {
        var tenantId = Guid.NewGuid();
        var reservationId = Guid.NewGuid();
        var snapshotId = Guid.NewGuid();
        var resourceId = Guid.NewGuid();
        var profileId = Guid.NewGuid();
        var customerId = Guid.NewGuid();
        var payerId = Guid.NewGuid();
        var quoteId = Guid.NewGuid();
        var startUtc = new DateTime(2026, 12, 10, 10, 0, 0, DateTimeKind.Utc);
        var endUtc = startUtc.AddHours(1);

        var boundEvent = new ReservationCommercialSnapshotBoundEvent(
            tenantId,
            reservationId,
            snapshotId,
            resourceId,
            profileId,
            customerId,
            payerId
        );
        boundEvent.BranchId.Should().BeNull();
        boundEvent.SiteId.Should().BeNull();
        boundEvent.DepartmentId.Should().BeNull();
        boundEvent.SettlementMode.Should().Be(CommercialSettlementMode.NativeFinance);

        var captureRequest = new PriceSnapshotCaptureRequest(
            tenantId,
            quoteId,
            reservationId,
            resourceId,
            payerId,
            1,
            startUtc,
            endUtc,
            "capture-key",
            null
        );
        captureRequest.BranchId.Should().BeNull();
        captureRequest.SiteId.Should().BeNull();
        captureRequest.DepartmentId.Should().BeNull();
        captureRequest.FacilityResourceProfileId.Should().BeNull();
        captureRequest.SourceEntityTypeKey.Should().BeNull();
        captureRequest.SourceEntityId.Should().BeNull();

        var summary = new ConfirmedPriceSnapshotSummary(
            snapshotId,
            tenantId,
            reservationId,
            resourceId,
            payerId,
            "EGP",
            500m,
            true
        );
        summary.BranchId.Should().BeNull();
        summary.SiteId.Should().BeNull();
        summary.DepartmentId.Should().BeNull();
        summary.FacilityResourceProfileId.Should().BeNull();
        summary.SourceEntityTypeKey.Should().BeNull();
        summary.SourceEntityId.Should().BeNull();
    }

    [Fact]
    public async Task OperationalScopeAccessResolver_HasTenantWideScopeDefault_FailsClosed()
    {
        IOperationalScopeAccessResolver minimalImpl = new MinimalOperationalScopeAccessResolver();

        var allowed = await minimalImpl.HasTenantWideScopeAsync(Guid.NewGuid());

        allowed.Should().BeFalse();
    }

    [Fact]
    public void CommercialCommitmentPayloadProjector_ProjectsAllowlistedEventsWithoutPiiOrSecrets()
    {
        var tenantId = Guid.NewGuid();
        var reservationId = Guid.NewGuid();
        var enrollmentId = Guid.NewGuid();
        var invoiceId = Guid.NewGuid();
        var branchId = Guid.NewGuid();
        var nowUtc = new DateTime(2026, 12, 9, 12, 0, 0, DateTimeKind.Utc);

        var created = new ReservationCommercialCommitmentCreatedEvent(
            tenantId,
            reservationId,
            "RES-101",
            Guid.NewGuid(),
            Guid.NewGuid(),
            Guid.NewGuid(),
            Guid.NewGuid(),
            branchId,
            null,
            null,
            null,
            CommercialSettlementMode.ExternalSettlement,
            "EGP",
            1200m,
            nowUtc,
            nowUtc.AddHours(1),
            "venue.reservation",
            "idem-1"
        );
        CommercialCommitmentPayloadProjector
            .TryProjectAllowlistedPayload(created, out var createdPayload)
            .Should()
            .BeTrue();
        createdPayload!.EventType.Should().Be("commercial.reservation-commitment.created");
        createdPayload.SourceEntityId.Should().Be(reservationId);
        createdPayload.SettlementMode.Should().Be(CommercialSettlementMode.ExternalSettlement);
        createdPayload.TotalAmount.Should().Be(1200m);

        var externalConfirmed = new ReservationExternalSettlementConfirmedEvent(
            tenantId,
            reservationId,
            "RES-101",
            branchId,
            null,
            "EXT-REF-99",
            Guid.NewGuid(),
            nowUtc
        );
        CommercialCommitmentPayloadProjector
            .TryProjectAllowlistedPayload(externalConfirmed, out var extPayload)
            .Should()
            .BeTrue();
        extPayload!.ExternalSettlementReference.Should().Be("EXT-REF-99");

        var enrollmentBilling = new EnrollmentBillingRequestedEvent(
            tenantId,
            enrollmentId,
            Guid.NewGuid(),
            Guid.NewGuid(),
            Guid.NewGuid(),
            Guid.NewGuid(),
            branchId,
            null,
            null,
            Guid.NewGuid(),
            CommercialSettlementMode.NativeFinance,
            "EGP",
            2500m,
            "academy.enrollment",
            $"academy-enrollment:{enrollmentId:N}",
            "idem-enroll"
        );
        CommercialCommitmentPayloadProjector
            .TryProjectAllowlistedPayload(enrollmentBilling, out var enrollPayload)
            .Should()
            .BeTrue();
        enrollPayload!.SourceEntityTypeKey.Should().Be("academy.enrollment");
        enrollPayload.SourceReference.Should().Be($"academy-enrollment:{enrollmentId:N}");

        var materialized = new CommercialCommitmentReceivableMaterializedEvent(
            tenantId,
            invoiceId,
            "INV-2026-0001",
            Guid.NewGuid(),
            Guid.NewGuid(),
            branchId,
            null,
            null,
            "academy.enrollment",
            enrollmentId,
            $"academy-enrollment:{enrollmentId:N}",
            "EGP",
            2500m,
            nowUtc
        );
        CommercialCommitmentPayloadProjector
            .TryProjectAllowlistedPayload(materialized, out var materializedPayload)
            .Should()
            .BeTrue();
        materializedPayload!.DocumentNumber.Should().Be("INV-2026-0001");

        var bound = new ReservationCommercialSnapshotBoundEvent(
            tenantId,
            reservationId,
            Guid.NewGuid(),
            Guid.NewGuid(),
            Guid.NewGuid(),
            Guid.NewGuid(),
            Guid.NewGuid(),
            branchId
        );
        CommercialCommitmentPayloadProjector
            .TryProjectAllowlistedPayload(bound, out var boundPayload)
            .Should()
            .BeTrue();
        boundPayload!.EventType.Should().Be("commercial.reservation-snapshot.bound");

        var unknown = new UnprojectedDomainEvent();
        CommercialCommitmentPayloadProjector
            .TryProjectAllowlistedPayload(unknown, out var unknownPayload)
            .Should()
            .BeFalse();
        unknownPayload.Should().BeNull();

        Type[] commitmentTypes =
        [
            typeof(CommercialCommitmentOutboxPayload),
            typeof(ReservationCommercialCommitmentCreatedEvent),
            typeof(ReservationExternalSettlementConfirmedEvent),
            typeof(EnrollmentBillingRequestedEvent),
            typeof(CommercialCommitmentReceivableMaterializedEvent),
            typeof(ReservationCommercialSnapshotBoundEvent),
        ];
        string[] forbiddenMemberFragments =
        [
            "Email",
            "Phone",
            "Password",
            "Secret",
            "Token",
            "Notes",
            "DisplayName",
            "FullName",
            "Webhook",
        ];

        foreach (var type in commitmentTypes)
        {
            var propertyNames = type.GetProperties(BindingFlags.Public | BindingFlags.Instance)
                .Select(p => p.Name)
                .ToArray();
            foreach (var fragment in forbiddenMemberFragments)
            {
                var hasForbiddenField = propertyNames.Any(name =>
                    name.Contains(fragment, StringComparison.OrdinalIgnoreCase)
                );
                hasForbiddenField
                    .Should()
                    .BeFalse(
                        $"{type.Name} must not carry PII or secret field matching '{fragment}'."
                    );
            }
        }

        var outboxPropertyNames = typeof(CommercialCommitmentOutboxPayload)
            .GetProperties(BindingFlags.Public | BindingFlags.Instance)
            .Select(p => p.Name)
            .ToArray();
        outboxPropertyNames
            .Any(name => name.Contains("Idempotency", StringComparison.OrdinalIgnoreCase))
            .Should()
            .BeFalse(
                "CommercialCommitmentOutboxPayload must not re-publish client idempotency tokens."
            );
    }

    [Fact]
    public async Task CompositePersonnelDirectoryReader_UsesHrmsWhenEnabledAndFallsBackToPartyKernelOtherwise()
    {
        var tenantId = Guid.NewGuid();
        var personId = Guid.NewGuid();
        var userId = Guid.NewGuid();

        var hrms = Substitute.For<IPersonnelDirectorySource>();
        hrms.Source.Returns(PersonnelSource.Hrms);
        hrms.RequiredFeatureFlag.Returns("Hrms.Enabled");
        hrms.GetByIdAsync(tenantId, personId, Arg.Any<CancellationToken>())
            .Returns(
                Result.Success(
                    new PersonnelSummary(
                        personId,
                        tenantId,
                        "Coach Hrms",
                        "coach@example.com",
                        true,
                        PersonnelSource.Hrms,
                        userId
                    )
                )
            );
        hrms.SearchActiveAsync(tenantId, "Coach", null, 50, Arg.Any<CancellationToken>())
            .Returns([]);

        var partyKernel = Substitute.For<IPersonnelDirectorySource>();
        partyKernel.Source.Returns(PersonnelSource.PartyKernel);
        partyKernel.RequiredFeatureFlag.Returns((string?)null);
        partyKernel
            .GetByIdAsync(tenantId, personId, Arg.Any<CancellationToken>())
            .Returns(
                Result.Success(
                    new PersonnelSummary(
                        personId,
                        tenantId,
                        "Coach Party",
                        null,
                        true,
                        PersonnelSource.PartyKernel,
                        userId,
                        personId
                    )
                )
            );

        var featureChecker = Substitute.For<IFeatureChecker>();
        featureChecker
            .IsEnabledAsync(tenantId, "Hrms.Enabled", Arg.Any<CancellationToken>())
            .Returns(true);

        var reader = new CompositePersonnelDirectoryReader([partyKernel, hrms], featureChecker);

        var hrmsResult = await reader.GetByIdAsync(tenantId, personId);
        hrmsResult.IsSuccess.Should().BeTrue();
        hrmsResult.Value.Source.Should().Be(PersonnelSource.Hrms);

        await reader.SearchActiveAsync(tenantId, "Coach", null, pageSize: 500);
        await hrms.Received(1)
            .SearchActiveAsync(tenantId, "Coach", null, 50, Arg.Any<CancellationToken>());

        featureChecker
            .IsEnabledAsync(tenantId, "Hrms.Enabled", Arg.Any<CancellationToken>())
            .Returns(false);

        var fallbackResult = await reader.GetByIdAsync(tenantId, personId);
        fallbackResult.IsSuccess.Should().BeTrue();
        fallbackResult.Value.Source.Should().Be(PersonnelSource.PartyKernel);

        var emptyTenantResult = await reader.GetByIdAsync(Guid.Empty, personId);
        emptyTenantResult.IsFailure.Should().BeTrue();
        emptyTenantResult.Error.Code.Should().Be(ErrorCodes.NotFound);
    }

    [Fact]
    public async Task CompositePersonnelDirectoryReader_WhenNoSourceAvailable_FailsClosed()
    {
        var tenantId = Guid.NewGuid();
        var featureChecker = Substitute.For<IFeatureChecker>();
        var reader = new CompositePersonnelDirectoryReader([], featureChecker);

        var byId = await reader.GetByIdAsync(tenantId, Guid.NewGuid());
        byId.IsFailure.Should().BeTrue();
        byId.Error.Code.Should().Be(ErrorCodes.NotFound);

        (await reader.GetByIdsAsync(tenantId, [Guid.NewGuid()])).Should().BeEmpty();
        (await reader.GetActivePersonnelIdForUserAsync(tenantId, Guid.NewGuid())).Should().BeNull();
        (await reader.GetAssignedOrganizationUnitIdsForUserAsync(tenantId, Guid.NewGuid()))
            .Should()
            .BeEmpty();
        (await reader.SearchActiveAsync(tenantId, "x")).Should().BeEmpty();
    }

    [Fact]
    public async Task CommercialCapabilityResolver_ResolvesDeploymentAndEnforcesSettlementPolicy()
    {
        var tenantId = Guid.NewGuid();
        var featureChecker = Substitute.For<IFeatureChecker>();
        featureChecker
            .GetEnabledFlagsAsync(
                tenantId,
                Arg.Any<IReadOnlyCollection<string>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(
                new HashSet<string>(StringComparer.OrdinalIgnoreCase)
                {
                    "CatalogPricing.Enabled",
                    "Finance.Enabled",
                }
            );

        // Register module contracts with throwing factories to prove CommercialCapabilityResolver
        // uses IServiceProviderIsService without instantiating module graphs on the hot path.
        var services = new ServiceCollection();
        services.AddSingleton(featureChecker);
        services.AddScoped<ICatalogPricingContract>(_ =>
            throw new InvalidOperationException("Must not instantiate ICatalogPricingContract.")
        );
        services.AddScoped<IFinanceContract>(_ =>
            throw new InvalidOperationException("Must not instantiate IFinanceContract.")
        );
        services.AddCoreApplication();

        await using var provider = services.BuildServiceProvider();
        using var scope = provider.CreateScope();
        var enabledResolver =
            scope.ServiceProvider.GetRequiredService<ICommercialCapabilityResolver>();

        var caps = await enabledResolver.ResolveAsync(tenantId);
        caps.CanUseNativeCatalogPricing.Should().BeTrue();
        caps.CanUseNativeFinance.Should().BeTrue();
        caps.CanUseVenue.Should().BeFalse();
        caps.CanUseSportsCore.Should().BeFalse();
        caps.DefaultSettlementMode.Should().Be(CommercialSettlementMode.NativeFinance);
        caps.GetDefaultSettlementMode(0m).Should().Be(CommercialSettlementMode.FreeNonCommercial);
        caps.GetDefaultSettlementMode(100m).Should().Be(CommercialSettlementMode.NativeFinance);
        caps.SupportsSettlementMode(CommercialSettlementMode.NativeFinance, 100m).Should().BeTrue();
        caps.SupportsSettlementMode(CommercialSettlementMode.ExternalSettlement, 100m)
            .Should()
            .BeFalse();
        caps.SupportsSettlementMode(CommercialSettlementMode.FreeNonCommercial, 100m)
            .Should()
            .BeFalse();
        caps.SupportsSettlementMode(CommercialSettlementMode.FreeNonCommercial, 0m)
            .Should()
            .BeTrue();

        var nativeMode = await enabledResolver.ResolveSettlementModeAsync(tenantId, null, 100m);
        nativeMode.IsSuccess.Should().BeTrue();
        nativeMode.Value.Should().Be(CommercialSettlementMode.NativeFinance);

        var zeroDefaultMode = await enabledResolver.ResolveSettlementModeAsync(tenantId, null, 0m);
        zeroDefaultMode.IsSuccess.Should().BeTrue();
        zeroDefaultMode.Value.Should().Be(CommercialSettlementMode.FreeNonCommercial);

        // Finance-enabled tenant must reject priced ExternalSettlement (receivable bypass blocked).
        var externalBypass = await enabledResolver.ResolveSettlementModeAsync(
            tenantId,
            CommercialSettlementMode.ExternalSettlement,
            100m
        );
        externalBypass.IsFailure.Should().BeTrue();
        externalBypass.Error.Code.Should().Be(ErrorCodes.CommercialExternalSettlementConflict);

        // Priced commitment must reject FreeNonCommercial.
        var pricedFreeBypass = await enabledResolver.ResolveSettlementModeAsync(
            tenantId,
            CommercialSettlementMode.FreeNonCommercial,
            100m
        );
        pricedFreeBypass.IsFailure.Should().BeTrue();
        pricedFreeBypass
            .Error.Code.Should()
            .Be(ErrorCodes.CommercialFreeSettlementRequiresZeroTotal);

        // Negative totalAmount must fail validation.
        var negativeAmount = await enabledResolver.ResolveSettlementModeAsync(tenantId, null, -5m);
        negativeAmount.IsFailure.Should().BeTrue();
        negativeAmount.Error.Code.Should().Be(ErrorCodes.Range);

        // Guid.Empty must fail closed across all modes (including ExternalSettlement / null).
        var emptyTenantDefault = await enabledResolver.ResolveSettlementModeAsync(
            Guid.Empty,
            null,
            100m
        );
        emptyTenantDefault.IsFailure.Should().BeTrue();
        emptyTenantDefault.Error.Code.Should().Be(ErrorCodes.TenantInvalidContext);

        var emptyTenantExternal = await enabledResolver.ResolveSettlementModeAsync(
            Guid.Empty,
            CommercialSettlementMode.ExternalSettlement,
            100m
        );
        emptyTenantExternal.IsFailure.Should().BeTrue();
        emptyTenantExternal.Error.Code.Should().Be(ErrorCodes.TenantInvalidContext);

        // When Finance is not deployed, even if feature flag is enabled, NativeFinance is unavailable.
        var noFinancePresence = Substitute.For<IServiceProviderIsService>();
        noFinancePresence.IsService(typeof(ICatalogPricingContract)).Returns(true);
        var noFinanceDeployedResolver = new CommercialCapabilityResolver(
            featureChecker,
            noFinancePresence
        );

        var defaultNoFinance = await noFinanceDeployedResolver.ResolveSettlementModeAsync(
            tenantId,
            null,
            100m
        );
        defaultNoFinance.IsSuccess.Should().BeTrue();
        defaultNoFinance.Value.Should().Be(CommercialSettlementMode.ExternalSettlement);

        var forcedNative = await noFinanceDeployedResolver.ResolveSettlementModeAsync(
            tenantId,
            CommercialSettlementMode.NativeFinance,
            100m
        );
        forcedNative.IsFailure.Should().BeTrue();
        forcedNative.Error.Code.Should().Be(ErrorCodes.CommercialNativeFinanceUnavailable);

        var freeZeroMode = await noFinanceDeployedResolver.ResolveSettlementModeAsync(
            tenantId,
            CommercialSettlementMode.FreeNonCommercial,
            0m
        );
        freeZeroMode.IsSuccess.Should().BeTrue();
        freeZeroMode.Value.Should().Be(CommercialSettlementMode.FreeNonCommercial);

        var pricedFreeNoFinance = await noFinanceDeployedResolver.ResolveSettlementModeAsync(
            tenantId,
            CommercialSettlementMode.FreeNonCommercial,
            25m
        );
        pricedFreeNoFinance.IsFailure.Should().BeTrue();
        pricedFreeNoFinance
            .Error.Code.Should()
            .Be(ErrorCodes.CommercialFreeSettlementRequiresZeroTotal);

        var emptyTenantCaps = await enabledResolver.ResolveAsync(Guid.Empty);
        emptyTenantCaps.CanUseNativeFinance.Should().BeFalse();
        emptyTenantCaps.CanUseNativeCatalogPricing.Should().BeFalse();
    }

    [Fact]
    public void AddCoreApplication_RegistersPersonnelAndCommercialResolversViaTryAdd()
    {
        var services = new ServiceCollection();
        services.AddCoreApplication();

        services
            .Should()
            .ContainSingle(d =>
                d.ServiceType == typeof(IPersonnelDirectoryReader)
                && d.ImplementationType == typeof(CompositePersonnelDirectoryReader)
            );
        services
            .Should()
            .ContainSingle(d =>
                d.ServiceType == typeof(ICommercialCapabilityResolver)
                && d.ImplementationType == typeof(CommercialCapabilityResolver)
            );
    }

    private sealed record UnprojectedDomainEvent : DomainEvent;

    private sealed class MinimalOperationalScopeAccessResolver : IOperationalScopeAccessResolver
    {
        public Task<bool> CanAccessAsync(
            Guid tenantId,
            OperationalScopeTarget target,
            CancellationToken ct = default
        ) => Task.FromResult(false);

        public Task<IReadOnlyCollection<Guid>> GetAccessibleResourceIdsAsync(
            Guid tenantId,
            IReadOnlyCollection<OperationalScopeTarget> targets,
            CancellationToken ct = default
        ) => Task.FromResult<IReadOnlyCollection<Guid>>(Array.Empty<Guid>());

        public Task<IReadOnlyCollection<Guid>> GetAccessibleFacilityIdsAsync(
            Guid tenantId,
            IReadOnlyCollection<OperationalScopeTarget> targets,
            CancellationToken ct = default
        ) => Task.FromResult<IReadOnlyCollection<Guid>>(Array.Empty<Guid>());

        public Task<IReadOnlyCollection<Guid>> GetAccessibleSiteIdsAsync(
            Guid tenantId,
            IReadOnlyCollection<OperationalScopeTarget> targets,
            CancellationToken ct = default
        ) => Task.FromResult<IReadOnlyCollection<Guid>>(Array.Empty<Guid>());
    }
}
