using AstraFlow.Assertions;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Emails;
using Core.Application.Localization;
using Core.Domain.Abstractions;
using Core.Domain.Enums;
using CRM.Application.Abstractions;
using CRM.Application.Commands.Leads;
using CRM.Domain.Entities;
using CRM.Domain.Enums;
using CRM.Domain.Interfaces;
using FluentValidation.TestHelper;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using NSubstitute;
using Xunit;

namespace CRM.Application.Tests;

public class SubmitContactSalesLeadCommandHandlerTests
{
    private readonly ICrmLeadRepository _leadRepository;
    private readonly ICrmSalesActivityRepository _activityRepository;
    private readonly ICRMUnitOfWork _unitOfWork;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IEmailSender _emailSender;
    private readonly ITenantUrlResolver _urlResolver;
    private readonly IConfiguration _configuration;
    private readonly ILocalizer _localizer;
    private readonly ITenantInfoResolver _tenantInfoResolver;
    private readonly ILogger<SubmitContactSalesLeadCommandHandler> _logger;
    private readonly SubmitContactSalesLeadCommandHandler _handler;
    private readonly SubmitContactSalesLeadCommandValidator _validator;

    private readonly Guid _hqTenantId = Guid.NewGuid();

    public SubmitContactSalesLeadCommandHandlerTests()
    {
        _leadRepository = Substitute.For<ICrmLeadRepository>();
        _activityRepository = Substitute.For<ICrmSalesActivityRepository>();
        _unitOfWork = Substitute.For<ICRMUnitOfWork>();
        _idEncryption = Substitute.For<IIdEncryptionService>();
        _idEncryption.Encrypt(Arg.Any<Guid>()).Returns(ci => $"enc_{ci.Arg<Guid>()}");
        _emailSender = Substitute.For<IEmailSender>();
        _urlResolver = Substitute.For<ITenantUrlResolver>();
        _urlResolver
            .GetPlatformUrl(Arg.Any<string>())
            .Returns(ci => $"https://scripe.app{ci.Arg<string>()}");
        _configuration = Substitute.For<IConfiguration>();
        _localizer = Substitute.For<ILocalizer>();
        _localizer[Arg.Any<string>()].Returns(ci => ci.Arg<string>());
        _tenantInfoResolver = Substitute.For<ITenantInfoResolver>();
        _logger = Substitute.For<ILogger<SubmitContactSalesLeadCommandHandler>>();

        _emailSender.ForRole(Arg.Any<EmailSenderRole>()).Returns(_emailSender);
        _configuration["CRM:HqTenantId"].Returns(_hqTenantId.ToString());
        _configuration["Leads:SalesNotificationEmail"].Returns("sales@scripe.example");

        _handler = new SubmitContactSalesLeadCommandHandler(
            _leadRepository,
            _activityRepository,
            _unitOfWork,
            _idEncryption,
            _emailSender,
            _urlResolver,
            _configuration,
            _localizer,
            _tenantInfoResolver,
            _logger
        );

        _validator = new SubmitContactSalesLeadCommandValidator();
    }

    [Fact]
    public async Task Handle_ValidSubmission_CreatesLead_RecordsActivity_SendsEmails_AndReturnsSuccess()
    {
        // Arrange
        var command = new SubmitContactSalesLeadCommand(
            CompanyName: "Cairo Sporting Club",
            ContactName: "Tariq Al-Mansoor",
            Email: "tariq@cairosporting.example",
            Phone: "+201001234567",
            EditionKey: "sports-enterprise",
            Message: "We are interested in booking management for 12 pitches.",
            BusinessType: "Sports Club",
            TeamSize: "50-100",
            PrimaryPriority: "Multi-facility scheduling"
        );

        _leadRepository
            .FindActiveLeadByCompanyOrEmailAsync(
                Arg.Any<string>(),
                Arg.Any<string>(),
                Arg.Any<CancellationToken>()
            )
            .Returns((CrmLead?)null);

        _leadRepository.CountTodayAsync(Arg.Any<CancellationToken>()).Returns(5);

        // Act
        var result = await _handler.Handle(command, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeTrue();
        result.Value.Should().NotBeNull();
        result.Value!.IsDuplicate.Should().BeFalse();
        result.Value.LeadId.Should().StartWith("enc_");

        await _leadRepository
            .Received(1)
            .AddAsync(
                Arg.Is<CrmLead>(l =>
                    l.TenantId == _hqTenantId
                    && l.CompanyName == command.CompanyName
                    && l.ContactName == command.ContactName
                    && l.Email == command.Email
                    && l.Source == "Website"
                    && l.Status == LeadStatus.New
                ),
                Arg.Any<CancellationToken>()
            );

        await _activityRepository
            .Received(1)
            .AddAsync(
                Arg.Is<CrmSalesActivity>(a =>
                    a.ActivityKind == SalesActivityKind.Note
                    && a.Summary.Contains("Cairo Sporting Club")
                ),
                Arg.Any<CancellationToken>()
            );

        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());

        // 2 emails sent: prospect confirmation and sales team notification
        await _emailSender
            .Received(2)
            .SendEmailAsync(
                Arg.Any<string>(),
                Arg.Any<string>(),
                Arg.Any<string>(),
                Arg.Any<CancellationToken>()
            );
    }

