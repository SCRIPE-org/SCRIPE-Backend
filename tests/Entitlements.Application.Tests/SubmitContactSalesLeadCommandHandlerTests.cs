using Core.Application.Abstractions;
using Core.Application.Emails;
using Core.Application.Localization;
using Core.Infrastructure.Services;
using AstraFlow.Mediator;
using Entitlements.Application.Abstractions;
using Entitlements.Application.Commands.Leads.SubmitContactSalesLead;
using Entitlements.Domain.Entities;
using Entitlements.Domain.Interfaces;
using AwesomeAssertions;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using NSubstitute;

namespace Entitlements.Application.Tests;

public sealed class SubmitContactSalesLeadCommandHandlerTests
{
    private readonly IPlatformLeadRepository _leadRepository;
    private readonly IEditionRepository _editionRepository;
    private readonly ILeadActivityRepository _activityRepository;
    private readonly IEntitlementsUnitOfWork _unitOfWork;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IEmailSender _emailSender;
    private readonly ITenantUrlResolver _urlResolver;
    private readonly IConfiguration _configuration;
    private readonly ILocalizer _localizer;
    private readonly ITenantInfoResolver _tenantInfoResolver;
    private readonly ILogger<SubmitContactSalesLeadCommandHandler> _logger;
    private readonly SubmitContactSalesLeadCommandHandler _handler;

    public SubmitContactSalesLeadCommandHandlerTests()
    {
        _leadRepository = Substitute.For<IPlatformLeadRepository>();
        _editionRepository = Substitute.For<IEditionRepository>();
        _activityRepository = Substitute.For<ILeadActivityRepository>();
        _unitOfWork = Substitute.For<IEntitlementsUnitOfWork>();
        _idEncryption = Substitute.For<IIdEncryptionService>();
        _emailSender = Substitute.For<IEmailSender>();
        _urlResolver = Substitute.For<ITenantUrlResolver>();
        _configuration = Substitute.For<IConfiguration>();
        _localizer = Substitute.For<ILocalizer>();
        _tenantInfoResolver = Substitute.For<ITenantInfoResolver>();
        _logger = Substitute.For<ILogger<SubmitContactSalesLeadCommandHandler>>();

        // Setup default localizer behavior
        _localizer[Arg.Any<string>()].Returns(callInfo => callInfo.Arg<string>());

        // Setup default ID encryption mock
        _idEncryption.Encrypt(Arg.Any<Guid>()).Returns("encrypted-guid");

        _handler = new SubmitContactSalesLeadCommandHandler(
            _leadRepository,
            _editionRepository,
            _activityRepository,
            _unitOfWork,
            _idEncryption,
            _emailSender,
            _urlResolver,
            _configuration,
            _localizer,
            _tenantInfoResolver,
            _logger);
    }

