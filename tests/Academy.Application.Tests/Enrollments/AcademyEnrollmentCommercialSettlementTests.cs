using System.Linq.Expressions;
using Academy.Application.Abstractions;
using Academy.Application.Commands;
using Academy.Application.Queries;
using Academy.Domain.Entities;
using Academy.Domain.Enums;
using Academy.Infrastructure.DataExchange;
using AstraFlow.Assertions;
using Core.Application.Abstractions;
using Core.Application.Abstractions.Commercial;
using Core.Application.Abstractions.Sports;
using Core.Application.Common;
using Core.Application.DataExchange;
using Core.Application.Localization;
using Core.Domain.Enums;
using Core.Domain.Events;
using NSubstitute;

namespace Academy.Application.Tests.Enrollments;

/// <summary>
/// Verifies commercial settlement modes, capability-aware optionality for CatalogPricing/Finance,
/// billing-bypass defenses, explicit external settlement confirmation, unified source references,
/// and fail-closed receivables projection/export when native Finance is disabled or absent.
/// </summary>
public sealed class AcademyEnrollmentCommercialSettlementTests
{
    private readonly Guid _tenantId = Guid.Parse("aaaaaaaa-1111-1111-1111-111111111111");
    private readonly Guid _branchId = Guid.Parse("bbbbbbbb-2222-2222-2222-222222222222");
    private readonly Guid _athleteId = Guid.NewGuid();
    private readonly Guid _athleteContactId = Guid.NewGuid();
    private readonly Guid _offeringId = Guid.NewGuid();
    private readonly Guid _programId = Guid.NewGuid();
    private readonly Guid _sportId = Guid.NewGuid();
    private readonly Guid _actorId = Guid.NewGuid();

    [Fact]
    public async Task CreateAndActivate_FreeNonCommercialWithoutCatalogPricingOrFinance_EmitsOutboxEventAndActivatesWithoutOverride()
    {
        var added = new List<AcademyEnrollment>();
        var handler = CreateEnrollmentHandler(
            pricingContract: null,
            capabilityResolver: new StubCapabilityResolver(
                new CommercialCapabilities(
                    _tenantId,
                    CatalogPricingDeployed: false,
                    CatalogPricingEnabled: false,
                    FinanceDeployed: false,
                    FinanceEnabled: false,
                    VenueDeployed: false,
                    VenueEnabled: false,
                    SportsCoreDeployed: true,
                    SportsCoreEnabled: true
                )
            ),
            onAdded: e => added.Add(e),
            out var enrollmentRepo,
            out var athleteRepo,
            out var offeringRepo,
            out var unitOfWork,
            out var programRepo
        );

        var createResult = await handler.Handle(
            new CreateGovernedEnrollmentCommand(
                _athleteId,
                _offeringId,
                PriceAmount: 0m,
                PriceCurrency: "SAR",
                SettlementMode: CommercialSettlementMode.FreeNonCommercial
            ),
            CancellationToken.None
        );

        createResult.IsSuccess.Should().BeTrue();
        createResult.Value.SettlementMode.Should().Be(CommercialSettlementMode.FreeNonCommercial);
        createResult
            .Value.ExternalSettlementStatus.Should()
            .Be(ExternalSettlementStatus.NotApplicable);
        createResult.Value.PriceAmount.Should().Be(0m);
        createResult.Value.BillingStatus.Should().Be("Unbilled");

        var entity = Assert.Single(added);
        var evt = entity
            .DomainEvents.OfType<EnrollmentBillingRequestedEvent>()
            .Should()
            .ContainSingle()
            .Subject;
        evt.SettlementMode.Should().Be(CommercialSettlementMode.FreeNonCommercial);
        evt.SourceEntityTypeKey.Should().Be("academy.enrollment");
        evt.SourceReference.Should().Be($"academy-enrollment:{entity.Id:N}");
        evt.TotalAmount.Should().Be(0m);

        enrollmentRepo.GetByIdAsync(entity.Id, Arg.Any<CancellationToken>()).Returns(entity);

        var activateHandler = CreateActivateHandler(
            enrollmentRepo,
            athleteRepo,
            offeringRepo,
            unitOfWork,
            programRepo,
            hasCommercialOverridePermission: false
        );
        var activateResult = await activateHandler.Handle(
            new ActivateEnrollmentCommand(entity.Id),
            CancellationToken.None
        );

        activateResult.IsSuccess.Should().BeTrue();
        activateResult.Value.Status.Should().Be("Active");
        activateResult.Value.BillingStatus.Should().NotBe("Paid");
    }

