using System;
using System.Collections.Generic;
using System.Linq.Expressions;
using System.Threading;
using System.Threading.Tasks;
using Communication.Application.Abstractions;
using Communication.Application.Commands.Send;
using Communication.Domain.Entities;
using Communication.Domain.Interfaces;
using Core.Domain.Entities;
using Core.Domain.Abstractions;
using Core.Domain.Enums;
using Core.Application.Abstractions;
using Core.Application.Common;
using Microsoft.Extensions.Logging;
using NSubstitute;
using FluentAssertions;
using Xunit;

namespace Communication.Application.Tests;

public sealed class SendEmailCommandHandlerTests
{
    private readonly IEmailSender _emailSender = Substitute.For<IEmailSender>();
    private readonly ISentEmailLogRepository _messageLogRepository = Substitute.For<ISentEmailLogRepository>();
    private readonly IMessageTemplateRepository _templateRepository = Substitute.For<IMessageTemplateRepository>();
    private readonly IDeliveryAttemptRepository _deliveryAttemptRepository = Substitute.For<IDeliveryAttemptRepository>();
    private readonly ICommunicationUnitOfWork _unitOfWork = Substitute.For<ICommunicationUnitOfWork>();
    private readonly ILogger<SendEmailCommandHandler> _logger = Substitute.For<ILogger<SendEmailCommandHandler>>();
    private readonly ICurrentUser _currentUser = Substitute.For<ICurrentUser>();
    private readonly IFeatureChecker _featureChecker = Substitute.For<IFeatureChecker>();

    public SendEmailCommandHandlerTests()
    {
        // Default: Mock ForRole to return the mock sender itself
        _emailSender.ForRole(Arg.Any<EmailSenderRole>()).Returns(_emailSender);
    }

    private SendEmailCommandHandler CreateHandler()
    {
        return new SendEmailCommandHandler(
            _emailSender,
            _messageLogRepository,
            _templateRepository,
            _deliveryAttemptRepository,
            _unitOfWork,
            _logger,
            _currentUser,
            _featureChecker);
    }

