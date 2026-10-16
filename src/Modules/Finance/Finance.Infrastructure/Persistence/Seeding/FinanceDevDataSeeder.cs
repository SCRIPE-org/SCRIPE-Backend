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
public class FinanceDevDataSeeder : IModuleDevDataSeeder
{
    public string ModuleName => "Finance";
    public int Order => 70;

    public async Task SeedDevAsync(IServiceProvider serviceProvider, CancellationToken ct = default)
    {
        var logger = serviceProvider.GetRequiredService<ILoggerFactory>().CreateLogger("FinanceDevDataSeeder");
        using var scope = serviceProvider.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<FinanceDbContext>();

        logger.LogInformation("🌱 Seeding Finance development test data...");

        var utcNow = DateTime.UtcNow;

        var existingInvoices = await context.CustomerInvoices
            .IgnoreQueryFilters()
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
                CustomerPartyId = DevSeedConstants.AthleteOmarPartyId,
                PayerPartyId = DevSeedConstants.ParentFaroukPartyId,
                CurrencyCode = "EGP",
                SubtotalAmount = 4500m,
                DiscountAmount = 0m,
                TaxAmount = 0m,
                TotalAmount = 4500m,
                AdjustmentAmount = 0m,
                PaidAmount = 4500m,
                IssuedAtUtc = utcNow.AddDays(-10),
                DueAtUtc = utcNow.AddDays(-3),
                Source = "Registration",
                SourceReference = "TERM-Q4-2026",
                CreatedAt = utcNow.AddDays(-10)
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
                    SortOrder = 1,
                    CreatedAt = utcNow.AddDays(-10)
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
                    SortOrder = 2,
                    CreatedAt = utcNow.AddDays(-10)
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
                PayerPartyId = DevSeedConstants.ParentFaroukPartyId,
                RecordedAtUtc = utcNow.AddDays(-9),
                RecordedByActorId = DevSeedConstants.AhlySuperAdminId,
                IdempotencyKey = "seed-pay-ahly-001",
                ExternalReference = "TXN_CIB_8829104",
                Reason = "Online Academy Card Payment",
                CreatedAt = utcNow.AddDays(-9)
            };
            context.RecordedPayments.Add(pay1);

            context.PaymentAllocations.Add(new PaymentAllocation
            {
                Id = Guid.NewGuid(),
                TenantId = DevSeedConstants.AhlyTenantId,
                PaymentId = pay1.Id,
                InvoiceId = inv1.Id,
                Amount = 4500m,
                AllocatedAtUtc = utcNow.AddDays(-9),
                IdempotencyKey = "seed-alloc-ahly-001",
                CreatedAt = utcNow.AddDays(-9)
            });

            context.PaymentReceipts.Add(new PaymentReceipt
            {
                Id = Guid.NewGuid(),
                TenantId = DevSeedConstants.AhlyTenantId,
                RecordedPaymentId = pay1.Id,
                ReceiptNumber = "REC-AHLY-2026-001",
                IdempotencyKey = "seed-rec-ahly-001",
                IssuedAtUtc = utcNow.AddDays(-9),
                IssuedByActorId = DevSeedConstants.AhlySuperAdminId,
                AcknowledgementNotes = "Paid in full via Visa credit card.",
                CreatedAt = utcNow.AddDays(-9)
            });

