using System.Linq.Expressions;
using AwesomeAssertions;
using Core.Application.Abstractions;
using Core.Application.Abstractions.Crm;
using Core.Application.Common;
using AstraFlow.Mediator;
using CRM.Application.Abstractions;
using CRM.Application.Accounts.Commands;
using CRM.Application.Accounts.DTOs;
using CRM.Application.Accounts.Queries;
using CRM.Application.Activities.Commands;
using CRM.Application.Activities.Queries;
using CRM.Application.Authorization;
using CRM.Application.Contacts.Commands;
using CRM.Application.Contacts.DTOs;
using CRM.Application.Contacts.Queries;
using CRM.Application.Leads.Commands;
using CRM.Domain.Entities;
using CRM.Domain.Enums;
using CRM.Domain.Interfaces;
using FluentValidation.TestHelper;
using NSubstitute;
using Xunit;

namespace CRM.Application.Tests;

/// <summary>
/// Unit tests for SCRIPE-735 (Accounts 360) and SCRIPE-736 (Contacts Context with PartyKernel integration):
/// Covers creation, update, concurrency checks, visibility scoping, validation, and PartyKernel enrichment.
/// </summary>
public class CrmAccountsAndContactsTests
{
    private readonly Guid _tenantId = Guid.NewGuid();
    private readonly Guid _userId = Guid.NewGuid();
    private readonly ICurrentUser _currentUser;
    private readonly IIdEncryptionService _idEncryption;
    private readonly ICRMUnitOfWork _unitOfWork;
    private readonly ICrmPartyReadService _partyReadService;
    private readonly ICrmRecordVisibilityPolicy _visibilityPolicy;
    private readonly IRestrictedFieldsResolver _restrictedFieldsResolver;

    private readonly ICrmAccountPartyRefRepository _accountRepository;
    private readonly ICrmContactPartyRefRepository _contactRepository;
    private readonly ICrmOpportunityRepository _opportunityRepository;

    public CrmAccountsAndContactsTests()
    {
        _currentUser = Substitute.For<ICurrentUser>();
        _currentUser.EffectiveTenantId.Returns(_tenantId);
        _currentUser.Id.Returns(_userId);
        _currentUser.IsAuthenticated.Returns(true);

        _idEncryption = Substitute.For<IIdEncryptionService>();
        _idEncryption.TryDecrypt(Arg.Any<string>()).Returns(callInfo =>
        {
            var str = callInfo.Arg<string>();
            return Guid.TryParse(str, out var g) ? g : null;
        });
        _idEncryption.Encrypt(Arg.Any<Guid>()).Returns(callInfo => callInfo.Arg<Guid>().ToString("N"));

        _unitOfWork = Substitute.For<ICRMUnitOfWork>();
        _partyReadService = Substitute.For<ICrmPartyReadService>();
        _visibilityPolicy = Substitute.For<ICrmRecordVisibilityPolicy>();
        _restrictedFieldsResolver = Substitute.For<IRestrictedFieldsResolver>();
        _restrictedFieldsResolver.GetRestrictedFieldsAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(new HashSet<string>());

        _visibilityPolicy.ResolveActiveGrantsAsync(
            Arg.Any<Guid>(),
            Arg.Any<Guid>(),
            Arg.Any<DateTime>(),
            Arg.Any<CrmGrantEntityType?>(),
            Arg.Any<CancellationToken>())
            .Returns(CrmActiveGrants.Empty);

        _visibilityPolicy.IsVisible(
            Arg.Any<CrmAccountPartyRef>(),
            Arg.Any<Guid>(),
            Arg.Any<Guid>(),
            Arg.Any<IReadOnlyList<Guid>>(),
            Arg.Any<CrmActiveGrants>())
            .Returns(true);

        _visibilityPolicy.IsVisible(
            Arg.Any<CrmContactPartyRef>(),
            Arg.Any<Guid>(),
            Arg.Any<Guid>(),
            Arg.Any<IReadOnlyList<Guid>>(),
            Arg.Any<CrmActiveGrants>())
            .Returns(true);

        _accountRepository = Substitute.For<ICrmAccountPartyRefRepository>();
        _contactRepository = Substitute.For<ICrmContactPartyRefRepository>();
        _opportunityRepository = Substitute.For<ICrmOpportunityRepository>();
    }

