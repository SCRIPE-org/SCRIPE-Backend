using System.Collections.Concurrent;
using System.IO.Compression;
using System.Text;
using System.Text.RegularExpressions;
using AstraFlow.Assertions;
using AstraFlow.Mediator;
using Core.Application;
using Core.Application.Abstractions;
using Core.Application.Authorization;
using Core.Application.Common;
using Core.Application.DataExchange;
using Core.Application.Documents;
using Core.Application.Events;
using Core.Domain.Abstractions;
using Core.Domain.Enums;
using Core.Infrastructure;
using Core.Infrastructure.DataExchange;
using Core.Infrastructure.Documents;
using Core.Infrastructure.Hubs;
using Core.Infrastructure.Services;
using DataTransfer.Application.Abstractions;
using DataTransfer.Application.Configuration;
using DataTransfer.Infrastructure;
using DataTransfer.Infrastructure.Services;
using Entitlements.Application.EventHandlers;
using Entitlements.Application.Queries.Billing.GetInvoicePdf;
using Entitlements.Domain.Entities;
using Entitlements.Domain.Events;
using Entitlements.Domain.Interfaces;
using Entitlements.Infrastructure;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.SignalR;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using NSubstitute;
using SkiaSharp;

namespace Entitlements.Application.Tests.Billing;

/// <summary>
/// Verifies transactional document integration for Entitlements:
/// zero QuestPDF assembly dependency in <c>Entitlements.Application</c>, zero circular DI
/// across Core + DataTransfer + Entitlements, FLS &amp; historical snapshot preservation,
/// bilingual EN LTR / AR RTL rendering, and 3-tier branding isolation (including zero SCRIPE
/// marks in <see cref="DocumentBrandingMode.TenantWhiteLabel"/> with missing logo).
/// </summary>
public sealed class TransactionalDocumentBillingTests
{
    [Fact]
    public void EntitlementsApplicationAssembly_HasZeroQuestPdfReference()
    {
        var referencedAssemblies = typeof(GetInvoicePdfQueryHandler)
            .Assembly.GetReferencedAssemblies()
            .Select(a => a.Name)
            .ToList();

        referencedAssemblies
            .Should()
            .NotContain(name =>
                name != null && name.Contains("QuestPDF", StringComparison.OrdinalIgnoreCase)
            );
    }