            context.CustomerInvoiceAdjustments.Add(new CustomerInvoiceAdjustment
            {
                Id = Guid.NewGuid(),
                TenantId = DevSeedConstants.AhlyTenantId,
                CustomerInvoiceId = inv1.Id,
                PreviousPriceSnapshotId = Guid.Parse("11111111-0002-fina-0000-000000000001"),
                ReplacementPriceSnapshotId = Guid.Parse("11111111-0002-fina-0000-000000000002"),
                Amount = -250m,
                TransitionCode = "SIBLING_DISCOUNT_APPROVED",
                AdjustedAtUtc = utcNow.AddDays(-9),
                AdjustedByActorId = DevSeedConstants.AhlySuperAdminId,
                CreatedAt = utcNow.AddDays(-9)
            });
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
                CustomerPartyId = DevSeedConstants.AthleteOmarPartyId,
                PayerPartyId = DevSeedConstants.ParentFaroukPartyId,
                CurrencyCode = "EGP",
                SubtotalAmount = 1200m,
                DiscountAmount = 0m,
                TaxAmount = 0m,
                TotalAmount = 1200m,
                AdjustmentAmount = 0m,
                PaidAmount = 0m,
                IssuedAtUtc = utcNow.AddDays(-2),
                DueAtUtc = utcNow.AddDays(5),
                Source = "Clinic",
                SourceReference = "CLINIC-STRIKER-01",
                CreatedAt = utcNow.AddDays(-2)
            };
            context.CustomerInvoices.Add(inv2);

            context.CustomerInvoiceLines.Add(new CustomerInvoiceLine
            {
                Id = Guid.NewGuid(),
                TenantId = DevSeedConstants.AhlyTenantId,
                InvoiceId = inv2.Id,
                Description = "Advanced Striker Clinic with Coach Tarek (4 Sessions)",
                LineType = InvoiceLineType.Charge,
                Quantity = 1m,
                UnitAmount = 1200m,
                TotalAmount = 1200m,
                SortOrder = 1,
                CreatedAt = utcNow.AddDays(-2)
            });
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
                CustomerPartyId = DevSeedConstants.CoachTarekPartyId,
                PayerPartyId = DevSeedConstants.CoachTarekPartyId,
                CurrencyCode = "EGP",
                SubtotalAmount = 3000m,
                DiscountAmount = 500m,
                TaxAmount = 0m,
                TotalAmount = 2500m,
                AdjustmentAmount = 0m,
                PaidAmount = 1500m,
                IssuedAtUtc = utcNow.AddDays(-5),
                DueAtUtc = utcNow.AddDays(2),
                Source = "Rental",
                SourceReference = "RENT-PITCH-TAREK",
                CreatedAt = utcNow.AddDays(-5)
            };
            context.CustomerInvoices.Add(inv3);

            context.CustomerInvoiceLines.Add(new CustomerInvoiceLine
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
                SortOrder = 1,
                CreatedAt = utcNow.AddDays(-5)
            });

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
                PayerPartyId = DevSeedConstants.CoachTarekPartyId,
                RecordedAtUtc = utcNow.AddDays(-4),
                RecordedByActorId = DevSeedConstants.AhlySuperAdminId,
                IdempotencyKey = "seed-pay-ahly-002",
                ExternalReference = "WIRE_NBE_991204",
                Reason = "50% advance deposit for pitch rental",
                CreatedAt = utcNow.AddDays(-4)
            };
            context.RecordedPayments.Add(pay3);

            context.PaymentAllocations.Add(new PaymentAllocation
            {
                Id = Guid.NewGuid(),
                TenantId = DevSeedConstants.AhlyTenantId,
                PaymentId = pay3.Id,
                InvoiceId = inv3.Id,
                Amount = 1500m,
                AllocatedAtUtc = utcNow.AddDays(-4),
                IdempotencyKey = "seed-alloc-ahly-002",
                CreatedAt = utcNow.AddDays(-4)
            });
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
                CustomerPartyId = DevSeedConstants.VendorProSportPartyId,
                PayerPartyId = DevSeedConstants.VendorProSportPartyId,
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
                CreatedAt = utcNow.AddDays(-8)
            };
            context.CustomerInvoices.Add(invCity);

            context.CustomerInvoiceLines.Add(new CustomerInvoiceLine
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
                CreatedAt = utcNow.AddDays(-8)
            });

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
                PayerPartyId = DevSeedConstants.VendorProSportPartyId,
                RecordedAtUtc = utcNow.AddDays(-7),
                RecordedByActorId = DevSeedConstants.CitySuperAdminId,
                IdempotencyKey = "seed-pay-city-001",
                ExternalReference = "SEPA_DB_773190",
                Reason = "SEPA Corporate Wire Transfer",
                CreatedAt = utcNow.AddDays(-7)
            };
            context.RecordedPayments.Add(payCity);

            context.PaymentAllocations.Add(new PaymentAllocation
            {
                Id = Guid.NewGuid(),
                TenantId = DevSeedConstants.CityTenantId,
                PaymentId = payCity.Id,
                InvoiceId = invCity.Id,
                Amount = 800m,
                AllocatedAtUtc = utcNow.AddDays(-7),
                IdempotencyKey = "seed-alloc-city-001",
                CreatedAt = utcNow.AddDays(-7)
            });

            context.PaymentReceipts.Add(new PaymentReceipt
            {
                Id = Guid.NewGuid(),
                TenantId = DevSeedConstants.CityTenantId,
                RecordedPaymentId = payCity.Id,
                ReceiptNumber = "REC-CITY-2026-001",
                IdempotencyKey = "seed-rec-city-001",
                IssuedAtUtc = utcNow.AddDays(-7),
                IssuedByActorId = DevSeedConstants.CitySuperAdminId,
                AcknowledgementNotes = "SEPA payment verified by finance desk.",
                CreatedAt = utcNow.AddDays(-7)
            });

            context.PaymentRefunds.Add(new PaymentRefund
            {
                Id = Guid.NewGuid(),
                TenantId = DevSeedConstants.CityTenantId,
                RecordedPaymentId = payCity.Id,
                CustomerInvoiceId = invCity.Id,
                CurrencyCode = "GBP",
                Amount = 100m,
                IdempotencyKey = "seed-ref-city-001",
                Reason = "Partial pitch booking credit note due to heavy waterlogging / rain reschedule.",
                RefundedAtUtc = utcNow.AddDays(-6),
                RefundedByActorId = DevSeedConstants.CitySuperAdminId,
                ExternalReference = "BARC_REF_99182",
                CreatedAt = utcNow.AddDays(-6)
            });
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
                CustomerPartyId = DevSeedConstants.CoachKarimPartyId,
                PayerPartyId = DevSeedConstants.CoachKarimPartyId,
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
                CreatedAt = utcNow.AddDays(-3)
            };
            context.CustomerInvoices.Add(invFalcon);

            context.CustomerInvoiceLines.Add(new CustomerInvoiceLine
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
                CreatedAt = utcNow.AddDays(-3)
            });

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
                PayerPartyId = DevSeedConstants.CoachKarimPartyId,
                RecordedAtUtc = utcNow.AddDays(-3),
                RecordedByActorId = DevSeedConstants.FalconSuperAdminId,
                IdempotencyKey = "seed-pay-falcon-001",
                ExternalReference = "ENBD_POS_44219",
                Reason = "Clubhouse POS Tap & Pay",
                CreatedAt = utcNow.AddDays(-3)
            };
            context.RecordedPayments.Add(payFalcon);

            context.PaymentAllocations.Add(new PaymentAllocation
            {
                Id = Guid.NewGuid(),
                TenantId = DevSeedConstants.FalconTenantId,
                PaymentId = payFalcon.Id,
                InvoiceId = invFalcon.Id,
                Amount = 650m,
                AllocatedAtUtc = utcNow.AddDays(-3),
                IdempotencyKey = "seed-alloc-falcon-001",
                CreatedAt = utcNow.AddDays(-3)
            });

            context.PaymentReceipts.Add(new PaymentReceipt
            {
                Id = Guid.NewGuid(),
                TenantId = DevSeedConstants.FalconTenantId,
                RecordedPaymentId = payFalcon.Id,
                ReceiptNumber = "REC-FALCON-2026-001",
                IdempotencyKey = "seed-rec-falcon-001",
                IssuedAtUtc = utcNow.AddDays(-3),
                IssuedByActorId = DevSeedConstants.FalconSuperAdminId,
                AcknowledgementNotes = "Paid in full via Apple Pay / Card at Clubhouse front desk.",
                CreatedAt = utcNow.AddDays(-3)
            });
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
                CustomerPartyId = DevSeedConstants.PhysioSarahPartyId,
                PayerPartyId = DevSeedConstants.PhysioSarahPartyId,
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
                CreatedAt = utcNow.AddDays(-1)
            };
            context.CustomerInvoices.Add(invApex);

            context.CustomerInvoiceLines.Add(new CustomerInvoiceLine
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
                CreatedAt = utcNow.AddDays(-1)
            });
        }

        await context.SaveChangesAsync(ct);
        logger.LogInformation("✅ Finance dev data seeded successfully.");
    }
}