    // ═════════════════════════════════════════════════════════════════════════
    // 1. ACCOUNTS (SCRIPE-735)
    // ═════════════════════════════════════════════════════════════════════════

    [Fact]
    public async Task CreateAccount_ValidRequest_CreatesAccountSuccessfully()
    {
        var partyId = Guid.NewGuid();
        var handler = new CreateAccountCommandHandler(
            _accountRepository, _unitOfWork, _currentUser, _idEncryption, _partyReadService);

        _partyReadService.GetPartySummaryAsync(partyId, Arg.Any<CancellationToken>())
            .Returns(new CrmPartyMaskedSummaryDto(partyId, "Acme Corp", "شركة أكمي", "ORGANIZATION", true));

        var command = new CreateAccountCommand(
            PartyId: partyId.ToString(),
            CommercialTierCode: "Strategic",
            PreferredCurrencyCode: "EGP",
            CommercialNotes: "High-value key account"
        );

        var result = await handler.Handle(command, CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.Should().NotBeNull();
        result.Value.CommercialTierCode.Should().Be("Strategic");
        result.Value.PreferredCurrencyCode.Should().Be("EGP");
        result.Value.PartyLegalNameEn.Should().Be("Acme Corp");

        await _accountRepository.Received(1).AddAsync(Arg.Any<CrmAccountPartyRef>(), Arg.Any<CancellationToken>());
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task CreateAccount_MissingTenantContext_ReturnsForbidden()
    {
        _currentUser.EffectiveTenantId.Returns((Guid?)null);
        var handler = new CreateAccountCommandHandler(
            _accountRepository, _unitOfWork, _currentUser, _idEncryption, _partyReadService);

        var command = new CreateAccountCommand(PartyId: Guid.NewGuid().ToString());
        var result = await handler.Handle(command, CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be("CRM_TENANT_CONTEXT_REQUIRED");
    }

    [Fact]
    public async Task CreateAccount_DuplicateParty_ReturnsConflict()
    {
        var partyId = Guid.NewGuid();
        _accountRepository.GetByPartyIdAsync(partyId, Arg.Any<CancellationToken>())
            .Returns(new CrmAccountPartyRef { Id = Guid.NewGuid(), TenantId = _tenantId, PartyId = partyId, IsDeleted = false });

        var handler = new CreateAccountCommandHandler(
            _accountRepository, _unitOfWork, _currentUser, _idEncryption, _partyReadService);

        var command = new CreateAccountCommand(PartyId: partyId.ToString());
        var result = await handler.Handle(command, CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be("CRM_ACCOUNT_ALREADY_EXISTS");
    }

    [Fact]
    public async Task UpdateAccount_ValidRequest_UpdatesAndAdvancesRowVersion()
    {
        var accountId = Guid.NewGuid();
        var partyId = Guid.NewGuid();
        var existing = new CrmAccountPartyRef
        {
            Id = accountId,
            TenantId = _tenantId,
            PartyId = partyId,
            CommercialTierCode = "Standard",
            PreferredCurrencyCode = "SAR",
            RowVersion = new byte[] { 1, 2, 3 }
        };

        _accountRepository.GetByIdWithTrackingAsync(accountId, Arg.Any<CancellationToken>()).Returns(existing);

        var handler = new UpdateAccountCommandHandler(
            _accountRepository, _unitOfWork, _visibilityPolicy, _currentUser, _idEncryption, _partyReadService);

        var command = new UpdateAccountCommand(
            Id: accountId.ToString(),
            CommercialTierCode: "Enterprise",
            PreferredCurrencyCode: "USD",
            CommercialNotes: "Upgraded tier",
            ExpectedRowVersion: Convert.ToBase64String(new byte[] { 1, 2, 3 })
        );

        var result = await handler.Handle(command, CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        existing.CommercialTierCode.Should().Be("Enterprise");
        existing.PreferredCurrencyCode.Should().Be("USD");
        existing.CommercialNotes.Should().Be("Upgraded tier");
        existing.RowVersion.Should().NotEqual(new byte[] { 1, 2, 3 });

        _accountRepository.Received(1).Update(existing);
        await _unitOfWork.SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task UpdateAccount_ConcurrencyConflict_ReturnsConflict()
    {
        var accountId = Guid.NewGuid();
        var existing = new CrmAccountPartyRef
        {
            Id = accountId,
            TenantId = _tenantId,
            RowVersion = new byte[] { 1, 2, 3 }
        };

        _accountRepository.GetByIdWithTrackingAsync(accountId, Arg.Any<CancellationToken>()).Returns(existing);

        var handler = new UpdateAccountCommandHandler(
            _accountRepository, _unitOfWork, _visibilityPolicy, _currentUser, _idEncryption, _partyReadService);

        // Client presents stale token { 9, 9, 9 }
        var command = new UpdateAccountCommand(
            Id: accountId.ToString(),
            CommercialTierCode: "Enterprise",
            ExpectedRowVersion: Convert.ToBase64String(new byte[] { 9, 9, 9 })
        );

        var result = await handler.Handle(command, CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be("CRM_CONCURRENCY_CONFLICT");
    }

    [Fact]
    public async Task GetAccountById_Returns360OverviewWithLinkedEntities()
    {
        var accountId = Guid.NewGuid();
        var partyId = Guid.NewGuid();
        var account = new CrmAccountPartyRef
        {
            Id = accountId,
            TenantId = _tenantId,
            PartyId = partyId,
            CommercialTierCode = "KeyPartner",
            PreferredCurrencyCode = "AED"
        };

        _accountRepository.GetByIdAsync(accountId, Arg.Any<CancellationToken>()).Returns(account);
        _partyReadService.GetPartySummaryAsync(partyId, Arg.Any<CancellationToken>())
            .Returns(new CrmPartyMaskedSummaryDto(partyId, "Emirates Group", "مجموعة الإمارات", "ORGANIZATION", true));

        // Mock 1 linked contact
        var contactId = Guid.NewGuid();
        var personPartyId = Guid.NewGuid();
        var contacts = new List<CrmContactPartyRef>
        {
            new() { Id = contactId, TenantId = _tenantId, PrimaryAccountId = accountId, PersonPartyId = personPartyId, JobTitleSnapshot = "Commercial VP" }
        };
        _contactRepository.GetPagedAsync(1, 100, Arg.Any<Expression<Func<CrmContactPartyRef, bool>>>(), ct: Arg.Any<CancellationToken>())
            .Returns((contacts, 1));

        // Mock 1 linked opportunity
        var oppId = Guid.NewGuid();
        var opps = new List<CrmOpportunity>
        {
            new() { Id = oppId, TenantId = _tenantId, AccountId = accountId, Title = "Stadium Rights", StageKey = "default.proposal", StageLabelEnSnapshot = "Proposal", Status = OpportunityStatus.Open, EstimatedAmount = 500000m, CurrencyCode = "AED" }
        };
        _opportunityRepository.GetPagedAsync(1, 100, Arg.Any<Expression<Func<CrmOpportunity, bool>>>(), ct: Arg.Any<CancellationToken>())
            .Returns((opps, 1));

        var handler = new GetAccountByIdQueryHandler(
            _accountRepository, _contactRepository, _opportunityRepository, _visibilityPolicy,
            _currentUser, _idEncryption, _partyReadService, _restrictedFieldsResolver);

        var query = new GetAccountByIdQuery(accountId.ToString());
        var result = await handler.Handle(query, CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.Should().NotBeNull();
        result.Value.PartyLegalNameEn.Should().Be("Emirates Group");
        result.Value.Contacts.Should().HaveCount(1);
        result.Value.Contacts[0].JobTitle.Should().Be("Commercial VP");
        result.Value.Opportunities.Should().HaveCount(1);
        result.Value.Opportunities[0].Title.Should().Be("Stadium Rights");
        result.Value.Opportunities[0].EstimatedAmount.Should().Be(500000m);
    }

    [Fact]
    public void CreateAccountValidator_EmptyPartyId_HasValidationError()
    {
        var validator = new CreateAccountCommandValidator();
        var command = new CreateAccountCommand(PartyId: "");

        var result = validator.TestValidate(command);
        result.ShouldHaveValidationErrorFor(x => x.PartyId);
    }

    // ═════════════════════════════════════════════════════════════════════════
    // 2. CONTACTS (SCRIPE-736)
    // ═════════════════════════════════════════════════════════════════════════

    [Fact]
    public async Task CreateContact_ValidRequest_CreatesContactSuccessfully()
    {
        var personPartyId = Guid.NewGuid();
        var accountId = Guid.NewGuid();

        _accountRepository.GetByIdAsync(accountId, Arg.Any<CancellationToken>())
            .Returns(new CrmAccountPartyRef { Id = accountId, TenantId = _tenantId, IsDeleted = false });

        _partyReadService.GetPartySummaryAsync(personPartyId, Arg.Any<CancellationToken>())
            .Returns(new CrmPartyMaskedSummaryDto(personPartyId, "Hany Ramzy", "هاني رمزي", "PERSON", true));

        var handler = new CreateContactCommandHandler(
            _contactRepository, _accountRepository, _unitOfWork, _currentUser, _idEncryption, _partyReadService);

        var command = new CreateContactCommand(
            PersonPartyId: personPartyId.ToString(),
            PrimaryAccountId: accountId.ToString(),
            JobTitleSnapshot: "Procurement Director",
            DepartmentName: "Sponsorship Operations",
            CommercialNotes: "Lead signatory for partnership renewals"
        );

        var result = await handler.Handle(command, CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.Should().NotBeNull();
        result.Value.JobTitleSnapshot.Should().Be("Procurement Director");
        result.Value.DepartmentName.Should().Be("Sponsorship Operations");
        result.Value.PersonLegalNameEn.Should().Be("Hany Ramzy");

        await _contactRepository.Received(1).AddAsync(Arg.Any<CrmContactPartyRef>(), Arg.Any<CancellationToken>());
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task CreateContact_InvalidPrimaryAccount_ReturnsNotFound()
    {
        var personPartyId = Guid.NewGuid();
        var invalidAccountId = Guid.NewGuid();

        _accountRepository.GetByIdAsync(invalidAccountId, Arg.Any<CancellationToken>())
            .Returns((CrmAccountPartyRef?)null);

        var handler = new CreateContactCommandHandler(
            _contactRepository, _accountRepository, _unitOfWork, _currentUser, _idEncryption, _partyReadService);

        var command = new CreateContactCommand(
            PersonPartyId: personPartyId.ToString(),
            PrimaryAccountId: invalidAccountId.ToString()
        );

        var result = await handler.Handle(command, CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be("CRM_ACCOUNT_NOT_FOUND");
    }

    [Fact]
    public async Task CreateContact_DuplicatePersonParty_ReturnsConflict()
    {
        var personPartyId = Guid.NewGuid();
        _contactRepository.GetByPersonPartyIdAsync(personPartyId, Arg.Any<CancellationToken>())
            .Returns(new CrmContactPartyRef { Id = Guid.NewGuid(), TenantId = _tenantId, PersonPartyId = personPartyId, IsDeleted = false });

        var handler = new CreateContactCommandHandler(
            _contactRepository, _accountRepository, _unitOfWork, _currentUser, _idEncryption, _partyReadService);

        var command = new CreateContactCommand(PersonPartyId: personPartyId.ToString());
        var result = await handler.Handle(command, CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be("CRM_CONTACT_ALREADY_EXISTS");
    }

    [Fact]
    public async Task UpdateContact_ValidRequest_UpdatesContactAndAdvancesRowVersion()
    {
        var contactId = Guid.NewGuid();
        var personPartyId = Guid.NewGuid();
        var existing = new CrmContactPartyRef
        {
            Id = contactId,
            TenantId = _tenantId,
            PersonPartyId = personPartyId,
            JobTitleSnapshot = "Specialist",
            RowVersion = new byte[] { 4, 5, 6 }
        };

        _contactRepository.GetByIdWithTrackingAsync(contactId, Arg.Any<CancellationToken>()).Returns(existing);

        var handler = new UpdateContactCommandHandler(
            _contactRepository, _accountRepository, _unitOfWork, _visibilityPolicy, _currentUser, _idEncryption, _partyReadService);

        var command = new UpdateContactCommand(
            Id: contactId.ToString(),
            JobTitleSnapshot: "Senior Director",
            DepartmentName: "Executive",
            ExpectedRowVersion: Convert.ToBase64String(new byte[] { 4, 5, 6 })
        );

        var result = await handler.Handle(command, CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        existing.JobTitleSnapshot.Should().Be("Senior Director");
        existing.DepartmentName.Should().Be("Executive");
        existing.RowVersion.Should().NotEqual(new byte[] { 4, 5, 6 });

        _contactRepository.Received(1).Update(existing);
        await _unitOfWork.SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task GetContactById_ReturnsContactContextWithPrimaryAccountAndOpportunities()
    {
        var contactId = Guid.NewGuid();
        var personPartyId = Guid.NewGuid();
        var accountId = Guid.NewGuid();

        var contact = new CrmContactPartyRef
        {
            Id = contactId,
            TenantId = _tenantId,
            PersonPartyId = personPartyId,
            PrimaryAccountId = accountId,
            JobTitleSnapshot = "Managing Director"
        };

        _contactRepository.GetByIdAsync(contactId, Arg.Any<CancellationToken>()).Returns(contact);
        _partyReadService.GetPartySummaryAsync(personPartyId, Arg.Any<CancellationToken>())
            .Returns(new CrmPartyMaskedSummaryDto(personPartyId, "Ziad Bahaa", "زياد بهاء", "PERSON", true));

        var account = new CrmAccountPartyRef { Id = accountId, TenantId = _tenantId, PartyId = Guid.NewGuid() };
        _accountRepository.GetByIdAsync(accountId, Arg.Any<CancellationToken>()).Returns(account);
        _partyReadService.GetPartySummaryAsync(account.PartyId, Arg.Any<CancellationToken>())
            .Returns(new CrmPartyMaskedSummaryDto(account.PartyId, "Global Telecom Corp", "شركة الاتصالات الدولية", "ORGANIZATION", true));

        var oppId = Guid.NewGuid();
        var opps = new List<CrmOpportunity>
        {
            new() { Id = oppId, TenantId = _tenantId, AccountId = accountId, Title = "Telecom Kit Sponsorship", StageKey = "default.discovery", Status = OpportunityStatus.Open, EstimatedAmount = 750000m, CurrencyCode = "USD" }
        };
        _opportunityRepository.GetPagedAsync(1, 50, Arg.Any<Expression<Func<CrmOpportunity, bool>>>(), ct: Arg.Any<CancellationToken>())
            .Returns((opps, 1));

        var handler = new GetContactByIdQueryHandler(
            _contactRepository, _accountRepository, _opportunityRepository, _visibilityPolicy,
            _currentUser, _idEncryption, _partyReadService, _restrictedFieldsResolver);

        var query = new GetContactByIdQuery(contactId.ToString());
        var result = await handler.Handle(query, CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.Should().NotBeNull();
        result.Value.PersonLegalNameEn.Should().Be("Ziad Bahaa");
        result.Value.PrimaryAccountNameEn.Should().Be("Global Telecom Corp");
        result.Value.Opportunities.Should().HaveCount(1);
        result.Value.Opportunities[0].Title.Should().Be("Telecom Kit Sponsorship");
    }

    [Fact]
    public void CreateContactValidator_EmptyPersonPartyId_HasValidationError()
    {
        var validator = new CreateContactCommandValidator();
        var command = new CreateContactCommand(PersonPartyId: "");

        var result = validator.TestValidate(command);
        result.ShouldHaveValidationErrorFor(x => x.PersonPartyId);
    }

    [Fact]
    public async Task UpdateContact_ConcurrencyConflict_ReturnsConflict()
    {
        var contactId = Guid.NewGuid();
        var existing = new CrmContactPartyRef
        {
            Id = contactId,
            TenantId = _tenantId,
            RowVersion = new byte[] { 4, 5, 6 }
        };

        _contactRepository.GetByIdWithTrackingAsync(contactId, Arg.Any<CancellationToken>()).Returns(existing);

        var handler = new UpdateContactCommandHandler(
            _contactRepository, _accountRepository, _unitOfWork, _visibilityPolicy, _currentUser, _idEncryption, _partyReadService);

        // Client presents stale token { 9, 9, 9 }
        var command = new UpdateContactCommand(
            Id: contactId.ToString(),
            JobTitleSnapshot: "Senior Director",
            ExpectedRowVersion: Convert.ToBase64String(new byte[] { 9, 9, 9 })
        );

        var result = await handler.Handle(command, CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be("CRM_CONCURRENCY_CONFLICT");
    }

    [Fact]
    public void AccountCommands_ShouldImplement_ICommand_And_IRequireFeature()
    {
        var createCommand = new CreateAccountCommand("party-1");
        createCommand.Should().BeAssignableTo<ICommand<CrmAccountDto>>();
        createCommand.Should().BeAssignableTo<IRequireFeature>();
        createCommand.RequiredFeatureName.Should().Be("CRM.Enabled");

        var updateCommand = new UpdateAccountCommand("acc-1");
        updateCommand.Should().BeAssignableTo<ICommand<CrmAccountDto>>();
        updateCommand.Should().BeAssignableTo<IRequireFeature>();
        updateCommand.RequiredFeatureName.Should().Be("CRM.Enabled");
    }

    [Fact]
    public void ContactCommands_ShouldImplement_ICommand_And_IRequireFeature()
    {
        var createCommand = new CreateContactCommand("party-2");
        createCommand.Should().BeAssignableTo<ICommand<CrmContactDto>>();
        createCommand.Should().BeAssignableTo<IRequireFeature>();
        createCommand.RequiredFeatureName.Should().Be("CRM.Enabled");

        var updateCommand = new UpdateContactCommand("contact-1");
        updateCommand.Should().BeAssignableTo<ICommand<CrmContactDto>>();
        updateCommand.Should().BeAssignableTo<IRequireFeature>();
        updateCommand.RequiredFeatureName.Should().Be("CRM.Enabled");
    }

    [Fact]
    public void AssignLeadOwnerCommand_ShouldImplement_IHasRestrictableFields()
    {
        var command = new AssignLeadOwnerCommand("lead-1", "user-1");
        command.Should().BeAssignableTo<IHasRestrictableFields>();
        command.RestrictableResource.Should().Be("crm.leads");
    }

    [Fact]
    public void SalesActivities_CommandsAndQueries_ShouldRequireActivitiesFeature()
    {
        var query = new GetSalesActivitiesQuery();
        query.Should().BeAssignableTo<IRequireFeature>();
        query.RequiredFeatureName.Should().Be("CRM.Activities.Enabled");

        var createCmd = new CreateSalesActivityCommand(
            ActivityKind: "Note",
            Summary: "Follow-up notes"
        );
        createCmd.Should().BeAssignableTo<IRequireFeature>();
        createCmd.RequiredFeatureName.Should().Be("CRM.Activities.Enabled");

        var followUpCmd = new CreateActivityFollowUpCommand(
            ActivityId: "act-1",
            Title: "Follow-up",
            Description: null,
            AssigneeUserId: "user-1",
            DueAtUtc: DateTime.UtcNow.AddDays(2)
        );
        followUpCmd.Should().BeAssignableTo<IRequireFeature>();
        followUpCmd.RequiredFeatureName.Should().Be("CRM.Activities.Enabled");
    }
}