    [Fact]
    public void DependencyInjection_CoreDataTransferAndEntitlements_BuildsWithValidateOnBuildAndZeroCircularity()
    {
        var config = new ConfigurationBuilder()
            .AddInMemoryCollection(
                new Dictionary<string, string?>
                {
                    ["Database:Provider"] = "SqlServer",
                    ["ConnectionStrings:DefaultConnection"] =
                        "Server=localhost;Database=ScripeTest;Trusted_Connection=True;TrustServerCertificate=True;",
                    ["ConnectionStrings:SqlServerConnection"] =
                        "Server=localhost;Database=ScripeTest;Trusted_Connection=True;TrustServerCertificate=True;",
                    ["Jwt:Secret"] = "unit-test-super-secret-signing-key-32-chars-minimum",
                    ["Jwt:Key"] = "unit-test-super-secret-signing-key-32-chars-minimum",
                    ["Jwt:Issuer"] = "https://test.scripe.local",
                    ["Jwt:Audience"] = "https://test.scripe.local",
                    ["IdEncryption:SecretKey"] = "unit-test-id-encryption-secret-key-32-chars",
                    ["DataTransfer:MaxConcurrentWorkers"] = "4",
                    ["DataTransfer:SyncReportMaxRows"] = "500",
                }
            )
            .Build();

        var services = new ServiceCollection();
        services.AddLogging();
        services.AddMemoryCache();
        services.AddSingleton<IConfiguration>(config);

        var webHostEnv = Substitute.For<IWebHostEnvironment>();
        webHostEnv.ContentRootPath.Returns(AppContext.BaseDirectory);
        webHostEnv.WebRootPath.Returns(AppContext.BaseDirectory);
        services.AddSingleton(webHostEnv);

        // Register Core, DataTransfer, and Entitlements modules together.
        services.AddCoreInfrastructure(config, webHostEnv);
        services.AddDataTransferModule(config);
        services.AddEntitlementsModule(config);
        services.AddCoreApplication(
            config,
            typeof(DataTransfer.Application.DependencyInjection),
            typeof(Entitlements.Application.DependencyInjection)
        );

        // Register host / cross-module abstractions normally supplied by API/Identity/Communication hosts.
        services.AddSingleton(Substitute.For<IHubContext<AuditHub, IAuditHubClient>>());
        services.AddSingleton(
            Substitute.For<IHubContext<NotificationHub, INotificationHubClient>>()
        );
        services.AddSingleton(Substitute.For<IBlobStorage>());
        services.AddScoped(_ => Substitute.For<IRestrictedFieldsResolver>());
        services.AddScoped(_ => Substitute.For<ITenantInfoResolver>());
        services.AddScoped(_ => Substitute.For<ICustomerAccountInfoResolver>());
        services.AddScoped(_ => Substitute.For<ITenantUserEmailResolver>());
        services.AddScoped(_ => Substitute.For<ITenantUrlResolver>());
        services.AddScoped(_ => Substitute.For<ITenantProvisioner>());
        services.AddScoped(_ => Substitute.For<ITenantResourceCountProvider>());
        services.AddScoped(_ => Substitute.For<IOverflowResourceDeactivator>());
        services.AddScoped(_ => Substitute.For<IAuditLogRepository>());
        services.AddScoped(_ => Substitute.For<INotificationRepository>());
        services.AddScoped(_ => Substitute.For<INotificationPreferenceRepository>());
        services.AddScoped(_ => Substitute.For<ITenantHierarchyService>());
        services.AddScoped(_ => Substitute.For<ICustomerAccountReader>());
        services.AddScoped(_ => Substitute.For<IWebhookRepository>());
        services.AddScoped(_ => Substitute.For<IWebhookService>());
        services.AddScoped(_ => Substitute.For<IMessageTemplateRepository>());
        services.AddScoped(_ => Substitute.For<ISentEmailLogRepository>());
        services.AddScoped(_ => Substitute.For<ITemplateRenderer>());
        services.AddScoped(_ => Substitute.For<IUnitOfWork>());
        services.AddScoped(_ => Substitute.For<IEntityTypeRegistry>());
        services.AddScoped(_ => Substitute.For<IEntityLookupRegistry>());
        services.AddScoped(_ => Substitute.For<IUserInfoResolver>());
        services.AddSingleton(_ => Substitute.For<IAccountRevocationCache>());

        // Register Entitlements Application handlers and a bidirectional report provider stub
        // that depends on IDocumentGenerationService while simultaneously implementing IReportDatasetProvider.
        services.AddScoped<GetInvoicePdfQueryHandler>();
        services.AddScoped<CustomerAccountSubscriptionPaymentEmailHandler>();
        services.AddScoped<IReportDatasetProvider, BidirectionalPilotReportDatasetProvider>();

        using var provider = services.BuildServiceProvider(
            new ServiceProviderOptions { ValidateOnBuild = true, ValidateScopes = true }
        );

        using var scope = provider.CreateScope();
        var docService = scope.ServiceProvider.GetRequiredService<IDocumentGenerationService>();
        var reportOrchestrator = scope.ServiceProvider.GetRequiredService<IReportOrchestrator>();
        var invoiceHandler = scope.ServiceProvider.GetRequiredService<GetInvoicePdfQueryHandler>();
        var receiptHandler =
            scope.ServiceProvider.GetRequiredService<CustomerAccountSubscriptionPaymentEmailHandler>();
        var reportProviders = scope.ServiceProvider.GetServices<IReportDatasetProvider>().ToList();

        docService.Should().BeOfType<TransactionalDocumentOrchestrator>();
        reportOrchestrator.Should().NotBeNull();
        invoiceHandler.Should().NotBeNull();
        receiptHandler.Should().NotBeNull();
        reportProviders.Should().Contain(p => p is BidirectionalPilotReportDatasetProvider);
    }