    [Fact]
    public async Task Handle_ShouldSendEmailDirectly_WhenNoTemplateSpecified()
    {
        // Arrange
        var tenantId = Guid.NewGuid();
        _currentUser.TenantId.Returns(tenantId);
        _featureChecker.GetLimitAsync(tenantId, "Communication.ManualEmails.MaxPerDay", Arg.Any<CancellationToken>())
            .Returns(-1); // Unlimited

        var command = new SendEmailCommand(
            Recipient: "test@example.com",
            Subject: "Direct Subject",
            Body: "Direct Body",
            SenderRole: "Auth"
        );

        var handler = CreateHandler();

        // Act
        var result = await handler.Handle(command, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeTrue();
        
        // Verify sender was called with direct subject and body
        await _emailSender.Received(1).SendEmailAsync("test@example.com", "Direct Subject", "Direct Body", Arg.Any<CancellationToken>());
        
        // Verify log was added as Sent
        await _messageLogRepository.Received(1).AddAsync(Arg.Is<SentEmailLog>(log =>
            log.To == "test@example.com" &&
            log.Subject == "Direct Subject" &&
            log.Body == "Direct Body" &&
            log.TenantId == tenantId &&
            log.Status == EmailDeliveryStatus.Sent
        ), Arg.Any<CancellationToken>());

        // Verify attempt was added as successful
        await _deliveryAttemptRepository.Received(1).AddAsync(Arg.Is<DeliveryAttempt>(attempt =>
            attempt.IsSuccessful &&
            attempt.ResultCode == "200"
        ), Arg.Any<CancellationToken>());

        await _unitOfWork.Received(2).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ShouldInterpolateVariables_WhenTemplateSpecifiedAndExists()
    {
        // Arrange
        var tenantId = Guid.NewGuid();
        _currentUser.TenantId.Returns(tenantId);
        _featureChecker.GetLimitAsync(tenantId, "Communication.ManualEmails.MaxPerDay", Arg.Any<CancellationToken>())
            .Returns(-1);

        var template = new MessageTemplate
        {
            Id = Guid.NewGuid(),
            Key = "WelcomeTemplate",
            Subject = "Welcome {{Name}}!",
            Body = "Hello {{Name}}, welcome to {{AppName}}."
        };

        _templateRepository.GetByKeyAsync("WelcomeTemplate", "en", null, Arg.Any<CancellationToken>())
            .Returns(template);

        var templateData = new Dictionary<string, string>
        {
            { "Name", "Alice" },
            { "AppName", "SCRIPE" }
        };

        var command = new SendEmailCommand(
            Recipient: "alice@example.com",
            Subject: "Raw Subject", // Should be overwritten
            Body: "Raw Body",       // Should be overwritten
            TemplateName: "WelcomeTemplate",
            TemplateData: templateData
        );

        var handler = CreateHandler();

        // Act
        var result = await handler.Handle(command, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeTrue();

        // Verify sender was called with interpolated template name and data
        await _emailSender.Received(1).SendTemplatedEmailAsync(
            "alice@example.com",
            "WelcomeTemplate",
            Arg.Is<IDictionary<string, string>>(d => d["Name"] == "Alice" && d["AppName"] == "SCRIPE"),
            Arg.Any<CancellationToken>()
        );

        // Verify log subject and body were interpolated correctly for preview/persistence
        await _messageLogRepository.Received(1).AddAsync(Arg.Is<SentEmailLog>(log =>
            log.Subject == "Welcome Alice!" &&
            log.Body == "Hello Alice, welcome to SCRIPE." &&
            log.TemplateKey == "WelcomeTemplate"
        ), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ShouldLogFailure_WhenEmailSenderThrowsException()
    {
        // Arrange
        var tenantId = Guid.NewGuid();
        _currentUser.TenantId.Returns(tenantId);
        _featureChecker.GetLimitAsync(tenantId, "Communication.ManualEmails.MaxPerDay", Arg.Any<CancellationToken>())
            .Returns(-1);

        _emailSender
            .When(x => x.SendEmailAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>()))
            .Do(x => throw new Exception("SMTP server is down"));

        var command = new SendEmailCommand(
            Recipient: "fail@example.com",
            Subject: "Direct Subject",
            Body: "Direct Body"
        );

        var handler = CreateHandler();

        // Act
        var result = await handler.Handle(command, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeTrue(); // The handler returns success representing log creation and dispatch attempt completed, but logs actual failure state in DB.

        // Verify log status is failed
        await _messageLogRepository.Received(1).UpdateAsync(Arg.Is<SentEmailLog>(log =>
            log.Status == EmailDeliveryStatus.Failed &&
            log.ErrorMessage == "SMTP server is down"
        ), Arg.Any<CancellationToken>());

        // Verify attempt is marked unsuccessful
        await _deliveryAttemptRepository.Received(1).AddAsync(Arg.Is<DeliveryAttempt>(attempt =>
            !attempt.IsSuccessful &&
            attempt.ResultCode == "500" &&
            attempt.ResultMessage == "SMTP server is down"
        ), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ShouldFailWithQuotaExceeded_WhenDailyEmailsLimitIsReached()
    {
        // Arrange
        var tenantId = Guid.NewGuid();
        _currentUser.TenantId.Returns(tenantId);
        _featureChecker.GetLimitAsync(tenantId, "Communication.ManualEmails.MaxPerDay", Arg.Any<CancellationToken>())
            .Returns(5); // Limit to 5 emails

        // Count mock returns 5, which is equal to limit
        _messageLogRepository.CountAsync(Arg.Any<Expression<Func<SentEmailLog, bool>>>(), Arg.Any<CancellationToken>())
            .Returns(5);

        var command = new SendEmailCommand(
            Recipient: "quota@example.com",
            Subject: "Direct Subject",
            Body: "Direct Body"
        );

        var handler = CreateHandler();

        // Act
        var result = await handler.Handle(command, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be("Communication.QuotaExceeded");
        result.Error.Message.Should().Contain("Maximum manual emails limit reached for today (5)");

        // Verify email was NOT sent and NO log was added
        await _emailSender.DidNotReceiveWithAnyArgs().SendEmailAsync(default!, default!, default!, default!);
        await _messageLogRepository.DidNotReceiveWithAnyArgs().AddAsync(default!, default!);
    }

    [Fact]
    public async Task CountQuery_ShouldScopeToCurrentTenantOnly_ToPreventCrossTenantDataLeakage()
    {
        // Arrange
        var tenantId = Guid.NewGuid();
        _currentUser.TenantId.Returns(tenantId);
        _featureChecker.GetLimitAsync(tenantId, "Communication.ManualEmails.MaxPerDay", Arg.Any<CancellationToken>())
            .Returns(10);

        var command = new SendEmailCommand(
            Recipient: "tenant@example.com",
            Subject: "Tenant Isolation",
            Body: "Isolation Body"
        );

        var handler = CreateHandler();

        // Act
        await handler.Handle(command, CancellationToken.None);

        // Assert
        // Verify that CountAsync predicate restricts to current tenantId
        await _messageLogRepository.Received(1).CountAsync(Arg.Is<Expression<Func<SentEmailLog, bool>>>(expr =>
            CompileAndEvaluate(expr, tenantId)
        ), Arg.Any<CancellationToken>());
    }

    private bool CompileAndEvaluate(Expression<Func<SentEmailLog, bool>> predicate, Guid expectedTenantId)
    {
        var func = predicate.Compile();
        
        // Log with expected tenant ID should evaluate true/false depending on date, but let's check tenant filtering specifically
        var matchingLog = new SentEmailLog { TenantId = expectedTenantId, CreatedAt = DateTime.UtcNow, IsDeleted = false };
        var nonMatchingLog = new SentEmailLog { TenantId = Guid.NewGuid(), CreatedAt = DateTime.UtcNow, IsDeleted = false };

        return func(matchingLog) == true && func(nonMatchingLog) == false;
    }
}