    [Fact]
    public async Task CreateEnrollment_WithoutCatalogPricing_MissingPriceOrInvalidCurrency_FailsValidationWithoutFabricatingZeroOrSar()
    {
        var handler = CreateEnrollmentHandler(
            pricingContract: null,
            capabilityResolver: new StubCapabilityResolver(
                new CommercialCapabilities(
                    _tenantId,
                    CatalogPricingDeployed: false,
                    CatalogPricingEnabled: false,
                    FinanceDeployed: false,
                    FinanceEnabled: false,
                    VenueDeployed: false,
                    VenueEnabled: false,
                    SportsCoreDeployed: true,
                    SportsCoreEnabled: true
                )
            ),
            onAdded: _ => { },
            out _,
            out _,
            out _,
            out _,
            out _
        );

        var missingPriceResult = await handler.Handle(
            new CreateGovernedEnrollmentCommand(
                _athleteId,
                _offeringId,
                PriceAmount: null,
                PriceCurrency: "EGP",
                SettlementMode: CommercialSettlementMode.ExternalSettlement
            ),
            CancellationToken.None
        );
        missingPriceResult.IsFailure.Should().BeTrue();
        missingPriceResult.Error.Code.Should().Be(ErrorCodes.Required);

        var missingCurrencyResult = await handler.Handle(
            new CreateGovernedEnrollmentCommand(
                _athleteId,
                _offeringId,
                PriceAmount: 300m,
                PriceCurrency: "",
                SettlementMode: CommercialSettlementMode.ExternalSettlement
            ),
            CancellationToken.None
        );
        missingCurrencyResult.IsFailure.Should().BeTrue();
        missingCurrencyResult.Error.Code.Should().Be(ErrorCodes.InvalidFormat);
    }