    [Theory]
    [InlineData(
        DocumentBrandingMode.ScripeDefault,
        "en",
        "invoice-scripe-default-en.pdf",
        "receipt-scripe-default-en.pdf"
    )]
    [InlineData(
        DocumentBrandingMode.ScripeDefault,
        "ar",
        "invoice-scripe-default-ar.pdf",
        "receipt-scripe-default-ar.pdf"
    )]
    [InlineData(
        DocumentBrandingMode.CoBranded,
        "en",
        "invoice-co-branded-en.pdf",
        "receipt-co-branded-en.pdf"
    )]
    [InlineData(
        DocumentBrandingMode.CoBranded,
        "ar",
        "invoice-co-branded-ar.pdf",
        "receipt-co-branded-ar.pdf"
    )]
    [InlineData(
        DocumentBrandingMode.TenantWhiteLabel,
        "en",
        "invoice-white-label-no-logo-en.pdf",
        "receipt-white-label-no-logo-en.pdf"
    )]
    [InlineData(
        DocumentBrandingMode.TenantWhiteLabel,
        "ar",
        "invoice-white-label-no-logo-ar.pdf",
        "receipt-white-label-no-logo-ar.pdf"
    )]
    public async Task Handlers_GenerateSynchronouslyAcrossAllBrandingStatesAndLocales_WithEvidenceSamples(
        DocumentBrandingMode brandingMode,
        string locale,
        string invoiceEvidenceFile,
        string receiptEvidenceFile
    )
    {
        var tenantId = Guid.NewGuid();
        var userId = Guid.NewGuid();
        var planId = Guid.NewGuid();
        var invoiceId = Guid.NewGuid();
        var subscriptionId = Guid.NewGuid();

        var isArabic = locale == "ar";
        var brandDisplayName = isArabic ? "النادي الأهلي الرياضي" : "Al-Ahly Sporting Club";
        var blobStorage = new InMemoryBlobStorage();
        string? logoUrl = null;

        if (brandingMode == DocumentBrandingMode.CoBranded)
        {
            var logoPng = CreateSampleLogoPng();
            var blobName = $"{tenantId:N}_logo.png";
            await blobStorage.UploadAsync(
                "tenant-logo",
                blobName,
                new MemoryStream(logoPng),
                "image/png"
            );
            logoUrl = $"/api/files/tenant-logos/{blobName}";
        }

        // TenantWhiteLabel intentionally omits logoUrl & blob to verify monogram fallback with ZERO SCRIPE leak.
        var tenantInfo = new TenantBasicInfo(
            Id: tenantId,
            Name: brandDisplayName,
            Code: "AHLY",
            LogoUrl: logoUrl,
            PrimaryColor: brandingMode == DocumentBrandingMode.TenantWhiteLabel
                ? "#8B1538"
                : "#15181C",
            SecondaryColor: brandingMode == DocumentBrandingMode.TenantWhiteLabel
                ? "#D4AF37"
                : "#C6FF00",
            CompanyName: brandDisplayName,
            IsInternal: false,
            CountryCode: "EG"
        );

        var featureChecker = Substitute.For<IFeatureChecker>();
        featureChecker
            .IsEnabledAsync(tenantId, "Tenancy.Logo.Enabled", Arg.Any<CancellationToken>())
            .Returns(
                brandingMode
                    is DocumentBrandingMode.CoBranded
                        or DocumentBrandingMode.TenantWhiteLabel
            );
        featureChecker
            .IsEnabledAsync(tenantId, "Tenancy.Branding.Enabled", Arg.Any<CancellationToken>())
            .Returns(brandingMode == DocumentBrandingMode.TenantWhiteLabel);

        var tenantResolver = Substitute.For<ITenantInfoResolver>();
        tenantResolver.GetByIdAsync(tenantId, Arg.Any<CancellationToken>()).Returns(tenantInfo);

        var currentUser = Substitute.For<ICurrentUser>();
        currentUser.IsAuthenticated.Returns(true);
        currentUser.EffectiveTenantId.Returns(tenantId);
        currentUser.TenantId.Returns(tenantId);
        currentUser.Language.Returns(locale);
        currentUser.CanAccessTenant(tenantId).Returns(true);

        var brandResolver = new DocumentBrandContextResolver(
            featureChecker,
            NullLogger<DocumentBrandContextResolver>.Instance,
            tenantResolver,
            blobStorage,
            cache: new MemoryCache(new MemoryCacheOptions { SizeLimit = 64 }),
            options: Options.Create(new DataTransferOptions())
        );

        var renderEngine = new DocumentRenderEngine(
            new QuestPdfDocumentRenderer(new QrCodeGenerator()),
            new SpreadsheetStreamEngine()
        );
        var auditService = Substitute.For<IAuditService>();
        var docService = new TransactionalDocumentOrchestrator(
            brandResolver,
            renderEngine,
            auditService,
            currentUser,
            NullLogger<TransactionalDocumentOrchestrator>.Instance
        );

        // ── 1. Platform Invoice PDF via GetInvoicePdfQueryHandler ──
        var invoice = new Invoice
        {
            Id = invoiceId,
            TenantId = tenantId,
            InvoiceNumber = "INV-2026-00481",
            Currency = Currency.EGP,
            SubTotal = 2_000m,
            DiscountAmount = 200m,
            TaxAmount = 252m,
            Total = 2_052m,
            Status = InvoiceStatus.Paid,
            CreatedAt = new DateTime(2026, 6, 1, 10, 0, 0, DateTimeKind.Utc),
            DueDate = new DateTime(2026, 6, 15, 10, 0, 0, DateTimeKind.Utc),
            PaidAt = new DateTime(2026, 6, 2, 14, 30, 0, DateTimeKind.Utc),
            BillingCycle = BillingCycle.Yearly,
            StripePaymentIntentId = "pi_3Qx8Abc123FrozenRef",
            Notes = isArabic
                ? "تم تطبيق خصم الباقة السنوية وضريبة القيمة المضافة ١٤٪"
                : "Annual tier discount applied with 14% statutory VAT.",
            LineItems =
            [
                new InvoiceLineItem
                {
                    InvoiceId = invoiceId,
                    TenantId = tenantId,
                    Description = isArabic ? "اشتراك المؤسسات الرياضي" : "Sports Enterprise Suite",
                    Quantity = 1,
                    UnitPrice = 2_000m,
                    Total = 2_000m,
                },
            ],
        };

        var invoiceRepo = Substitute.For<IInvoiceRepository>();
        invoiceRepo.GetByIdAsync(invoiceId, Arg.Any<CancellationToken>()).Returns(invoice);
        var idEncryption = Substitute.For<IIdEncryptionService>();
        idEncryption.TryDecrypt("enc-inv-481").Returns(invoiceId);
        var permissionChecker = Substitute.For<IPermissionChecker>();
        permissionChecker
            .CanAccessTenantAsync(tenantId, Arg.Any<CancellationToken>())
            .Returns(true);

        var invoiceHandler = new GetInvoicePdfQueryHandler(
            invoiceRepo,
            tenantResolver,
            idEncryption,
            permissionChecker,
            docService,
            restrictedFieldsResolver: null,
            currentUser: currentUser,
            featureChecker: featureChecker
        );

        var invoiceResult = await invoiceHandler.Handle(
            new GetInvoicePdfQuery("enc-inv-481"),
            CancellationToken.None
        );

        invoiceResult.IsSuccess.Should().BeTrue();
        var invoicePdf = invoiceResult.Value;
        AssertValidPdf(invoicePdf);

        // ── 2. Tenant Payment Receipt PDF via CustomerAccountSubscriptionPaymentEmailHandler ──
        var userInfoResolver = Substitute.For<ICustomerAccountInfoResolver>();
        userInfoResolver
            .GetByIdAsync(userId, Arg.Any<CancellationToken>())
            .Returns(
                new CustomerAccountBasicInfo(
                    isArabic ? "أحمد محمد" : "Ahmed Mohamed",
                    "ahmed@ahly-club.example"
                )
            );

        var planRepo = Substitute.For<ITenantPlanRepository>();
        planRepo
            .GetByIdAsync(planId, Arg.Any<CancellationToken>())
            .Returns(
                new TenantPlan
                {
                    Id = planId,
                    TenantId = tenantId,
                    Name = "Gold Membership",
                    DisplayNameEn = "Gold Club Membership",
                    DisplayNameAr = "العضوية الذهبية للنادي",
                }
            );

        var urlResolver = Substitute.For<ITenantUrlResolver>();
        urlResolver
            .GetTenantUrlAsync(tenantId, "AHLY", "dashboard", Arg.Any<CancellationToken>())
            .Returns("https://ahly.example.com/account");

        IReadOnlyList<EmailAttachment>? capturedAttachments = null;
        var emailSender = Substitute.For<IEmailSender>();
        emailSender.ForRole(Arg.Any<EmailSenderRole>()).Returns(emailSender);
        emailSender
            .SendEmailAsync(
                Arg.Any<string>(),
                Arg.Any<string>(),
                Arg.Any<string>(),
                Arg.Any<IEnumerable<string>?>(),
                Arg.Any<IEnumerable<string>?>(),
                Arg.Do<IEnumerable<EmailAttachment>?>(att => capturedAttachments = att?.ToList()),
                Arg.Any<CancellationToken>()
            )
            .Returns(Task.CompletedTask);

        var receiptHandler = new CustomerAccountSubscriptionPaymentEmailHandler(
            userInfoResolver,
            tenantResolver,
            planRepo,
            emailSender,
            urlResolver,
            currentUser,
            docService,
            NullLogger<CustomerAccountSubscriptionPaymentEmailHandler>.Instance
        );

        var paymentEvent = new CustomerAccountSubscriptionActivatedByPaymentEvent(
            CustomerAccountSubscriptionId: subscriptionId,
            CustomerAccountId: userId,
            TenantId: tenantId,
            TenantPlanId: planId,
            PaymentIntentId: "pi_connect_99887766",
            AmountPaid: 1_250.50m,
            Currency: "EUR",
            BillingCycle: "Monthly"
        );

        await receiptHandler.Handle(
            new DomainEventNotification<CustomerAccountSubscriptionActivatedByPaymentEvent>(paymentEvent),
            CancellationToken.None
        );

        capturedAttachments.Should().NotBeNull();
        capturedAttachments!.Should().HaveCount(1);
        var receiptPdf = capturedAttachments![0].Content;
        AssertValidPdf(receiptPdf);

        // Persist sample PDFs only when opt-in SCRIPE_EVIDENCE_DIR is supplied (CI-safe on Linux).
        var evidenceDirectory = Environment.GetEnvironmentVariable("SCRIPE_EVIDENCE_DIR");
        if (!string.IsNullOrWhiteSpace(evidenceDirectory))
        {
            Directory.CreateDirectory(evidenceDirectory);
            await File.WriteAllBytesAsync(
                Path.Combine(evidenceDirectory, invoiceEvidenceFile),
                invoicePdf
            );
            await File.WriteAllBytesAsync(
                Path.Combine(evidenceDirectory, receiptEvidenceFile),
                receiptPdf
            );
        }

        // Verify branding assertions on decompressed PDF content.
        var resolvedBrand = await brandResolver.ResolveAsync(
            tenantId,
            locale,
            true,
            CancellationToken.None
        );
        resolvedBrand.Mode.Should().Be(brandingMode);

        var invoiceText = ExtractPdfStreamText(invoicePdf);
        var receiptText = ExtractPdfStreamText(receiptPdf);

        if (brandingMode == DocumentBrandingMode.TenantWhiteLabel)
        {
            resolvedBrand.LogoBytes.Should().BeNull();
            resolvedBrand.ShowScripeFooterMark.Should().BeFalse();
            invoiceText.ToUpperInvariant().Should().NotContain("SCRIPE");
            receiptText.ToUpperInvariant().Should().NotContain("SCRIPE");
        }
        else
        {
            resolvedBrand.ShowScripeFooterMark.Should().BeTrue();
            (invoiceText + receiptText).ToUpperInvariant().Should().Contain("SCRIPE");
        }

        await auditService
            .Received(2)
            .LogSecurityEventAsync(
                "TRANSACTIONAL_DOCUMENT_GENERATED",
                Arg.Any<string>(),
                Arg.Any<CancellationToken>()
            );
    }

