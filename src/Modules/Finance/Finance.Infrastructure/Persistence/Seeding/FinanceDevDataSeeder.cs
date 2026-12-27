using Core.Domain.Enums;
using Core.Infrastructure.Architecture;
using Finance.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Finance.Infrastructure.Persistence.Seeding;

/// <summary>
/// Development data seeder for Finance module.
/// Seeds customer invoices across states (Paid, PartiallyPaid, Issued), line items,
/// recorded external payments, settlement payment allocations, and payment receipts.
/// </summary>
public partial class FinanceDevDataSeeder : IModuleDevDataSeeder
{
    public string ModuleName => "Finance";
    public int Order => 70;

    public async Task SeedDevAsync(IServiceProvider serviceProvider, CancellationToken ct = default)
    {
        var logger = serviceProvider
            .GetRequiredService<ILoggerFactory>()
            .CreateLogger("FinanceDevDataSeeder");
        using var scope = serviceProvider.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<FinanceDbContext>();

        logger.LogInformation("🌱 Seeding Finance development test data...");

        var utcNow = DateTime.UtcNow;

        var existingInvoices = await context
            .CustomerInvoices.IgnoreQueryFilters()
            .Select(i => i.InvoiceNumber)
            .ToListAsync(ct);

        // ══════════════════════════════════════════════════════════════
        // 1. Al-Ahly Sports Academy (Tenant 1 - EGP)
        // ══════════════════════════════════════════════════════════════

        // Invoice 1: Term registration (Paid)
        if (!existingInvoices.Contains("INV-AHLY-2026-001"))
        {
            var inv1 = new CustomerInvoice
            {
                Id = Guid.NewGuid(),
                TenantId = DevSeedConstants.AhlyTenantId,
                InvoiceNumber = "INV-AHLY-2026-001",
                Status = InvoiceStatus.Paid,
                CustomerContactId = DevSeedConstants.AthleteOmarContactId,
                PayerContactId = DevSeedConstants.ParentFaroukContactId,
                CurrencyCode = "EGP",
                SubtotalAmount = 4500m,
                DiscountAmount = 0m,
                TaxAmount = 0m,
                TotalAmount = 4500m,
                AdjustmentAmount = 0m,
                PaidAmount = 4500m,
                ReservationId = new Guid("d7381f81-7384-4213-b464-f39bc207da9d"), // RES-AHLY-1008 (Cancelled)
                IssuedAtUtc = utcNow.AddDays(-10),
                DueAtUtc = utcNow.AddDays(-3),
                Source = "VenueReservation",
                SourceReference = "RES-AHLY-1008",
                ScopeLevel = OperationalScopeLevel.Branch,
                BranchId = DevSeedConstants.AhlyMainBranchId,
                SiteId = DevSeedConstants.AhlyMainSiteId,
                DepartmentId = DevSeedConstants.AhlyYouthCoachingDeptId,
                CreatedAt = utcNow.AddDays(-10),
            };
            context.CustomerInvoices.Add(inv1);

            context.CustomerInvoiceLines.AddRange(
                new CustomerInvoiceLine
                {
                    Id = Guid.NewGuid(),
                    TenantId = DevSeedConstants.AhlyTenantId,
                    InvoiceId = inv1.Id,
                    Description = "Youth Football Academy Term Registration - Q4 2026",
                    LineType = InvoiceLineType.Charge,
                    Quantity = 1m,
                    UnitAmount = 3500m,
                    TotalAmount = 3500m,
                    AllocatedAmount = 3500m,
                    ScopeLevel = OperationalScopeLevel.Branch,
                    BranchId = DevSeedConstants.AhlyMainBranchId,
                    SiteId = DevSeedConstants.AhlyMainSiteId,
                    DepartmentId = DevSeedConstants.AhlyYouthCoachingDeptId,
                    SortOrder = 1,
                    CreatedAt = utcNow.AddDays(-10),
                },
                new CustomerInvoiceLine
                {
                    Id = Guid.NewGuid(),
                    TenantId = DevSeedConstants.AhlyTenantId,
                    InvoiceId = inv1.Id,
                    Description = "Official Academy Match Kit & Training Gear Bundle",
                    LineType = InvoiceLineType.Charge,
                    Quantity = 1m,
                    UnitAmount = 1000m,
                    TotalAmount = 1000m,
                    AllocatedAmount = 1000m,
                    ScopeLevel = OperationalScopeLevel.Branch,
                    BranchId = DevSeedConstants.AhlyMainBranchId,
                    SiteId = DevSeedConstants.AhlyMainSiteId,
                    DepartmentId = DevSeedConstants.AhlyYouthCoachingDeptId,
                    SortOrder = 2,
                    CreatedAt = utcNow.AddDays(-10),
                }
            );

            var pay1 = new RecordedPayment
            {
                Id = Guid.NewGuid(),
                TenantId = DevSeedConstants.AhlyTenantId,
                PaymentNumber = "PAY-AHLY-2026-001",
                Status = PaymentStatus.Allocated,
                Method = PaymentMethod.Card,
                CurrencyCode = "EGP",
                Amount = 4500m,
                AllocatedAmount = 4500m,
                PayerContactId = DevSeedConstants.ParentFaroukContactId,
                ReservationId = new Guid("d7381f81-7384-4213-b464-f39bc207da9d"), // RES-AHLY-1008 (Cancelled)
                ScopeLevel = OperationalScopeLevel.Branch,
                BranchId = DevSeedConstants.AhlyMainBranchId,
                SiteId = DevSeedConstants.AhlyMainSiteId,
                DepartmentId = DevSeedConstants.AhlyYouthCoachingDeptId,
                RecordedAtUtc = utcNow.AddDays(-9),
                RecordedByActorId = DevSeedConstants.AhlySuperUserId,
                IdempotencyKey = "seed-pay-ahly-001",
                ExternalReference = "TXN_CIB_8829104",
                Reason = "Online Academy Card Payment",
                CreatedAt = utcNow.AddDays(-9),
            };
            context.RecordedPayments.Add(pay1);

            context.PaymentAllocations.Add(
                new PaymentAllocation
                {
                    Id = Guid.NewGuid(),
                    TenantId = DevSeedConstants.AhlyTenantId,
                    PaymentId = pay1.Id,
                    InvoiceId = inv1.Id,
                    Amount = 4500m,
                    AllocatedAtUtc = utcNow.AddDays(-9),
                    IdempotencyKey = "seed-alloc-ahly-001",
                    CreatedAt = utcNow.AddDays(-9),
                }
            );

            context.PaymentReceipts.Add(
                new PaymentReceipt
                {
                    Id = Guid.NewGuid(),
                    TenantId = DevSeedConstants.AhlyTenantId,
                    RecordedPaymentId = pay1.Id,
                    ReceiptNumber = "REC-AHLY-2026-001",
                    IdempotencyKey = "seed-rec-ahly-001",
                    IssuedAtUtc = utcNow.AddDays(-9),
                    IssuedByActorId = DevSeedConstants.AhlySuperUserId,
                    AcknowledgementNotes = "Paid in full via Visa credit card.",
                    CreatedAt = utcNow.AddDays(-9),
                }
            );

            context.CustomerInvoiceAdjustments.Add(
                new CustomerInvoiceAdjustment
                {
                    Id = Guid.NewGuid(),
                    TenantId = DevSeedConstants.AhlyTenantId,
                    CustomerInvoiceId = inv1.Id,
                    PreviousPriceSnapshotId = Guid.NewGuid(),
                    ReplacementPriceSnapshotId = Guid.NewGuid(),
                    Amount = -250m,
                    TransitionCode = "SIBLING_DISC",
                    AdjustedAtUtc = utcNow.AddDays(-9),
                    AdjustedByActorId = DevSeedConstants.AhlySuperUserId,
                    CreatedAt = utcNow.AddDays(-9),
                }
            );
        }

        // Invoice 2: Clinic booking (Issued / Unpaid)
        if (!existingInvoices.Contains("INV-AHLY-2026-002"))
        {
            var inv2 = new CustomerInvoice
            {
                Id = Guid.NewGuid(),
                TenantId = DevSeedConstants.AhlyTenantId,
                InvoiceNumber = "INV-AHLY-2026-002",
                Status = InvoiceStatus.Issued,
                CustomerContactId = DevSeedConstants.AthleteOmarContactId,
                PayerContactId = DevSeedConstants.ParentFaroukContactId,
                CurrencyCode = "EGP",
                SubtotalAmount = 1200m,
                DiscountAmount = 0m,
                TaxAmount = 0m,
                TotalAmount = 1200m,
                AdjustmentAmount = 0m,
                PaidAmount = 0m,
                ReservationId = new Guid("67be5d07-9229-4479-85de-2f42af14c530"), // RES-AHLY-1002 (Confirmed)
                IssuedAtUtc = utcNow.AddDays(-2),
                DueAtUtc = utcNow.AddDays(5),
                Source = "VenueReservation",
                SourceReference = "RES-AHLY-1002",
                ScopeLevel = OperationalScopeLevel.Branch,
                BranchId = DevSeedConstants.AhlyMainBranchId,
                SiteId = DevSeedConstants.AhlyMainSiteId,
                DepartmentId = DevSeedConstants.AhlyCoachingDeptId,
                CreatedAt = utcNow.AddDays(-2),
            };
            context.CustomerInvoices.Add(inv2);

            context.CustomerInvoiceLines.Add(
                new CustomerInvoiceLine
                {
                    Id = Guid.NewGuid(),
                    TenantId = DevSeedConstants.AhlyTenantId,
                    InvoiceId = inv2.Id,
                    Description = "Advanced Striker Clinic with Coach Tarek (4 Sessions)",
                    LineType = InvoiceLineType.Charge,
                    Quantity = 1m,
                    UnitAmount = 1200m,
                    TotalAmount = 1200m,
                    ScopeLevel = OperationalScopeLevel.Branch,
                    BranchId = DevSeedConstants.AhlyMainBranchId,
                    SiteId = DevSeedConstants.AhlyMainSiteId,
                    DepartmentId = DevSeedConstants.AhlyCoachingDeptId,
                    SortOrder = 1,
                    CreatedAt = utcNow.AddDays(-2),
                }
            );
        }

        // Invoice 3: Coach pitch rental (PartiallyPaid)
        if (!existingInvoices.Contains("INV-AHLY-2026-003"))
        {
            var inv3 = new CustomerInvoice
            {
                Id = Guid.NewGuid(),
                TenantId = DevSeedConstants.AhlyTenantId,
                InvoiceNumber = "INV-AHLY-2026-003",
                Status = InvoiceStatus.PartiallyPaid,
                CustomerContactId = DevSeedConstants.CoachTarekContactId,
                PayerContactId = DevSeedConstants.CoachTarekContactId,
                CurrencyCode = "EGP",
                SubtotalAmount = 3000m,
                DiscountAmount = 500m,
                TaxAmount = 0m,
                TotalAmount = 2500m,
                AdjustmentAmount = 0m,
                PaidAmount = 1500m,
                ReservationId = new Guid("6c101382-e3fc-4b81-a90f-4714fc9c15d1"), // RES-AHLY-1007 (Confirmed)
                IssuedAtUtc = utcNow.AddDays(-5),
                DueAtUtc = utcNow.AddDays(2),
                Source = "VenueReservation",
                SourceReference = "RES-AHLY-1007",
                ScopeLevel = OperationalScopeLevel.Branch,
                BranchId = DevSeedConstants.AhlyEastBranchId,
                SiteId = DevSeedConstants.AhlyEastSiteId,
                DepartmentId = DevSeedConstants.AhlyCoachingDeptId,
                CreatedAt = utcNow.AddDays(-5),
            };
            context.CustomerInvoices.Add(inv3);

            context.CustomerInvoiceLines.Add(
                new CustomerInvoiceLine
                {
                    Id = Guid.NewGuid(),
                    TenantId = DevSeedConstants.AhlyTenantId,
                    InvoiceId = inv3.Id,
                    Description = "Private Pitch Rental - Elite Tactical Masterclass",
                    LineType = InvoiceLineType.Charge,
                    Quantity = 2m,
                    UnitAmount = 1500m,
                    DiscountAmount = 500m,
                    TotalAmount = 2500m,
                    AllocatedAmount = 1500m,
                    ScopeLevel = OperationalScopeLevel.Branch,
                    BranchId = DevSeedConstants.AhlyEastBranchId,
                    SiteId = DevSeedConstants.AhlyEastSiteId,
                    DepartmentId = DevSeedConstants.AhlyCoachingDeptId,
                    SortOrder = 1,
                    CreatedAt = utcNow.AddDays(-5),
                }
            );

            var pay3 = new RecordedPayment
            {
                Id = Guid.NewGuid(),
                TenantId = DevSeedConstants.AhlyTenantId,
                PaymentNumber = "PAY-AHLY-2026-002",
                Status = PaymentStatus.Allocated,
                Method = PaymentMethod.BankTransfer,
                CurrencyCode = "EGP",
                Amount = 1500m,
                AllocatedAmount = 1500m,
                PayerContactId = DevSeedConstants.CoachTarekContactId,
                ReservationId = new Guid("6c101382-e3fc-4b81-a90f-4714fc9c15d1"), // RES-AHLY-1007 (Confirmed)
                ScopeLevel = OperationalScopeLevel.Branch,
                BranchId = DevSeedConstants.AhlyEastBranchId,
                SiteId = DevSeedConstants.AhlyEastSiteId,
                DepartmentId = DevSeedConstants.AhlyCoachingDeptId,
                RecordedAtUtc = utcNow.AddDays(-4),
                RecordedByActorId = DevSeedConstants.AhlySuperUserId,
                IdempotencyKey = "seed-pay-ahly-002",
                ExternalReference = "WIRE_NBE_991204",
                Reason = "50% advance deposit for pitch rental",
                CreatedAt = utcNow.AddDays(-4),
            };
            context.RecordedPayments.Add(pay3);

            context.PaymentAllocations.Add(
                new PaymentAllocation
                {
                    Id = Guid.NewGuid(),
                    TenantId = DevSeedConstants.AhlyTenantId,
                    PaymentId = pay3.Id,
                    InvoiceId = inv3.Id,
                    Amount = 1500m,
                    AllocatedAtUtc = utcNow.AddDays(-4),
                    IdempotencyKey = "seed-alloc-ahly-002",
                    CreatedAt = utcNow.AddDays(-4),
                }
            );
        }

        // ══════════════════════════════════════════════════════════════
        // 2. City Football Performance Club (Tenant 2 - EUR)
        // ══════════════════════════════════════════════════════════════
        if (!existingInvoices.Contains("INV-CITY-2026-001"))
        {
            var invCity = new CustomerInvoice
            {
                Id = Guid.NewGuid(),
                TenantId = DevSeedConstants.CityTenantId,
                InvoiceNumber = "INV-CITY-2026-001",
                Status = InvoiceStatus.Paid,
                CustomerContactId = DevSeedConstants.VendorProSportContactId,
                PayerContactId = DevSeedConstants.VendorProSportContactId,
                CurrencyCode = "EUR",
                SubtotalAmount = 800m,
                DiscountAmount = 0m,
                TaxAmount = 0m,
                TotalAmount = 800m,
                AdjustmentAmount = 0m,
                PaidAmount = 800m,
                IssuedAtUtc = utcNow.AddDays(-8),
                DueAtUtc = utcNow.AddDays(-1),
                Source = "Sponsorship",
                SourceReference = "SPONSOR-PROSPORT-Q4",
                CreatedAt = utcNow.AddDays(-8),
            };
            context.CustomerInvoices.Add(invCity);

            context.CustomerInvoiceLines.Add(
                new CustomerInvoiceLine
                {
                    Id = Guid.NewGuid(),
                    TenantId = DevSeedConstants.CityTenantId,
                    InvoiceId = invCity.Id,
                    Description = "Pitch-side Sponsorship & Showcase Booth - Weekend Showcase",
                    LineType = InvoiceLineType.Charge,
                    Quantity = 1m,
                    UnitAmount = 800m,
                    TotalAmount = 800m,
                    SortOrder = 1,
                    CreatedAt = utcNow.AddDays(-8),
                }
            );

            var payCity = new RecordedPayment
            {
                Id = Guid.NewGuid(),
                TenantId = DevSeedConstants.CityTenantId,
                PaymentNumber = "PAY-CITY-2026-001",
                Status = PaymentStatus.Allocated,
                Method = PaymentMethod.BankTransfer,
                CurrencyCode = "EUR",
                Amount = 800m,
                AllocatedAmount = 800m,
                PayerContactId = DevSeedConstants.VendorProSportContactId,
                RecordedAtUtc = utcNow.AddDays(-7),
                RecordedByActorId = DevSeedConstants.CitySuperUserId,
                IdempotencyKey = "seed-pay-city-001",
                ExternalReference = "SEPA_DB_773190",
                Reason = "SEPA Corporate Wire Transfer",
                CreatedAt = utcNow.AddDays(-7),
            };
            context.RecordedPayments.Add(payCity);

            context.PaymentAllocations.Add(
                new PaymentAllocation
                {
                    Id = Guid.NewGuid(),
                    TenantId = DevSeedConstants.CityTenantId,
                    PaymentId = payCity.Id,
                    InvoiceId = invCity.Id,
                    Amount = 800m,
                    AllocatedAtUtc = utcNow.AddDays(-7),
                    IdempotencyKey = "seed-alloc-city-001",
                    CreatedAt = utcNow.AddDays(-7),
                }
            );

            context.PaymentReceipts.Add(
                new PaymentReceipt
                {
                    Id = Guid.NewGuid(),
                    TenantId = DevSeedConstants.CityTenantId,
                    RecordedPaymentId = payCity.Id,
                    ReceiptNumber = "REC-CITY-2026-001",
                    IdempotencyKey = "seed-rec-city-001",
                    IssuedAtUtc = utcNow.AddDays(-7),
                    IssuedByActorId = DevSeedConstants.CitySuperUserId,
                    AcknowledgementNotes = "SEPA payment verified by finance desk.",
                    CreatedAt = utcNow.AddDays(-7),
                }
            );

            context.PaymentRefunds.Add(
                new PaymentRefund
                {
                    Id = Guid.NewGuid(),
                    TenantId = DevSeedConstants.CityTenantId,
                    RecordedPaymentId = payCity.Id,
                    CustomerInvoiceId = invCity.Id,
                    CurrencyCode = "GBP",
                    Amount = 100m,
                    IdempotencyKey = "seed-ref-city-001",
                    Reason =
                        "Partial pitch booking credit note due to heavy waterlogging / rain reschedule.",
                    RefundedAtUtc = utcNow.AddDays(-6),
                    RefundedByActorId = DevSeedConstants.CitySuperUserId,
                    ExternalReference = "BARC_REF_99182",
                    CreatedAt = utcNow.AddDays(-6),
                }
            );
        }

        // ══════════════════════════════════════════════════════════════
        // 3. Desert Falcons Tennis & Padel (Tenant 3 - AED)
        // ══════════════════════════════════════════════════════════════
        if (!existingInvoices.Contains("INV-FALCON-2026-001"))
        {
            var invFalcon = new CustomerInvoice
            {
                Id = Guid.NewGuid(),
                TenantId = DevSeedConstants.FalconTenantId,
                InvoiceNumber = "INV-FALCON-2026-001",
                Status = InvoiceStatus.Paid,
                CustomerContactId = DevSeedConstants.CoachKarimContactId,
                PayerContactId = DevSeedConstants.CoachKarimContactId,
                CurrencyCode = "AED",
                SubtotalAmount = 650m,
                DiscountAmount = 0m,
                TaxAmount = 0m,
                TotalAmount = 650m,
                AdjustmentAmount = 0m,
                PaidAmount = 650m,
                IssuedAtUtc = utcNow.AddDays(-3),
                DueAtUtc = utcNow.AddDays(1),
                Source = "Booking",
                SourceReference = "PADEL-PRIME-01",
                CreatedAt = utcNow.AddDays(-3),
            };
            context.CustomerInvoices.Add(invFalcon);

            context.CustomerInvoiceLines.Add(
                new CustomerInvoiceLine
                {
                    Id = Guid.NewGuid(),
                    TenantId = DevSeedConstants.FalconTenantId,
                    InvoiceId = invFalcon.Id,
                    Description = "Padel Court 1 Prime-Time Slot (2 Hours) + Pro Rackets Rental",
                    LineType = InvoiceLineType.Charge,
                    Quantity = 1m,
                    UnitAmount = 650m,
                    TotalAmount = 650m,
                    SortOrder = 1,
                    CreatedAt = utcNow.AddDays(-3),
                }
            );

            var payFalcon = new RecordedPayment
            {
                Id = Guid.NewGuid(),
                TenantId = DevSeedConstants.FalconTenantId,
                PaymentNumber = "PAY-FALCON-2026-001",
                Status = PaymentStatus.Allocated,
                Method = PaymentMethod.Card,
                CurrencyCode = "AED",
                Amount = 650m,
                AllocatedAmount = 650m,
                PayerContactId = DevSeedConstants.CoachKarimContactId,
                RecordedAtUtc = utcNow.AddDays(-3),
                RecordedByActorId = DevSeedConstants.FalconSuperUserId,
                IdempotencyKey = "seed-pay-falcon-001",
                ExternalReference = "ENBD_POS_44219",
                Reason = "Clubhouse POS Tap & Pay",
                CreatedAt = utcNow.AddDays(-3),
            };
            context.RecordedPayments.Add(payFalcon);

            context.PaymentAllocations.Add(
                new PaymentAllocation
                {
                    Id = Guid.NewGuid(),
                    TenantId = DevSeedConstants.FalconTenantId,
                    PaymentId = payFalcon.Id,
                    InvoiceId = invFalcon.Id,
                    Amount = 650m,
                    AllocatedAtUtc = utcNow.AddDays(-3),
                    IdempotencyKey = "seed-alloc-falcon-001",
                    CreatedAt = utcNow.AddDays(-3),
                }
            );

            context.PaymentReceipts.Add(
                new PaymentReceipt
                {
                    Id = Guid.NewGuid(),
                    TenantId = DevSeedConstants.FalconTenantId,
                    RecordedPaymentId = payFalcon.Id,
                    ReceiptNumber = "REC-FALCON-2026-001",
                    IdempotencyKey = "seed-rec-falcon-001",
                    IssuedAtUtc = utcNow.AddDays(-3),
                    IssuedByActorId = DevSeedConstants.FalconSuperUserId,
                    AcknowledgementNotes =
                        "Paid in full via Apple Pay / Card at Clubhouse front desk.",
                    CreatedAt = utcNow.AddDays(-3),
                }
            );
        }

        // ══════════════════════════════════════════════════════════════
        // 4. Apex Aquatics Performance Center (Tenant 4 - USD)
        // ══════════════════════════════════════════════════════════════
        if (!existingInvoices.Contains("INV-APEX-2026-001"))
        {
            var invApex = new CustomerInvoice
            {
                Id = Guid.NewGuid(),
                TenantId = DevSeedConstants.ApexTenantId,
                InvoiceNumber = "INV-APEX-2026-001",
                Status = InvoiceStatus.Issued,
                CustomerContactId = DevSeedConstants.PhysioSarahContactId,
                PayerContactId = DevSeedConstants.PhysioSarahContactId,
                CurrencyCode = "USD",
                SubtotalAmount = 450m,
                DiscountAmount = 0m,
                TaxAmount = 0m,
                TotalAmount = 450m,
                AdjustmentAmount = 0m,
                PaidAmount = 0m,
                IssuedAtUtc = utcNow.AddDays(-1),
                DueAtUtc = utcNow.AddDays(7),
                Source = "FacilityBooking",
                SourceReference = "HYDRO-SARAH-01",
                CreatedAt = utcNow.AddDays(-1),
            };
            context.CustomerInvoices.Add(invApex);

            context.CustomerInvoiceLines.Add(
                new CustomerInvoiceLine
                {
                    Id = Guid.NewGuid(),
                    TenantId = DevSeedConstants.ApexTenantId,
                    InvoiceId = invApex.Id,
                    Description = "Hydrotherapy & Recovery Pool Exclusive Session (3 Hours)",
                    LineType = InvoiceLineType.Charge,
                    Quantity = 1m,
                    UnitAmount = 450m,
                    TotalAmount = 450m,
                    SortOrder = 1,
                    CreatedAt = utcNow.AddDays(-1),
                }
            );
        }

        // ══════════════════════════════════════════════════════════════
        // 5. Arab Contractors FC (نادي المقاولون العرب - EGP)
        // ══════════════════════════════════════════════════════════════
        if (!existingInvoices.Contains("INV-ACFC-2026-001"))
        {
            var invAcfc = new CustomerInvoice
            {
                Id = Guid.NewGuid(),
                TenantId = DevSeedConstants.ArabContractorsTenantId,
                InvoiceNumber = "INV-ACFC-2026-001",
                Status = InvoiceStatus.Paid,
                CustomerContactId = DevSeedConstants.AcfcCoachAhmedHassanContactId,
                PayerContactId = DevSeedConstants.AcfcCoachAhmedHassanContactId,
                CurrencyCode = "EGP",
                SubtotalAmount = 5700m,
                DiscountAmount = 0m,
                TaxAmount = 0m,
                TotalAmount = 5700m,
                AdjustmentAmount = 0m,
                PaidAmount = 5700m,
                IssuedAtUtc = utcNow.AddDays(-8),
                DueAtUtc = utcNow.AddDays(-1),
                Source = "VenueReservation",
                SourceReference = "RES-ACFC-1001",
                CreatedAt = utcNow.AddDays(-8),
            };
            context.CustomerInvoices.Add(invAcfc);

            context.CustomerInvoiceLines.Add(
                new CustomerInvoiceLine
                {
                    Id = Guid.NewGuid(),
                    TenantId = DevSeedConstants.ArabContractorsTenantId,
                    InvoiceId = invAcfc.Id,
                    Description = "Othman Ahmed Othman Stadium 11v11 Match Pitch Package (6 Hours)",
                    LineType = InvoiceLineType.Charge,
                    Quantity = 6m,
                    UnitAmount = 950m,
                    TotalAmount = 5700m,
                    SortOrder = 1,
                    CreatedAt = utcNow.AddDays(-8),
                }
            );

            var payAcfc = new RecordedPayment
            {
                Id = Guid.NewGuid(),
                TenantId = DevSeedConstants.ArabContractorsTenantId,
                PaymentNumber = "PAY-ACFC-2026-001",
                Status = PaymentStatus.Allocated,
                Method = PaymentMethod.Card,
                CurrencyCode = "EGP",
                Amount = 5700m,
                AllocatedAmount = 5700m,
                PayerContactId = DevSeedConstants.AcfcCoachAhmedHassanContactId,
                RecordedAtUtc = utcNow.AddDays(-7),
                RecordedByActorId = DevSeedConstants.ArabContractorsSuperUserId,
                IdempotencyKey = "seed-pay-acfc-001",
                ExternalReference = "TXN_ACFC_991204",
                Reason = "Arab Contractors Stadium Booking Settlement",
                CreatedAt = utcNow.AddDays(-7),
            };
            context.RecordedPayments.Add(payAcfc);

            context.PaymentAllocations.Add(
                new PaymentAllocation
                {
                    Id = Guid.NewGuid(),
                    TenantId = DevSeedConstants.ArabContractorsTenantId,
                    PaymentId = payAcfc.Id,
                    InvoiceId = invAcfc.Id,
                    Amount = 5700m,
                    AllocatedAtUtc = utcNow.AddDays(-7),
                    IdempotencyKey = "seed-alloc-acfc-001",
                    CreatedAt = utcNow.AddDays(-7),
                }
            );

            context.PaymentReceipts.Add(
                new PaymentReceipt
                {
                    Id = Guid.NewGuid(),
                    TenantId = DevSeedConstants.ArabContractorsTenantId,
                    RecordedPaymentId = payAcfc.Id,
                    ReceiptNumber = "REC-ACFC-2026-001",
                    IdempotencyKey = "seed-rec-acfc-001",
                    IssuedAtUtc = utcNow.AddDays(-7),
                    IssuedByActorId = DevSeedConstants.ArabContractorsSuperUserId,
                    AcknowledgementNotes = "Settled in full via corporate card.",
                    CreatedAt = utcNow.AddDays(-7),
                }
            );
        }

        await SeedExpandedTenantInvoicesAsync(context, existingInvoices, utcNow, logger, ct);

        await context.SaveChangesAsync(ct);
        await SeedScopedEnterpriseSettlementAsync(context, logger, utcNow, ct);
        logger.LogInformation("✅ Finance dev data seeded successfully.");
    }