    [Fact]
    public async Task CreateEnrollment_CatalogPricingAndBillingBypassGuards_EnforceAuthority()
    {
        var pricingMock = Substitute.For<ICatalogPricingContract>();
        pricingMock
            .ValidateOrResolveQuoteAsync(
                _tenantId,
                Arg.Any<Guid?>(),
                _offeringId,
                Arg.Any<Guid>(),
                "SAR",
                Arg.Any<decimal?>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(
                Result.Success(
                    new CatalogQuoteValidationDto(
                        Guid.NewGuid(),
                        _offeringId,
                        _athleteContactId,
                        250m,
                        "SAR",
                        DateTime.UtcNow.AddDays(5),
                        true
                    )
                )
            );

        var handlerWithCatalog = CreateEnrollmentHandler(
            pricingContract: pricingMock,
            capabilityResolver: new StubCapabilityResolver(
                new CommercialCapabilities(
                    _tenantId,
                    CatalogPricingDeployed: true,
                    CatalogPricingEnabled: true,
                    FinanceDeployed: true,
                    FinanceEnabled: true,
                    VenueDeployed: false,
                    VenueEnabled: false,
                    SportsCoreDeployed: true,
                    SportsCoreEnabled: true
                )
            ),
            onAdded: _ => { },
            out _,
            out _,
            out _,
            out _,
            out _
        );

        // Positive CatalogPricing quote cannot be bypassed via FreeNonCommercial
        var bypassResult = await handlerWithCatalog.Handle(
            new CreateGovernedEnrollmentCommand(
                _athleteId,
                _offeringId,
                PriceAmount: 0m,
                SettlementMode: CommercialSettlementMode.FreeNonCommercial
            ),
            CancellationToken.None
        );
        bypassResult.IsFailure.Should().BeTrue();
        await pricingMock
            .Received(1)
            .ValidateOrResolveQuoteAsync(
                _tenantId,
                Arg.Any<Guid?>(),
                _offeringId,
                Arg.Any<Guid>(),
                "SAR",
                0m,
                Arg.Any<CancellationToken>()
            );

        // Supplying CatalogPriceId when CatalogPricing is disabled/unavailable must fail closed
        var handlerWithoutCatalog = CreateEnrollmentHandler(
            pricingContract: null,
            capabilityResolver: new StubCapabilityResolver(
                new CommercialCapabilities(
                    _tenantId,
                    CatalogPricingDeployed: false,
                    CatalogPricingEnabled: false,
                    FinanceDeployed: false,
                    FinanceEnabled: false,
                    VenueDeployed: false,
                    VenueEnabled: false,
                    SportsCoreDeployed: true,
                    SportsCoreEnabled: true
                )
            ),
            onAdded: _ => { },
            out _,
            out _,
            out _,
            out _,
            out _
        );
        var catalogIdResult = await handlerWithoutCatalog.Handle(
            new CreateGovernedEnrollmentCommand(
                _athleteId,
                _offeringId,
                CatalogPriceId: Guid.NewGuid(),
                PriceAmount: 100m,
                SettlementMode: CommercialSettlementMode.ExternalSettlement
            ),
            CancellationToken.None
        );
        catalogIdResult.IsFailure.Should().BeTrue();
        catalogIdResult.Error.Code.Should().Be("CatalogPricingUnavailable");
    }

    [Fact]
    public async Task ExternalSettlement_PendingBlocksActivation_ExplicitConfirmSucceedsIsIdempotentAndRejectsConflict()
    {
        var added = new List<AcademyEnrollment>();
        var capabilities = new StubCapabilityResolver(
            new CommercialCapabilities(
                _tenantId,
                CatalogPricingDeployed: false,
                CatalogPricingEnabled: false,
                FinanceDeployed: false,
                FinanceEnabled: false,
                VenueDeployed: false,
                VenueEnabled: false,
                SportsCoreDeployed: true,
                SportsCoreEnabled: true
            )
        );
        var createHandler = CreateEnrollmentHandler(
            pricingContract: null,
            capabilityResolver: capabilities,
            onAdded: e => added.Add(e),
            out var enrollmentRepo,
            out var athleteRepo,
            out var offeringRepo,
            out var unitOfWork,
            out var programRepo
        );

        var created = await createHandler.Handle(
            new CreateGovernedEnrollmentCommand(
                _athleteId,
                _offeringId,
                PriceAmount: 600m,
                PriceCurrency: "SAR",
                SettlementMode: CommercialSettlementMode.ExternalSettlement
            ),
            CancellationToken.None
        );

        created.IsSuccess.Should().BeTrue();
        created.Value.SettlementMode.Should().Be(CommercialSettlementMode.ExternalSettlement);
        created
            .Value.ExternalSettlementStatus.Should()
            .Be(ExternalSettlementStatus.PendingExternalReference);
        created.Value.BillingStatus.Should().Be("Unbilled");

        var entity = Assert.Single(added);
        enrollmentRepo.GetByIdAsync(entity.Id, Arg.Any<CancellationToken>()).Returns(entity);

        // Activation must fail while external reference is pending and no commercial override is provided
        var activateHandler = CreateActivateHandler(
            enrollmentRepo,
            athleteRepo,
            offeringRepo,
            unitOfWork,
            programRepo,
            hasCommercialOverridePermission: false
        );
        var blockedActivate = await activateHandler.Handle(
            new ActivateEnrollmentCommand(entity.Id),
            CancellationToken.None
        );
        blockedActivate.IsFailure.Should().BeTrue();
        blockedActivate.Error.Code.Should().Be("ExternalSettlementConfirmationRequired");

        // Confirm external settlement explicitly
        var clock = Substitute.For<IDateTimeProvider>();
        var fixedNow = new DateTime(2026, 12, 9, 10, 0, 0, DateTimeKind.Utc);
        clock.UtcNow.Returns(fixedNow);
        var user = CreateCurrentUser(hasCommercialOverridePermission: false);
        var confirmHandler = new ConfirmEnrollmentExternalSettlementCommandHandler(
            enrollmentRepo,
            athleteRepo,
            offeringRepo,
            unitOfWork,
            user,
            AcademyTestDoubles.AllowAllBranches(),
            clock
        );

        var confirmed = await confirmHandler.Handle(
            new ConfirmEnrollmentExternalSettlementCommand(entity.Id, "POS-88412", "Terminal #4"),
            CancellationToken.None
        );
        confirmed.IsSuccess.Should().BeTrue();
        confirmed
            .Value.ExternalSettlementStatus.Should()
            .Be(ExternalSettlementStatus.ExternallyConfirmed);
        confirmed.Value.ExternalSettlementReference.Should().Be("POS-88412");
        confirmed.Value.ExternalSettlementConfirmedAtUtc.Should().Be(fixedNow);
        confirmed.Value.BillingStatus.Should().Be("Unbilled");

        // Idempotent replay with same reference succeeds without mutation
        var replay = await confirmHandler.Handle(
            new ConfirmEnrollmentExternalSettlementCommand(entity.Id, "POS-88412"),
            CancellationToken.None
        );
        replay.IsSuccess.Should().BeTrue();
        replay.Value.ExternalSettlementReference.Should().Be("POS-88412");

        // Conflicting reference returns Conflict
        var conflict = await confirmHandler.Handle(
            new ConfirmEnrollmentExternalSettlementCommand(entity.Id, "POS-DIFFERENT"),
            CancellationToken.None
        );
        conflict.IsFailure.Should().BeTrue();
        conflict.Error.Type.Should().Be(ErrorType.Conflict);

        // Now activation succeeds without commercial override!
        var active = await activateHandler.Handle(
            new ActivateEnrollmentCommand(entity.Id),
            CancellationToken.None
        );
        active.IsSuccess.Should().BeTrue();
        active.Value.Status.Should().Be("Active");
    }

    [Fact]
    public async Task ExternalSettlement_InlineReferenceSetsConfirmedImmediately_AndRejectsForeignOrNativeConfirm()
    {
        var added = new List<AcademyEnrollment>();
        var capabilities = new StubCapabilityResolver(
            new CommercialCapabilities(
                _tenantId,
                false,
                false,
                false,
                false,
                false,
                false,
                true,
                true
            )
        );
        var createHandler = CreateEnrollmentHandler(
            pricingContract: null,
            capabilityResolver: capabilities,
            onAdded: e => added.Add(e),
            out var enrollmentRepo,
            out var athleteRepo,
            out var offeringRepo,
            out var unitOfWork,
            out _
        );

        var inline = await createHandler.Handle(
            new CreateGovernedEnrollmentCommand(
                _athleteId,
                _offeringId,
                PriceAmount: 450m,
                SettlementMode: CommercialSettlementMode.ExternalSettlement,
                ExternalSettlementReference: "EXT-INLINE-99"
            ),
            CancellationToken.None
        );
        inline.IsSuccess.Should().BeTrue();
        inline
            .Value.ExternalSettlementStatus.Should()
            .Be(ExternalSettlementStatus.ExternallyConfirmed);
        inline.Value.ExternalSettlementReference.Should().Be("EXT-INLINE-99");
        inline.Value.BillingStatus.Should().NotBe("Paid");

        // Reject confirming a NativeFinance enrollment
        var nativeEntity = new AcademyEnrollment
        {
            Id = Guid.NewGuid(),
            TenantId = _tenantId,
            AthleteId = _athleteId,
            OfferingId = _offeringId,
            PriceAmount = 450m,
            SettlementMode = CommercialSettlementMode.NativeFinance,
        };
        enrollmentRepo
            .GetByIdAsync(nativeEntity.Id, Arg.Any<CancellationToken>())
            .Returns(nativeEntity);

        var clock = Substitute.For<IDateTimeProvider>();
        clock.UtcNow.Returns(DateTime.UtcNow);
        var confirmHandler = new ConfirmEnrollmentExternalSettlementCommandHandler(
            enrollmentRepo,
            athleteRepo,
            offeringRepo,
            unitOfWork,
            CreateCurrentUser(false),
            AcademyTestDoubles.AllowAllBranches(),
            clock
        );

        var wrongMode = await confirmHandler.Handle(
            new ConfirmEnrollmentExternalSettlementCommand(nativeEntity.Id, "EXT-WRONG"),
            CancellationToken.None
        );
        wrongMode.IsFailure.Should().BeTrue();
        wrongMode.Error.Code.Should().Be("SettlementModeNotExternal");

        // ExternalSettlement is blocked when native Finance is active
        var activeFinanceHandler = CreateEnrollmentHandler(
            pricingContract: null,
            capabilityResolver: new StubCapabilityResolver(
                new CommercialCapabilities(
                    _tenantId,
                    false,
                    false,
                    true,
                    true,
                    false,
                    false,
                    true,
                    true
                )
            ),
            onAdded: _ => { },
            out _,
            out _,
            out _,
            out _,
            out _
        );
        var blockedWithFinance = await activeFinanceHandler.Handle(
            new CreateGovernedEnrollmentCommand(
                _athleteId,
                _offeringId,
                PriceAmount: 450m,
                SettlementMode: CommercialSettlementMode.ExternalSettlement,
                ExternalSettlementReference: "EXT-BLOCKED"
            ),
            CancellationToken.None
        );
        blockedWithFinance.IsFailure.Should().BeTrue();
        blockedWithFinance.Error.Type.Should().Be(ErrorType.Conflict);
    }

    [Fact]
    public async Task HandoffToFinance_UsesUnifiedSourceReference_AndFailsClosedWhenFinanceDisabledOrNonNative()
    {
        var enrollmentRepo = Substitute.For<IAcademyRepository<AcademyEnrollment>>();
        var athleteRepo = Substitute.For<IAcademyRepository<AcademyAthlete>>();
        var offeringRepo = Substitute.For<IAcademyRepository<ProgramOffering>>();
        var unitOfWork = Substitute.For<IAcademyUnitOfWork>();
        var finance = Substitute.For<IFinanceContract>();

        var nativeEnrollment = new AcademyEnrollment
        {
            Id = Guid.NewGuid(),
            TenantId = _tenantId,
            AthleteId = _athleteId,
            OfferingId = _offeringId,
            PriceAmount = 750m,
            PriceCurrency = "SAR",
            SettlementMode = CommercialSettlementMode.NativeFinance,
        };
        var externalEnrollment = new AcademyEnrollment
        {
            Id = Guid.NewGuid(),
            TenantId = _tenantId,
            AthleteId = _athleteId,
            OfferingId = _offeringId,
            PriceAmount = 750m,
            PriceCurrency = "SAR",
            SettlementMode = CommercialSettlementMode.ExternalSettlement,
        };

        enrollmentRepo
            .GetByIdAsync(nativeEnrollment.Id, Arg.Any<CancellationToken>())
            .Returns(nativeEnrollment);
        enrollmentRepo
            .GetByIdAsync(externalEnrollment.Id, Arg.Any<CancellationToken>())
            .Returns(externalEnrollment);
        athleteRepo.GetByIdAsync(_athleteId, Arg.Any<CancellationToken>()).Returns(CreateAthlete());
        offeringRepo
            .GetByIdAsync(_offeringId, Arg.Any<CancellationToken>())
            .Returns(CreateOffering());

        finance
            .CreateEnrollmentInvoiceAsync(
                _tenantId,
                nativeEnrollment.Id,
                _athleteContactId,
                _athleteContactId,
                750m,
                "SAR",
                Arg.Any<string>(),
                Arg.Any<string>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(
                Result.Success(
                    new FinanceInvoiceSummaryDto(
                        Guid.NewGuid(),
                        "INV-2026-100",
                        "Issued",
                        750m,
                        "SAR",
                        _athleteContactId,
                        _athleteContactId,
                        $"academy-enrollment:{nativeEnrollment.Id:N}",
                        DateTime.UtcNow
                    )
                )
            );

        var enabledResolver = new StubCapabilityResolver(
            new CommercialCapabilities(_tenantId, true, true, true, true, false, false, true, true)
        );
        var enabledHandler = new HandoffEnrollmentToFinanceCommandHandler(
            enrollmentRepo,
            athleteRepo,
            offeringRepo,
            unitOfWork,
            CreateCurrentUser(false),
            AcademyTestDoubles.AllowAllBranches(),
            finance,
            enabledResolver
        );

        var ok = await enabledHandler.Handle(
            new HandoffEnrollmentToFinanceCommand(nativeEnrollment.Id),
            CancellationToken.None
        );
        ok.IsSuccess.Should().BeTrue();
        await finance
            .Received(1)
            .CreateEnrollmentInvoiceAsync(
                _tenantId,
                nativeEnrollment.Id,
                _athleteContactId,
                _athleteContactId,
                750m,
                "SAR",
                Arg.Any<string>(),
                $"academy-enrollment:{nativeEnrollment.Id:N}",
                Arg.Any<CancellationToken>()
            );

        var wrongMode = await enabledHandler.Handle(
            new HandoffEnrollmentToFinanceCommand(externalEnrollment.Id),
            CancellationToken.None
        );
        wrongMode.IsFailure.Should().BeTrue();
        wrongMode.Error.Code.Should().Be("SettlementModeNotNativeFinance");

        // When Finance is disabled or absent, handoff fails closed
        var disabledHandler = new HandoffEnrollmentToFinanceCommandHandler(
            enrollmentRepo,
            athleteRepo,
            offeringRepo,
            unitOfWork,
            CreateCurrentUser(false),
            AcademyTestDoubles.AllowAllBranches(),
            financeContract: null,
            enabledResolver
        );
        var unavailable = await disabledHandler.Handle(
            new HandoffEnrollmentToFinanceCommand(nativeEnrollment.Id),
            CancellationToken.None
        );
        unavailable.IsFailure.Should().BeTrue();
        unavailable.Error.Code.Should().Be("FinanceUnavailable");
    }

    [Fact]
    public async Task ReceivablesQueryAndDataExchange_WhenFinanceUnavailable_ReportCommercialModesWithoutCrashingOrMarkingPaid()
    {
        var enrollmentRepo = Substitute.For<IAcademyRepository<AcademyEnrollment>>();
        var athleteRepo = Substitute.For<IAcademyRepository<AcademyAthlete>>();
        var offeringRepo = Substitute.For<IAcademyRepository<ProgramOffering>>();
        var programRepo = Substitute.For<IAcademyRepository<AcademyProgram>>();

        var freeEnrollment = new AcademyEnrollment
        {
            Id = Guid.NewGuid(),
            TenantId = _tenantId,
            AthleteId = _athleteId,
            OfferingId = _offeringId,
            EnrollmentDate = new DateOnly(2026, 12, 1),
            PriceAmount = 0m,
            PriceCurrency = "SAR",
            Status = EnrollmentStatus.Active,
            BillingStatus = BillingStatus.Unbilled,
            SettlementMode = CommercialSettlementMode.FreeNonCommercial,
        };
        var externalConfirmed = new AcademyEnrollment
        {
            Id = Guid.NewGuid(),
            TenantId = _tenantId,
            AthleteId = _athleteId,
            OfferingId = _offeringId,
            EnrollmentDate = new DateOnly(2026, 12, 2),
            PriceAmount = 500m,
            PriceCurrency = "SAR",
            Status = EnrollmentStatus.Active,
            BillingStatus = BillingStatus.Unbilled,
            SettlementMode = CommercialSettlementMode.ExternalSettlement,
            ExternalSettlementStatus = ExternalSettlementStatus.ExternallyConfirmed,
            ExternalSettlementReference = "BANK-WIRE-42",
            ExternalSettlementConfirmedAtUtc = new DateTime(2026, 12, 3, 8, 0, 0, DateTimeKind.Utc),
        };
        var nativeUnpaid = new AcademyEnrollment
        {
            Id = Guid.NewGuid(),
            TenantId = _tenantId,
            AthleteId = _athleteId,
            OfferingId = _offeringId,
            EnrollmentDate = new DateOnly(2026, 12, 4),
            PriceAmount = 800m,
            PriceCurrency = "SAR",
            Status = EnrollmentStatus.PendingFinance,
            BillingStatus = BillingStatus.Invoiced,
            FinanceInvoiceReference = "INV-LEGACY-1",
            SettlementMode = CommercialSettlementMode.NativeFinance,
        };

        enrollmentRepo
            .FindAsync(
                Arg.Any<Expression<Func<AcademyEnrollment, bool>>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns([freeEnrollment, externalConfirmed, nativeUnpaid]);
        offeringRepo
            .FindAsync(
                Arg.Any<Expression<Func<ProgramOffering, bool>>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns([CreateOffering()]);
        programRepo
            .FindAsync(
                Arg.Any<Expression<Func<AcademyProgram, bool>>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns([CreateProgram()]);
        athleteRepo
            .FindAsync(
                Arg.Any<Expression<Func<AcademyAthlete, bool>>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns([CreateAthlete()]);

        var disabledCapabilities = new StubCapabilityResolver(
            new CommercialCapabilities(
                _tenantId,
                false,
                false,
                false,
                false,
                false,
                false,
                true,
                true
            )
        );
        var queryHandler = new GetAcademyFeesReceivablesQueryHandler(
            enrollmentRepo,
            offeringRepo,
            programRepo,
            athleteRepo,
            CreateCurrentUser(false),
            AcademyTestDoubles.AllowAllBranches(),
            AcademyTestDoubles.UnrestrictedScopeGuard(),
            financeContract: null,
            capabilityResolver: disabledCapabilities
        );

        var receivables = await queryHandler.Handle(
            new GetAcademyFeesReceivablesQuery(),
            CancellationToken.None
        );

        receivables.IsSuccess.Should().BeTrue();
        receivables
            .Value.BlockedCapabilities.Should()
            .Contain(c => c.StartsWith("Finance.NativeBilling", StringComparison.Ordinal));

        var freeItem = receivables.Value.Items.Single(x => x.EnrollmentId == freeEnrollment.Id);
        freeItem.BillingStatus.Should().Be("FreeNonCommercial");
        freeItem.OutstandingAmount.Should().Be(0m);
        freeItem.PaidAmount.Should().Be(0m);

        var extItem = receivables.Value.Items.Single(x => x.EnrollmentId == externalConfirmed.Id);
        extItem.BillingStatus.Should().Be("ExternallyConfirmed");
        extItem.ExternalSettlementReference.Should().Be("BANK-WIRE-42");
        extItem.OutstandingAmount.Should().Be(0m);
        extItem.PaidAmount.Should().Be(0m);

        var nativeItem = receivables.Value.Items.Single(x => x.EnrollmentId == nativeUnpaid.Id);
        nativeItem.BillingStatus.Should().Be("FinanceUnavailable");
        nativeItem.FinanceInvoiceStatus.Should().Be("Unavailable");
        nativeItem.PaidAmount.Should().Be(0m);
        nativeItem.OutstandingAmount.Should().Be(800m);

        var exporter = new AcademyFeesReceivableDataExchangeProvider(
            enrollmentRepo,
            athleteRepo,
            offeringRepo,
            programRepo,
            AcademyTestDoubles.AllowAllBranches(),
            AcademyTestDoubles.PassthroughIdEncryption(),
            AcademyTestDoubles.UnrestrictedFieldsResolver(),
            financeContract: null,
            capabilityResolver: disabledCapabilities
        );
        var exportedRows = new List<IReadOnlyDictionary<string, string?>>();
        await foreach (
            var row in exporter.ExportRowsAsync(
                new DataExchangeExportQuery(
                    _tenantId,
                    null,
                    null,
                    null,
                    new HashSet<string>(StringComparer.OrdinalIgnoreCase)
                )
            )
        )
        {
            exportedRows.Add(row);
        }

        exportedRows.Should().HaveCount(3);
        exportedRows.Should().Contain(r => r["FinanceInvoiceStatus"] == "Unavailable");
        exportedRows.Should().Contain(r => r["FinanceInvoiceStatus"] == "ExternallyConfirmed");
    }

    private CreateGovernedEnrollmentCommandHandler CreateEnrollmentHandler(
        ICatalogPricingContract? pricingContract,
        ICommercialCapabilityResolver? capabilityResolver,
        Action<AcademyEnrollment> onAdded,
        out IAcademyRepository<AcademyEnrollment> enrollmentRepo,
        out IAcademyRepository<AcademyAthlete> athleteRepo,
        out IAcademyRepository<ProgramOffering> offeringRepo,
        out IAcademyUnitOfWork unitOfWork,
        out IAcademyRepository<AcademyProgram> programRepo
    )
    {
        enrollmentRepo = Substitute.For<IAcademyRepository<AcademyEnrollment>>();
        athleteRepo = Substitute.For<IAcademyRepository<AcademyAthlete>>();
        offeringRepo = Substitute.For<IAcademyRepository<ProgramOffering>>();
        var trialRepo = Substitute.For<IAcademyRepository<AcademyTrial>>();
        unitOfWork = Substitute.For<IAcademyUnitOfWork>();
        programRepo = Substitute.For<IAcademyRepository<AcademyProgram>>();
        var seasonRepo = Substitute.For<IAcademyRepository<AcademySeason>>();

        athleteRepo.GetByIdAsync(_athleteId, Arg.Any<CancellationToken>()).Returns(CreateAthlete());
        offeringRepo
            .GetByIdAsync(_offeringId, Arg.Any<CancellationToken>())
            .Returns(CreateOffering());
        programRepo.GetByIdAsync(_programId, Arg.Any<CancellationToken>()).Returns(CreateProgram());
        enrollmentRepo
            .FindAsync(
                Arg.Any<Expression<Func<AcademyEnrollment, bool>>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(new List<AcademyEnrollment>());
        enrollmentRepo
            .AddAsync(Arg.Do<AcademyEnrollment>(onAdded), Arg.Any<CancellationToken>())
            .Returns(ci => Task.FromResult(ci.ArgAt<AcademyEnrollment>(0)));

        return new CreateGovernedEnrollmentCommandHandler(
            enrollmentRepo,
            athleteRepo,
            offeringRepo,
            trialRepo,
            unitOfWork,
            CreateCurrentUser(hasCommercialOverridePermission: false),
            programRepo,
            seasonRepo,
            Substitute.For<IAuditService>(),
            AcademyTestDoubles.AllowAllBranches(),
            pricingContract,
            capabilityResolver
        );
    }

    private ActivateEnrollmentCommandHandler CreateActivateHandler(
        IAcademyRepository<AcademyEnrollment> enrollmentRepo,
        IAcademyRepository<AcademyAthlete> athleteRepo,
        IAcademyRepository<ProgramOffering> offeringRepo,
        IAcademyUnitOfWork unitOfWork,
        IAcademyRepository<AcademyProgram> programRepo,
        bool hasCommercialOverridePermission
    ) =>
        new(
            enrollmentRepo,
            athleteRepo,
            offeringRepo,
            unitOfWork,
            CreateCurrentUser(hasCommercialOverridePermission),
            programRepo,
            AcademyTestDoubles.DefaultSportsContract(),
            AcademyTestDoubles.AllowAllBranches(),
            Substitute.For<IAuditService>()
        );

    private ICurrentUser CreateCurrentUser(bool hasCommercialOverridePermission)
    {
        var user = Substitute.For<ICurrentUser>();
        user.Id.Returns(_actorId);
        user.TenantId.Returns(_tenantId);
        user.IsAuthenticated.Returns(true);
        user.IsOperationalUser.Returns(true);
        user.CanAccessTenant(_tenantId).Returns(true);
        user.PermissionScopes.Returns(new Dictionary<string, string>());
        user.HasPermission("academy-enrollments.create").Returns(true);
        user.HasPermission("academy-enrollments.update").Returns(true);
        user.HasPermission("academy-enrollments.view").Returns(true);
        user.HasPermission("academy-enrollments.commercial-override")
            .Returns(hasCommercialOverridePermission);
        return user;
    }

    private AcademyAthlete CreateAthlete() =>
        new()
        {
            Id = _athleteId,
            TenantId = _tenantId,
            ContactId = _athleteContactId,
            AthleteProfileId = Guid.NewGuid(),
            FirstNameEn = "Omar",
            LastNameEn = "Fathy",
            FirstNameAr = "عمر",
            LastNameAr = "فتحي",
            DateOfBirth = new DateOnly(2014, 5, 10),
            Status = "Active",
        };

    private ProgramOffering CreateOffering() =>
        new()
        {
            Id = _offeringId,
            TenantId = _tenantId,
            ProgramId = _programId,
            BranchId = _branchId,
            NameEn = "Football U12 Term 1",
            NameAr = "كرة قدم تحت 12",
            MaxCapacity = 20,
            EnrolledCount = 0,
            Status = OfferingStatus.OpenForEnrollment,
        };

    private AcademyProgram CreateProgram() =>
        new()
        {
            Id = _programId,
            TenantId = _tenantId,
            SportId = _sportId,
            NameEn = "Youth Football",
            NameAr = "كرة قدم للناشئين",
            Status = ProgramStatus.Published,
        };

    private sealed class StubCapabilityResolver : ICommercialCapabilityResolver
    {
        private readonly CommercialCapabilities _capabilities;

        public StubCapabilityResolver(CommercialCapabilities capabilities) =>
            _capabilities = capabilities;

        public Task<CommercialCapabilities> ResolveAsync(
            Guid tenantId,
            CancellationToken ct = default
        ) => Task.FromResult(_capabilities);

        public async Task<Result<CommercialSettlementMode>> ResolveSettlementModeAsync(
            Guid tenantId,
            CommercialSettlementMode? requestedMode,
            decimal totalAmount,
            CancellationToken ct = default
        )
        {
            var cap = await ResolveAsync(tenantId, ct);
            if (totalAmount < 0m)
            {
                return Result.Failure<CommercialSettlementMode>(
                    Error.Validation("Range", "Price amount cannot be negative.")
                );
            }

            if (requestedMode.HasValue)
            {
                if (cap.SupportsSettlementMode(requestedMode.Value, totalAmount))
                {
                    return Result.Success(requestedMode.Value);
                }

                return Result.Failure<CommercialSettlementMode>(
                    requestedMode.Value switch
                    {
                        CommercialSettlementMode.NativeFinance => Error.Conflict(
                            ErrorCodes.CommercialNativeFinanceUnavailable,
                            "Native SCRIPE Finance settlement is not available for this tenant."
                        ),
                        CommercialSettlementMode.ExternalSettlement => Error.Conflict(
                            ErrorCodes.CommercialExternalSettlementConflict,
                            "External settlement cannot be used while native SCRIPE Finance is active for this tenant."
                        ),
                        CommercialSettlementMode.FreeNonCommercial => Error.Conflict(
                            ErrorCodes.CommercialFreeSettlementRequiresZeroTotal,
                            "Free non-commercial settlement is only permitted when total amount is zero."
                        ),
                        _ => Error.Validation(
                            ErrorCodes.InvalidFormat,
                            "Unknown commercial settlement mode."
                        ),
                    }
                );
            }

            return Result.Success(cap.GetDefaultSettlementMode(totalAmount));
        }
    }
}