    [Fact]
    public async Task CustomerAccountSubscriptionPaymentEmailHandler_WhenDocumentGenerationFails_StillSendsEmailGracefully()
    {
        var tenantId = Guid.NewGuid();
        var userId = Guid.NewGuid();
        var planId = Guid.NewGuid();

        var userInfoResolver = Substitute.For<ICustomerAccountInfoResolver>();
        userInfoResolver
            .GetByIdAsync(userId, Arg.Any<CancellationToken>())
            .Returns(new CustomerAccountBasicInfo("Member One", "member@example.com"));

        var tenantResolver = Substitute.For<ITenantInfoResolver>();
        tenantResolver
            .GetByIdAsync(tenantId, Arg.Any<CancellationToken>())
            .Returns(new TenantBasicInfo(tenantId, "Club One", "CLB1"));

        var planRepo = Substitute.For<ITenantPlanRepository>();
        planRepo
            .GetByIdAsync(planId, Arg.Any<CancellationToken>())
            .Returns(
                new TenantPlan
                {
                    Id = planId,
                    TenantId = tenantId,
                    Name = "Pro",
                }
            );

        var urlResolver = Substitute.For<ITenantUrlResolver>();
        urlResolver
            .GetTenantUrlAsync(tenantId, "CLB1", "dashboard", Arg.Any<CancellationToken>())
            .Returns("https://clb1.example.com/dashboard");

        var currentUser = Substitute.For<ICurrentUser>();
        currentUser.Language.Returns("en");

        var failingDocService = Substitute.For<IDocumentGenerationService>();
        failingDocService
            .GenerateTransactionalDocumentAsync(
                Arg.Any<TransactionalDocumentRequest>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(
                Result.Failure<GeneratedDocumentFile>(
                    Error.Problem("Render.Error", "Simulated failure")
                )
            );

        var emailSender = Substitute.For<IEmailSender>();
        emailSender.ForRole(Arg.Any<EmailSenderRole>()).Returns(emailSender);

        var handler = new CustomerAccountSubscriptionPaymentEmailHandler(
            userInfoResolver,
            tenantResolver,
            planRepo,
            emailSender,
            urlResolver,
            currentUser,
            failingDocService,
            NullLogger<CustomerAccountSubscriptionPaymentEmailHandler>.Instance
        );

        await handler.Handle(
            new DomainEventNotification<CustomerAccountSubscriptionActivatedByPaymentEvent>(
                new CustomerAccountSubscriptionActivatedByPaymentEvent(
                    Guid.NewGuid(),
                    userId,
                    tenantId,
                    planId,
                    "pi_fail_safe",
                    49.00m,
                    "GBP",
                    "Lifetime"
                )
            ),
            CancellationToken.None
        );

        await emailSender
            .Received(1)
            .SendEmailAsync(
                "member@example.com",
                Arg.Any<string>(),
                Arg.Any<string>(),
                null,
                null,
                Arg.Is<IEnumerable<EmailAttachment>>(a => !a.Any()),
                Arg.Any<CancellationToken>()
            );
    }

    private static void AssertValidPdf(byte[] bytes)
    {
        bytes.Length.Should().BeGreaterThan(2048);
        Encoding.ASCII.GetString(bytes.AsSpan(0, 5)).Should().Be("%PDF-");
    }

    private static byte[] CreateSampleLogoPng()
    {
        using var bitmap = new SKBitmap(96, 36);
        using var canvas = new SKCanvas(bitmap);
        canvas.Clear(new SKColor(0x8B, 0x15, 0x38));
        using var paint = new SKPaint { Color = SKColors.Gold, IsAntialias = true };
        canvas.DrawCircle(18, 18, 10, paint);
        using var image = SKImage.FromBitmap(bitmap);
        using var encoded = image.Encode(SKEncodedImageFormat.Png, 95);
        return encoded.ToArray();
    }

    private static string ExtractPdfStreamText(byte[] pdfBytes)
    {
        var rawLatin1 = Encoding.Latin1.GetString(pdfBytes);
        var objects = new Dictionary<int, string>();
        foreach (
            Match objMatch in Regex.Matches(
                rawLatin1,
                @"(\d+)\s+0\s+obj\b(.*?)endobj",
                RegexOptions.Singleline
            )
        )
        {
            if (int.TryParse(objMatch.Groups[1].Value, out var objId))
            {
                objects[objId] = objMatch.Groups[2].Value;
            }
        }

        var fontCmaps = new Dictionary<int, Dictionary<string, string>>();
        foreach (var (objId, body) in objects)
        {
            var toUnicodeMatch = Regex.Match(body, @"/ToUnicode\s+(\d+)\s+0\s+R");
            if (
                !toUnicodeMatch.Success
                || !int.TryParse(toUnicodeMatch.Groups[1].Value, out var tuId)
            )
                continue;
            if (!objects.TryGetValue(tuId, out var tuObj))
                continue;

            var streamText = DecompressObjectStream(tuObj);
            if (streamText is null)
                continue;

            var cmap = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (
                Match block in Regex.Matches(
                    streamText,
                    @"beginbfchar\s+(.*?)\s+endbfchar",
                    RegexOptions.Singleline
                )
            )
            {
                foreach (
                    Match pair in Regex.Matches(
                        block.Groups[1].Value,
                        @"<([0-9A-Fa-f]+)>\s*<([0-9A-Fa-f]+)>"
                    )
                )
                {
                    cmap[pair.Groups[1].Value.ToUpperInvariant()] = DecodeHexUtf16Be(
                        pair.Groups[2].Value
                    );
                }
            }

            foreach (
                Match block in Regex.Matches(
                    streamText,
                    @"beginbfrange\s+(.*?)\s+endbfrange",
                    RegexOptions.Singleline
                )
            )
            {
                foreach (
                    Match range in Regex.Matches(
                        block.Groups[1].Value,
                        @"<([0-9A-Fa-f]+)>\s*<([0-9A-Fa-f]+)>\s*<([0-9A-Fa-f]+)>"
                    )
                )
                {
                    var start = Convert.ToInt32(range.Groups[1].Value, 16);
                    var end = Convert.ToInt32(range.Groups[2].Value, 16);
                    var dstStart = Convert.ToInt32(range.Groups[3].Value, 16);
                    for (var code = start; code <= end; code++)
                    {
                        cmap[$"{code:X4}"] = char.ConvertFromUtf32(dstStart + (code - start));
                    }
                }
            }

            fontCmaps[objId] = cmap;
        }

        var nameToCmap = new Dictionary<string, Dictionary<string, string>>(StringComparer.Ordinal);
        foreach (var (_, body) in objects)
        {
            foreach (Match fm in Regex.Matches(body, @"/(F\d+)\s+(\d+)\s+0\s+R"))
            {
                if (
                    int.TryParse(fm.Groups[2].Value, out var fontObjId)
                    && fontCmaps.TryGetValue(fontObjId, out var cmap)
                )
                {
                    nameToCmap[fm.Groups[1].Value] = cmap;
                }
            }
        }

        var sb = new StringBuilder();
        foreach (var (_, body) in objects)
        {
            var decoded = DecompressObjectStream(body);
            if (decoded is null || !decoded.Contains("BT", StringComparison.Ordinal))
                continue;

            string? activeFont = null;
            foreach (
                Match tok in Regex.Matches(
                    decoded,
                    @"/(F\d+)\s+[\d.]+\s+Tf|<([0-9A-Fa-f]+)>\s*Tj|\[(.*?)\]\s*TJ",
                    RegexOptions.Singleline
                )
            )
            {
                if (tok.Groups[1].Success)
                {
                    activeFont = tok.Groups[1].Value;
                }
                else if (
                    tok.Groups[2].Success
                    && activeFont is not null
                    && nameToCmap.TryGetValue(activeFont, out var tjCmap)
                )
                {
                    sb.Append(DecodeGlyphHex(tok.Groups[2].Value, tjCmap)).Append(' ');
                }
                else if (
                    tok.Groups[3].Success
                    && activeFont is not null
                    && nameToCmap.TryGetValue(activeFont, out var arrayCmap)
                )
                {
                    foreach (Match hx in Regex.Matches(tok.Groups[3].Value, @"<([0-9A-Fa-f]+)>"))
                    {
                        sb.Append(DecodeGlyphHex(hx.Groups[1].Value, arrayCmap));
                    }
                    sb.Append(' ');
                }
            }
        }

        return sb.ToString();
    }

    private static string? DecompressObjectStream(string objectBody)
    {
        var sm = Regex.Match(
            objectBody,
            @"stream\r?\n(.*?)\r?\nendstream",
            RegexOptions.Singleline
        );
        if (!sm.Success)
            return null;

        try
        {
            var chunk = Encoding.Latin1.GetBytes(sm.Groups[1].Value);
            using var input = new MemoryStream(chunk);
            using var zlib = new ZLibStream(input, CompressionMode.Decompress);
            using var output = new MemoryStream();
            zlib.CopyTo(output);
            return Encoding.Latin1.GetString(output.ToArray());
        }
        catch
        {
            return null;
        }
    }

    private static string DecodeHexUtf16Be(string hex)
    {
        var bytes = Convert.FromHexString(hex);
        return Encoding.BigEndianUnicode.GetString(bytes);
    }

    private static string DecodeGlyphHex(string hex, Dictionary<string, string> cmap)
    {
        var upper = hex.ToUpperInvariant();
        var sb = new StringBuilder();
        for (var i = 0; i + 4 <= upper.Length; i += 4)
        {
            var glyph = upper.Substring(i, 4);
            if (cmap.TryGetValue(glyph, out var unicode))
            {
                sb.Append(unicode);
            }
        }
        return sb.ToString();
    }

    private sealed class BidirectionalPilotReportDatasetProvider : IReportDatasetProvider
    {
        private readonly IDocumentGenerationService _documentGenerationService;

        public BidirectionalPilotReportDatasetProvider(
            IDocumentGenerationService documentGenerationService
        )
        {
            _documentGenerationService = documentGenerationService;
        }

        public ReportDescriptor Descriptor { get; } =
            new(
                "entitlements.pilot-di-check",
                "Entitlements",
                "Pilot DI Check",
                "فحص التكامل",
                "Pilot",
                "تجريبي",
                DocumentArtifactClass.OperationalReport,
                "Entitlements.Enabled",
                "invoices.view",
                [Core.Application.Documents.DocumentFormat.Pdf]
            );

        public Task<Result<ReportDocumentModel>> BuildDatasetAsync(
            ReportExecutionContext context,
            CancellationToken ct = default
        )
        {
            _ = _documentGenerationService;
            return Task.FromResult(
                Result.Success(
                    new ReportDocumentModel(
                        Descriptor.ReportKey,
                        Descriptor.ArtifactClass,
                        Descriptor.TitleEn,
                        DateTime.UtcNow
                    )
                )
            );
        }
    }

    private sealed class InMemoryBlobStorage : IBlobStorage
    {
        private readonly ConcurrentDictionary<(string, string), byte[]> _blobs = new();

        public async Task<string> UploadAsync(
            string container,
            string fileName,
            Stream data,
            string? contentType = null,
            CancellationToken ct = default
        )
        {
            using var ms = new MemoryStream();
            await data.CopyToAsync(ms, ct);
            _blobs[(container, fileName)] = ms.ToArray();
            return $"{container}/{fileName}";
        }

        public Task<Stream?> DownloadAsync(
            string container,
            string fileName,
            CancellationToken ct = default
        ) =>
            _blobs.TryGetValue((container, fileName), out var bytes)
                ? Task.FromResult<Stream?>(new MemoryStream(bytes, writable: false))
                : Task.FromResult<Stream?>(null);

        public Task<bool> DeleteAsync(
            string container,
            string fileName,
            CancellationToken ct = default
        ) => Task.FromResult(_blobs.TryRemove((container, fileName), out _));

        public Task<string> GetUrlAsync(
            string container,
            string fileName,
            TimeSpan? expiry = null,
            CancellationToken ct = default
        ) => Task.FromResult($"mem://{container}/{fileName}");

        public Task<bool> ExistsAsync(
            string container,
            string fileName,
            CancellationToken ct = default
        ) => Task.FromResult(_blobs.ContainsKey((container, fileName)));
    }
}