    private static async Task SeedExpandedTenantInvoicesAsync(
        FinanceDbContext context,
        List<string> existingInvoices,
        DateTime utcNow,
        ILogger logger,
        CancellationToken ct
    )
    {
        var existingSet = existingInvoices.ToHashSet();

        var tenantConfigs = new[]
        {
            new
            {
                TenantId = DevSeedConstants.AhlyTenantId,
                Code = "AHLY",
                Currency = "EGP",
                Rate = 1500m,
                RecordedByActorId = DevSeedConstants.AhlySuperUserId,
            },
            new
            {
                TenantId = DevSeedConstants.CityTenantId,
                Code = "CITY",
                Currency = "GBP",
                Rate = 85m,
                RecordedByActorId = DevSeedConstants.CitySuperUserId,
            },
            new
            {
                TenantId = DevSeedConstants.FalconTenantId,
                Code = "FALCON",
                Currency = "AED",
                Rate = 350m,
                RecordedByActorId = DevSeedConstants.FalconSuperUserId,
            },
            new
            {
                TenantId = DevSeedConstants.ApexTenantId,
                Code = "APEX",
                Currency = "USD",
                Rate = 120m,
                RecordedByActorId = DevSeedConstants.ApexSuperUserId,
            },
            new
            {
                TenantId = DevSeedConstants.CommunityTenantId,
                Code = "COMM",
                Currency = "EGP",
                Rate = 600m,
                RecordedByActorId = DevSeedConstants.CommunitySuperUserId,
            },
            new
            {
                TenantId = DevSeedConstants.ArabContractorsTenantId,
                Code = "ACFC",
                Currency = "EGP",
                Rate = 950m,
                RecordedByActorId = DevSeedConstants.ArabContractorsSuperUserId,
            },
        };

        var descriptions = new[]
        {
            "Championship Match Pitch Exclusive 2h Slot",
            "Youth Academy Monthly Coaching Subscription",
            "Panoramic Padel Prime-Time Double Session",
            "Olympic Pool Lane Reservation & Coaching Fee",
            "Indoor Sports Arena Group Training",
            "Performance Physio & Rehabilitation Assessment",
            "Tournament Entry Fee & Team Registration",
            "Seasonal Kit & Gear Equipment Bundle",
        };

        var newInvoices = new List<CustomerInvoice>();
        var newLines = new List<CustomerInvoiceLine>();
        var newPayments = new List<RecordedPayment>();
        var newAllocations = new List<PaymentAllocation>();

        foreach (var tc in tenantConfigs)
        {
            for (int i = 1; i <= 20; i++)
            {
                var invNumber = $"INV-{tc.Code}-2026-{100 + i:D3}";
                if (existingSet.Contains(invNumber))
                    continue;

                Guid custId;
                Guid payerId;

                if (i <= 8)
                {
                    custId = DevSeedConstants.CreateDeterministicGuid(tc.TenantId, "person", i);
                    payerId = DevSeedConstants.CreateDeterministicGuid(
                        tc.TenantId,
                        "person",
                        i + 35
                    );
                }
                else if (i <= 15)
                {
                    int adultIdx = 71 + (i % 20);
                    custId = DevSeedConstants.CreateDeterministicGuid(
                        tc.TenantId,
                        "person",
                        adultIdx
                    );
                    payerId = custId;
                }
                else
                {
                    int orgIdx = 1 + (i % 20);
                    custId = DevSeedConstants.CreateDeterministicGuid(tc.TenantId, "org", orgIdx);
                    payerId = custId;
                }

                InvoiceStatus status;
                decimal subtotal = tc.Rate * (1 + (i % 4));
                decimal paidAmount = 0m;
                var monthStart = new DateTime(
                    utcNow.Year,
                    utcNow.Month,
                    1,
                    0,
                    0,
                    0,
                    DateTimeKind.Utc
                );
                var daysAgo = i <= 4 || i == 11 || i == 12 ? i % 3 : (i % 7) + 1;
                DateTime issuedAt = utcNow.AddDays(-daysAgo);
                if (issuedAt < monthStart && (i <= 4 || i == 11 || i == 15))
                    issuedAt = utcNow.AddMinutes(-i * 15);
                DateTime dueAt = issuedAt.AddDays(14);
                var recordedAt = issuedAt.AddHours(2) <= utcNow ? issuedAt.AddHours(2) : utcNow;

                var isAhly = tc.TenantId == DevSeedConstants.AhlyTenantId;
                var branchScope = isAhly
                    ? OperationalScopeLevel.Branch
                    : OperationalScopeLevel.Tenant;
                Guid? branchId = isAhly
                    ? (
                        i % 2 == 1
                            ? DevSeedConstants.AhlyMainBranchId
                            : DevSeedConstants.AhlyEastBranchId
                    )
                    : null;
                Guid? siteId = isAhly
                    ? (
                        i % 2 == 1
                            ? DevSeedConstants.AhlyMainSiteId
                            : DevSeedConstants.AhlyEastSiteId
                    )
                    : null;
                Guid? departmentId = isAhly
                    ? (
                        i % 2 == 1
                            ? DevSeedConstants.AhlyCoachingDeptId
                            : DevSeedConstants.AhlyFinanceDeptId
                    )
                    : null;

                if (i <= 10)
                {
                    status = InvoiceStatus.Paid;
                    paidAmount = subtotal;
                }
                else if (i <= 14)
                {
                    status = InvoiceStatus.PartiallyPaid;
                    paidAmount = Math.Round(subtotal * 0.5m, 2);
                }
                else if (i <= 18)
                {
                    status = InvoiceStatus.Issued;
                    paidAmount = 0m;
                }
                else
                {
                    status = InvoiceStatus.Draft;
                    paidAmount = 0m;
                }

                var inv = new CustomerInvoice
                {
                    Id = Guid.NewGuid(),
                    TenantId = tc.TenantId,
                    InvoiceNumber = invNumber,
                    Status = status,
                    CustomerContactId = custId,
                    PayerContactId = payerId,
                    CurrencyCode = tc.Currency,
                    SubtotalAmount = subtotal,
                    DiscountAmount = 0m,
                    TaxAmount = 0m,
                    TotalAmount = subtotal,
                    AdjustmentAmount = 0m,
                    PaidAmount = paidAmount,
                    IssuedAtUtc = issuedAt,
                    DueAtUtc = dueAt,
                    Source = "FacilityBooking",
                    SourceReference = $"RES-{tc.Code}-EXP-{i:D3}",
                    ScopeLevel = branchScope,
                    BranchId = branchId,
                    SiteId = siteId,
                    DepartmentId = departmentId,
                    CreatedAt = issuedAt,
                };

                newInvoices.Add(inv);
                existingSet.Add(invNumber);

                var lineDesc = descriptions[i % descriptions.Length];
                newLines.Add(
                    new CustomerInvoiceLine
                    {
                        Id = Guid.NewGuid(),
                        TenantId = tc.TenantId,
                        InvoiceId = inv.Id,
                        Description = lineDesc,
                        LineType = InvoiceLineType.Charge,
                        Quantity = 1m,
                        UnitAmount = subtotal,
                        TotalAmount = subtotal,
                        AllocatedAmount = paidAmount,
                        ScopeLevel = branchScope,
                        BranchId = branchId,
                        SiteId = siteId,
                        DepartmentId = departmentId,
                        SortOrder = 1,
                        CreatedAt = issuedAt,
                    }
                );

                if (paidAmount > 0)
                {
                    var pay = new RecordedPayment
                    {
                        Id = Guid.NewGuid(),
                        TenantId = tc.TenantId,
                        PaymentNumber = $"PAY-{tc.Code}-2026-{100 + i:D3}",
                        Status =
                            status == InvoiceStatus.Paid
                                ? PaymentStatus.Allocated
                                : PaymentStatus.PartiallyAllocated,
                        Method = (i % 2 == 0) ? PaymentMethod.Card : PaymentMethod.BankTransfer,
                        CurrencyCode = tc.Currency,
                        Amount = paidAmount,
                        AllocatedAmount = paidAmount,
                        PayerContactId = payerId,
                        ScopeLevel = branchScope,
                        BranchId = branchId,
                        SiteId = siteId,
                        DepartmentId = departmentId,
                        RecordedAtUtc = recordedAt,
                        RecordedByActorId = tc.RecordedByActorId,
                        IdempotencyKey = $"seed-pay-{tc.Code.ToLower()}-{100 + i}",
                        ExternalReference = $"TRX-{tc.Code}-{1000 + i}",
                        Reason = $"Settlement for invoice {invNumber}",
                        CreatedAt = recordedAt,
                    };
                    newPayments.Add(pay);

                    newAllocations.Add(
                        new PaymentAllocation
                        {
                            Id = Guid.NewGuid(),
                            TenantId = tc.TenantId,
                            PaymentId = pay.Id,
                            InvoiceId = inv.Id,
                            Amount = paidAmount,
                            AllocatedAtUtc = recordedAt,
                            IdempotencyKey = $"seed-alloc-{tc.Code.ToLower()}-{100 + i}",
                            CreatedAt = recordedAt,
                        }
                    );
                }
            }
        }

        if (newInvoices.Count > 0)
        {
            await context.CustomerInvoices.AddRangeAsync(newInvoices, ct);
            await context.CustomerInvoiceLines.AddRangeAsync(newLines, ct);
            await context.RecordedPayments.AddRangeAsync(newPayments, ct);
            await context.PaymentAllocations.AddRangeAsync(newAllocations, ct);
            await context.SaveChangesAsync(ct);
            logger.LogInformation(
                "Seeded {Count} expanded multi-tenant customer invoices, lines, and payment allocations ✅",
                newInvoices.Count
            );
        }
    }
}