    [Fact]
    public async Task Handle_RecentDuplicateLead_ReturnsExistingLead_WithoutCreatingNew()
    {
        // Arrange
        var existingLeadId = Guid.NewGuid();
        var existingLead = new CrmLead
        {
            Id = existingLeadId,
            TenantId = _hqTenantId,
            CompanyName = "Cairo Sporting Club",
            ContactName = "Tariq Al-Mansoor",
            Email = "tariq@cairosporting.example",
            Status = LeadStatus.New,
            CreatedAt = DateTime.UtcNow.AddDays(-2),
        };

        var command = new SubmitContactSalesLeadCommand(
            CompanyName: "Cairo Sporting Club",
            ContactName: "Tariq Al-Mansoor",
            Email: "tariq@cairosporting.example",
            Phone: "+201001234567",
            EditionKey: "sports-enterprise",
            Message: "Follow up inquiry"
        );

        _leadRepository
            .FindActiveLeadByCompanyOrEmailAsync(
                command.CompanyName,
                command.Email,
                Arg.Any<CancellationToken>()
            )
            .Returns(existingLead);

        // Act
        var result = await _handler.Handle(command, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeTrue();
        result.Value!.IsDuplicate.Should().BeTrue();
        result.Value.LeadId.Should().Be($"enc_{existingLeadId}");

        await _leadRepository
            .DidNotReceive()
            .AddAsync(Arg.Any<CrmLead>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_DailyCapExceeded_ReturnsFailure()
    {
        // Arrange
        var command = new SubmitContactSalesLeadCommand(
            CompanyName: "Spam LLC",
            ContactName: "Spam Bot",
            Email: "bot@example.com",
            Phone: null,
            EditionKey: null,
            Message: null
        );

        _leadRepository
            .FindActiveLeadByCompanyOrEmailAsync(
                Arg.Any<string>(),
                Arg.Any<string>(),
                Arg.Any<CancellationToken>()
            )
            .Returns((CrmLead?)null);

        _leadRepository.CountTodayAsync(Arg.Any<CancellationToken>()).Returns(1000);

        // Act
        var result = await _handler.Handle(command, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be("daily_cap_exceeded");
    }

    // ── Validation Tests ──────────────────────────────────────────

    [Fact]
    public void Validator_ValidCommand_Passes()
    {
        var command = new SubmitContactSalesLeadCommand(
            CompanyName: "Valid Corp",
            ContactName: "Valid Name",
            Email: "valid@business.example",
            Phone: "+1234567890",
            EditionKey: "enterprise",
            Message: "Tell me more"
        );

        var result = _validator.TestValidate(command);
        result.ShouldNotHaveAnyValidationErrors();
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData(null)]
    public void Validator_EmptyFields_Fails(string? empty)
    {
        var cmd1 = new SubmitContactSalesLeadCommand(
            CompanyName: "Company",
            ContactName: empty!,
            Email: "test@example.com",
            Phone: null,
            EditionKey: null,
            Message: null
        );
        _validator.TestValidate(cmd1).ShouldHaveValidationErrorFor(x => x.ContactName);

        var cmd2 = new SubmitContactSalesLeadCommand(
            CompanyName: "Company",
            ContactName: "Name",
            Email: empty!,
            Phone: null,
            EditionKey: null,
            Message: null
        );
        _validator.TestValidate(cmd2).ShouldHaveValidationErrorFor(x => x.Email);

        var cmd3 = new SubmitContactSalesLeadCommand(
            CompanyName: empty!,
            ContactName: "Name",
            Email: "test@example.com",
            Phone: null,
            EditionKey: null,
            Message: null
        );
        _validator.TestValidate(cmd3).ShouldHaveValidationErrorFor(x => x.CompanyName);
    }

    [Fact]
    public void Validator_InvalidEmail_Fails()
    {
        var command = new SubmitContactSalesLeadCommand(
            CompanyName: "Company",
            ContactName: "Name",
            Email: "not-an-email",
            Phone: null,
            EditionKey: null,
            Message: null
        );

        _validator.TestValidate(command).ShouldHaveValidationErrorFor(x => x.Email);
    }

    [Theory]
    [InlineData("user@mailinator.com")]
    [InlineData("user@guerrillamail.com")]
    [InlineData("user@tempmail.com")]
    [InlineData("user@10minutemail.com")]
    public void Validator_DisposableEmailDomain_Fails(string email)
    {
        var command = new SubmitContactSalesLeadCommand(
            CompanyName: "Company",
            ContactName: "Name",
            Email: email,
            Phone: null,
            EditionKey: null,
            Message: null
        );

        var result = _validator.TestValidate(command);
        result.ShouldHaveValidationErrorFor(x => x.Email);
    }
}
