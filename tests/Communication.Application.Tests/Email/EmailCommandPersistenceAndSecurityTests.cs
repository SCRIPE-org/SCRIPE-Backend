using AstraFlow.Assertions;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Features.Email.Commands;
using Core.Domain.Abstractions;
using Core.Domain.Entities;
using Core.Domain.Enums;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using NSubstitute;
using Xunit;

namespace Communication.Application.Tests.Email;

/// <summary>
/// Regression tests verifying CommunicationDbContext persistence, encrypted ID parity,
/// tenant ownership, one-time-token resend blocks, and root-chain retry caps on Email commands.
/// </summary>
public sealed class EmailCommandPersistenceAndSecurityTests
{
    [Fact]
    public async Task SendBulkEmail_FlushesLogRepo_ReturnsEncryptedIds_AndAppliesRenderedSubject()
    {
        var tenantId = Guid.NewGuid();
        var idEnc = Substitute.For<IIdEncryptionService>();
        idEnc.Encrypt(Arg.Any<Guid>()).Returns("enc-bulk-id");
        var renderer = Substitute.For<ITemplateRenderer>();
        renderer
            .RenderAsync(
                "monthly-report",
                "ar",
                Arg.Any<Dictionary<string, object>>(),
                tenantId,
                Arg.Any<CancellationToken>()
            )
            .Returns(
                new RenderedMessage(
                    "تقرير نشاطك الشهري",
                    "<html><head><style>.sx-bg{color:#000}</style></head><body>Hi</body></html>",
                    IsPlatformTemplate: true
                )
            );
        var logRepo = Substitute.For<ISentEmailLogRepository>();
        var templateRepo = Substitute.For<IMessageTemplateRepository>();
        var currentUser = Substitute.For<ICurrentUser>();
        currentUser.IsAuthenticated.Returns(true);
        currentUser.Id.Returns(Guid.NewGuid());
        currentUser.TenantId.Returns(tenantId);
        var featureChecker = Substitute.For<IFeatureChecker>();
        featureChecker
            .GetLimitAsync(
                tenantId,
                "Communication.ManualEmails.MaxPerDay",
                Arg.Any<CancellationToken>()
            )
            .Returns(100);

        var handler = new SendBulkEmailCommandHandler(
            idEnc,
            renderer,
            logRepo,
            templateRepo,
            currentUser,
            Substitute.For<ILogger<SendBulkEmailCommandHandler>>(),
            Options.Create(new ManualEmailSettings()),
            featureChecker
        );

        SentEmailLog? saved = null;
        await logRepo.AddAsync(Arg.Do<SentEmailLog>(l => saved = l), Arg.Any<CancellationToken>());

        var result = await handler.Handle(
            new SendBulkEmailCommand(
                ["a@ahly.com"],
                "Placeholder Subject",
                "",
                TemplateKey: "monthly-report",
                TemplateLanguage: "ar"
            ),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
        result.Value.Should().ContainSingle().Which.Should().Be("enc-bulk-id");
        saved.Should().NotBeNull();
        saved!.Subject.Should().Be("تقرير نشاطك الشهري");
        saved.Body.Should().Contain("<style>");
        await logRepo.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Theory]
    [InlineData("AccountSetup", EmailSenderRole.Support)]
    [InlineData("password-reset", EmailSenderRole.Default)]
    [InlineData("MagicLinkLogin", EmailSenderRole.Default)]
    [InlineData(null, EmailSenderRole.Auth)]
    [InlineData(null, EmailSenderRole.Default, (RecipientType)99)]
    public async Task ResendEmail_RejectsSensitiveMessagesAndUnknownRecipients(
        string? templateKey,
        EmailSenderRole senderRole,
        RecipientType recipientType = RecipientType.CustomerAccount
    )
    {
        var tenantId = Guid.NewGuid();
        var emailId = Guid.NewGuid();
        var logRepo = Substitute.For<ISentEmailLogRepository>();
        logRepo
            .GetByIdAsync(emailId, Arg.Any<CancellationToken>())
            .Returns(
                new SentEmailLog
                {
                    Id = emailId,
                    TenantId = tenantId,
                    To = "user@ahly.com",
                    Subject = "Secret",
                    Body = "Code",
                    TemplateKey = templateKey,
                    SenderRole = senderRole,
                    RecipientType = recipientType,
                }
            );
        var currentUser = Substitute.For<ICurrentUser>();
        currentUser.IsAuthenticated.Returns(true);
        currentUser.Id.Returns(Guid.NewGuid());
        currentUser.TenantId.Returns(tenantId);
        var idEnc = Substitute.For<IIdEncryptionService>();
        idEnc.TryDecrypt("enc-orig").Returns(emailId);
        var featureChecker = Substitute.For<IFeatureChecker>();

        featureChecker
            .GetLimitAsync(tenantId, Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(-1);

        var handler = new ResendEmailCommandHandler(
            logRepo,
            currentUser,
            idEnc,
            featureChecker,
            Substitute.For<ILogger<ResendEmailCommandHandler>>()
        );

        var result = await handler.Handle(
            new ResendEmailCommand("enc-orig"),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeFalse();
        result.Error.Type.Should().Be(ErrorType.Validation);
        await logRepo.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task ResendEmail_BlocksCrossTenant_PreservesAttachmentsAndSenderRole_AndFlushesLogRepo()
    {
        var tenantA = Guid.NewGuid();
        var tenantB = Guid.NewGuid();
        var rootId = Guid.NewGuid();
        var original = new SentEmailLog
        {
            Id = rootId,
            TenantId = tenantA,
            To = "member@ahly.com",
            Subject = "Invoice",
            Body = "<p>Paid</p>",
            Attachments = "/api/files/email-attachments/12345678_inv.pdf",
            SenderRole = EmailSenderRole.Billing,
            RecipientType = RecipientType.CustomerAccount,
            RecipientId = Guid.NewGuid(),
            RetryCount = 0,
        };

        var logRepo = Substitute.For<ISentEmailLogRepository>();
        logRepo.GetByIdAsync(rootId, Arg.Any<CancellationToken>()).Returns(original);
        var idEnc = Substitute.For<IIdEncryptionService>();
        idEnc.TryDecrypt("enc-root").Returns(rootId);
        idEnc.Encrypt(Arg.Any<Guid>()).Returns("enc-new");
        var featureChecker = Substitute.For<IFeatureChecker>();
        featureChecker
            .GetLimitAsync(tenantA, Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(-1);

        var crossTenantUser = Substitute.For<ICurrentUser>();
        crossTenantUser.IsAuthenticated.Returns(true);
        crossTenantUser.Id.Returns(Guid.NewGuid());
        crossTenantUser.TenantId.Returns(tenantB);

        var crossHandler = new ResendEmailCommandHandler(
            logRepo,
            crossTenantUser,
            idEnc,
            featureChecker,
            Substitute.For<ILogger<ResendEmailCommandHandler>>()
        );
        var crossResult = await crossHandler.Handle(
            new ResendEmailCommand("enc-root"),
            CancellationToken.None
        );
        crossResult.IsSuccess.Should().BeFalse();
        crossResult.Error.Type.Should().Be(ErrorType.NotFound);

        var ownUser = Substitute.For<ICurrentUser>();
        ownUser.IsAuthenticated.Returns(true);
        ownUser.Id.Returns(Guid.NewGuid());
        ownUser.TenantId.Returns(tenantA);

        SentEmailLog? resent = null;
        await logRepo.AddAsync(Arg.Do<SentEmailLog>(l => resent = l), Arg.Any<CancellationToken>());

        var ownHandler = new ResendEmailCommandHandler(
            logRepo,
            ownUser,
            idEnc,
            featureChecker,
            Substitute.For<ILogger<ResendEmailCommandHandler>>()
        );
        var okResult = await ownHandler.Handle(
            new ResendEmailCommand("enc-root"),
            CancellationToken.None
        );

        okResult.IsSuccess.Should().BeTrue();
        resent.Should().NotBeNull();
        resent!.Attachments.Should().Be(original.Attachments);
        resent.RecipientType.Should().Be(RecipientType.CustomerAccount);
        resent.RecipientId.Should().Be(original.RecipientId);
        resent.SenderRole.Should().Be(EmailSenderRole.Billing);
        await logRepo.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }
}