    [Fact]
    public async Task Handle_FreshSubmission_CreatesLeadSuccessfully()
    {
        // Arrange
        var command = new SubmitContactSalesLeadCommand(
            ContactName: "John Doe",
            CompanyName: "Acme Corp",
            Email: "john@acme.com",
            Phone: "+1234567890",
            EditionKey: null,
            Message: "Hello",
            BusinessType: "erp",
            TeamSize: "11-50",
            PrimaryPriority: "security"
        );

        _tenantInfoResolver.GetByCodeAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns((TenantBasicInfo)null!);
        _tenantInfoResolver.SearchAsync(Arg.Any<string>(), Arg.Any<int>(), Arg.Any<CancellationToken>())
            .Returns(Array.Empty<TenantBasicInfo>());
        _leadRepository.FindActiveLeadByCompanyAsync("Acme Corp", Arg.Any<CancellationToken>())
            .Returns((PlatformLead)null!);

        // Act
        var result = await _handler.Handle(command, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeTrue();
        result.Value.Should().NotBeNull();
        result.Value!.IsDuplicate.Should().BeFalse();
        result.Value.LeadId.Should().Be("encrypted-guid");

        await _leadRepository.Received(1).AddAsync(Arg.Is<PlatformLead>(l =>
            l.CompanyName == "Acme Corp" &&
            l.ContactName == "John Doe" &&
            l.Email == "john@acme.com" &&
            l.ParentLeadId == null
        ), Arg.Any<CancellationToken>());

        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_WorkspaceExistsByCode_ReturnsConflictError()
    {
        // Arrange
        var command = new SubmitContactSalesLeadCommand(
            ContactName: "John Doe",
            CompanyName: "Acme Corp",
            Email: "john@acme.com",
            Phone: null,
            EditionKey: null,
            Message: null,
            BusinessType: null,
            TeamSize: null,
            PrimaryPriority: null
        );

        // Normalizing "Acme Corp" results in "ACME-CORP"
        _tenantInfoResolver.GetByCodeAsync("ACME-CORP", Arg.Any<CancellationToken>())
            .Returns(new TenantBasicInfo(Guid.NewGuid(), "Acme Corp", "ACME-CORP"));

        // Act
        var result = await _handler.Handle(command, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeFalse();
        result.Error.Should().NotBeNull();
        result.Error!.Code.Should().Be("workspace_exists");
        result.Error!.Message.Should().Be("error.workspaceExists");

        await _leadRepository.DidNotReceive().AddAsync(Arg.Any<PlatformLead>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_WorkspaceExistsByName_ReturnsConflictError()
    {
        // Arrange
        var command = new SubmitContactSalesLeadCommand(
            ContactName: "John Doe",
            CompanyName: "Acme Corp",
            Email: "john@acme.com",
            Phone: null,
            EditionKey: null,
            Message: null,
            BusinessType: null,
            TeamSize: null,
            PrimaryPriority: null
        );

        _tenantInfoResolver.GetByCodeAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns((TenantBasicInfo)null!);

        // Exact name matches active tenant in search
        _tenantInfoResolver.SearchAsync("Acme Corp", Arg.Any<int>(), Arg.Any<CancellationToken>())
            .Returns(new[] { new TenantBasicInfo(Guid.NewGuid(), "Acme Corp", "SOME-CODE") });

        // Act
        var result = await _handler.Handle(command, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeFalse();
        result.Error.Should().NotBeNull();
        result.Error!.Code.Should().Be("workspace_exists");
        result.Error!.Message.Should().Be("error.workspaceExists");

        await _leadRepository.DidNotReceive().AddAsync(Arg.Any<PlatformLead>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ActiveLeadExistsSameEmail_ReturnsConflictError()
    {
        // Arrange
        var command = new SubmitContactSalesLeadCommand(
            ContactName: "John Doe",
            CompanyName: "Acme Corp",
            Email: "john@acme.com",
            Phone: null,
            EditionKey: null,
            Message: null,
            BusinessType: null,
            TeamSize: null,
            PrimaryPriority: null
        );

        _tenantInfoResolver.GetByCodeAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns((TenantBasicInfo)null!);
        _tenantInfoResolver.SearchAsync(Arg.Any<string>(), Arg.Any<int>(), Arg.Any<CancellationToken>())
            .Returns(Array.Empty<TenantBasicInfo>());

        var existingLead = new PlatformLead
        {
            Id = Guid.NewGuid(),
            CompanyName = "Acme Corp",
            Email = "john@acme.com",
            Status = LeadStatus.New
        };
        _leadRepository.FindActiveLeadByCompanyAsync("Acme Corp", Arg.Any<CancellationToken>())
            .Returns(existingLead);

        // Act
        var result = await _handler.Handle(command, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeFalse();
        result.Error.Should().NotBeNull();
        result.Error!.Code.Should().Be("duplicate_lead");
        result.Error!.Message.Should().Be("error.duplicateLead");

        await _leadRepository.DidNotReceive().AddAsync(Arg.Any<PlatformLead>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ActiveLeadExistsDifferentEmail_CreatesLinkedColleagueLead()
    {
        // Arrange
        var command = new SubmitContactSalesLeadCommand(
            ContactName: "Jane Smith",
            CompanyName: "Jane Corp",
            Email: "jane@janecorp.com",
            Phone: null,
            EditionKey: null,
            Message: null,
            BusinessType: null,
            TeamSize: null,
            PrimaryPriority: null
        );

        _tenantInfoResolver.GetByCodeAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns((TenantBasicInfo)null!);
        _tenantInfoResolver.SearchAsync(Arg.Any<string>(), Arg.Any<int>(), Arg.Any<CancellationToken>())
            .Returns(Array.Empty<TenantBasicInfo>());

        var existingParentLeadId = Guid.NewGuid();
        var existingLead = new PlatformLead
        {
            Id = existingParentLeadId,
            CompanyName = "Jane Corp",
            Email = "john@janecorp.com",
            Status = LeadStatus.New
        };
        _leadRepository.FindActiveLeadByCompanyAsync("Jane Corp", Arg.Any<CancellationToken>())
            .Returns(existingLead);

        // Act
        var result = await _handler.Handle(command, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeTrue();

        await _leadRepository.Received(1).AddAsync(Arg.Is<PlatformLead>(l =>
            l.CompanyName == "Jane Corp" &&
            l.ContactName == "Jane Smith" &&
            l.Email == "jane@janecorp.com" &&
            l.ParentLeadId == existingParentLeadId
        ), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_EditionKeyIsPlainTextName_FallsBackToNameSearch_DoesNotThrow()
    {
        // EditionKey here is a plain-text edition name, not a valid encrypted ID.
        // Regression: the handler used to call the throwing Decrypt() on it, which
        // threw on every plain-text key instead of falling back to the name search.
        // Uses the REAL IdEncryptionService so the throw would actually reproduce.
        var realIdEncryption = new IdEncryptionService(Options.Create(new IdEncryptionOptions()));
        var handler = new SubmitContactSalesLeadCommandHandler(
            _leadRepository,
            _editionRepository,
            _activityRepository,
            _unitOfWork,
            realIdEncryption,
            _emailSender,
            _urlResolver,
            _configuration,
            _localizer,
            _tenantInfoResolver,
            _logger);

        var command = new SubmitContactSalesLeadCommand(
            ContactName: "John Doe",
            CompanyName: "Acme Corp",
            Email: "john@acme.com",
            Phone: null,
            EditionKey: "general-pro",
            Message: null,
            BusinessType: null,
            TeamSize: null,
            PrimaryPriority: null
        );

        _tenantInfoResolver.GetByCodeAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns((TenantBasicInfo)null!);
        _tenantInfoResolver.SearchAsync(Arg.Any<string>(), Arg.Any<int>(), Arg.Any<CancellationToken>())
            .Returns(Array.Empty<TenantBasicInfo>());
        _leadRepository.FindActiveLeadByCompanyAsync("Acme Corp", Arg.Any<CancellationToken>())
            .Returns((PlatformLead)null!);
        _editionRepository.GetPagedAsync(
                Arg.Any<int>(), Arg.Any<int>(), Arg.Any<string>(), Arg.Any<bool>(),
                Arg.Any<Guid?>(), Arg.Any<bool>(), Arg.Any<CancellationToken>())
            .Returns(((IReadOnlyList<Edition>)new List<Edition>(), 0));

        var result = await handler.Handle(command, CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        await _leadRepository.Received(1).AddAsync(Arg.Is<PlatformLead>(l =>
            l.EditionKey == "general-pro"
        ), Arg.Any<CancellationToken>());
    }
}
