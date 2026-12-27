using System.Linq.Expressions;
using AstraFlow.Assertions;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Abstractions.Crm;
using Core.Application.Common;
using CRM.Application.Abstractions;
using CRM.Application.Authorization;
using CRM.Application.Commands.Accounts;
using CRM.Application.Commands.Activities;
using CRM.Application.Commands.Contacts;
using CRM.Application.Commands.Leads;
using CRM.Application.DTOs.Accounts;
using CRM.Application.DTOs.Contacts;
using CRM.Application.Queries.Accounts;
using CRM.Application.Queries.Activities;
using CRM.Application.Queries.Contacts;
using CRM.Domain.Entities;
using CRM.Domain.Enums;
using CRM.Domain.Interfaces;
using FluentValidation.TestHelper;
using NSubstitute;
using Xunit;

namespace CRM.Application.Tests;

/// <summary>
/// Unit tests for SCRIPE-735 (Accounts 360) and SCRIPE-736 (Contacts Context with Contacts integration):
/// Covers creation, update, concurrency checks, visibility scoping, validation, and Contacts enrichment.
/// </summary>
public class CrmAccountsAndContactsTests
{
    private readonly Guid _tenantId = Guid.NewGuid();
    private readonly Guid _userId = Guid.NewGuid();
    private readonly ICurrentUser _currentUser;
    private readonly IIdEncryptionService _idEncryption;
    private readonly ICRMUnitOfWork _unitOfWork;
    private readonly ICrmContactDirectoryReadService _contactReadService;
    private readonly ICrmRecordVisibilityPolicy _visibilityPolicy;
    private readonly IRestrictedFieldsResolver _restrictedFieldsResolver;

    private readonly ICrmAccountContactRefRepository _accountRepository;
    private readonly ICrmPersonContactRefRepository _contactRepository;
    private readonly ICrmOpportunityRepository _opportunityRepository;

    public CrmAccountsAndContactsTests()
    {
        _currentUser = Substitute.For<ICurrentUser>();
        _currentUser.EffectiveTenantId.Returns(_tenantId);
        _currentUser.Id.Returns(_userId);
        _currentUser.IsAuthenticated.Returns(true);
        _currentUser.HasPermission("crm.accounts.read").Returns(true);
        _currentUser.HasPermission("crm.accounts.create").Returns(true);
        _currentUser.HasPermission("crm.accounts.update").Returns(true);
        _currentUser.HasPermission("crm.contacts.read").Returns(true);
        _currentUser.HasPermission("crm.contacts.create").Returns(true);
        _currentUser.HasPermission("crm.contacts.update").Returns(true);
        _currentUser.HasPermission("crm.leads.read").Returns(true);
        _currentUser.HasPermission("crm.leads.update").Returns(true);
        _currentUser.HasPermission("crm.opportunities.read").Returns(true);

        _idEncryption = Substitute.For<IIdEncryptionService>();
        _idEncryption
            .TryDecrypt(Arg.Any<string>())
            .Returns(callInfo =>
            {
                var str = callInfo.Arg<string>();
                return Guid.TryParse(str, out var g) ? g : null;
            });
        _idEncryption
            .Encrypt(Arg.Any<Guid>())
            .Returns(callInfo => callInfo.Arg<Guid>().ToString("N"));

        _unitOfWork = Substitute.For<ICRMUnitOfWork>();
        _contactReadService = Substitute.For<ICrmContactDirectoryReadService>();
        _visibilityPolicy = Substitute.For<ICrmRecordVisibilityPolicy>();
        _restrictedFieldsResolver = Substitute.For<IRestrictedFieldsResolver>();
        _restrictedFieldsResolver
            .GetRestrictedFieldsAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(new HashSet<string>());

        _visibilityPolicy
            .ResolveActiveGrantsAsync(
                Arg.Any<Guid>(),
                Arg.Any<Guid>(),
                Arg.Any<DateTime>(),
                Arg.Any<CrmGrantEntityType?>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(CrmActiveGrants.Empty);

        _visibilityPolicy
            .IsVisible(
                Arg.Any<CrmAccountContactRef>(),
                Arg.Any<Guid>(),
                Arg.Any<Guid>(),
                Arg.Any<IReadOnlyList<Guid>>(),
                Arg.Any<CrmActiveGrants>()
            )
            .Returns(true);

        _visibilityPolicy
            .IsVisible(
                Arg.Any<CrmPersonContactRef>(),
                Arg.Any<Guid>(),
                Arg.Any<Guid>(),
                Arg.Any<IReadOnlyList<Guid>>(),
                Arg.Any<CrmActiveGrants>()
            )
            .Returns(true);

        _accountRepository = Substitute.For<ICrmAccountContactRefRepository>();
        _contactRepository = Substitute.For<ICrmPersonContactRefRepository>();
        _opportunityRepository = Substitute.For<ICrmOpportunityRepository>();
    }

    // ═════════════════════════════════════════════════════════════════════════
    // 1. ACCOUNTS (SCRIPE-735)
    // ═════════════════════════════════════════════════════════════════════════

    [Fact]
    public async Task CreateAccount_ValidRequest_CreatesAccountSuccessfully()
    {
        var canonicalContactId = Guid.NewGuid();
        var handler = new CreateAccountCommandHandler(
            _accountRepository,
            _unitOfWork,
            _currentUser,
            _idEncryption,
            _contactReadService
        );

        _contactReadService
            .GetContactSummaryAsync(canonicalContactId, Arg.Any<CancellationToken>())
            .Returns(
                new CrmContactMaskedSummaryDto(
                    canonicalContactId,
                    "Acme Corp",
                    "شركة أكمي",
                    "ORGANIZATION",
                    true
                )
            );

        var command = new CreateAccountCommand(
            CanonicalContactId: canonicalContactId.ToString(),
            CommercialTierCode: "Strategic",
            PreferredCurrencyCode: "EGP",
            CommercialNotes: "High-value key account"
        );

        var result = await handler.Handle(command, CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.Should().NotBeNull();
        result.Value.CommercialTierCode.Should().Be("Strategic");
        result.Value.PreferredCurrencyCode.Should().Be("EGP");
        result.Value.ContactLegalNameEn.Should().Be("Acme Corp");

        await _accountRepository
            .Received(1)
            .AddAsync(Arg.Any<CrmAccountContactRef>(), Arg.Any<CancellationToken>());
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task CreateAccount_MissingTenantContext_ReturnsForbidden()
    {
        _currentUser.EffectiveTenantId.Returns((Guid?)null);
        var handler = new CreateAccountCommandHandler(
            _accountRepository,
            _unitOfWork,
            _currentUser,
            _idEncryption,
            _contactReadService
        );

        var command = new CreateAccountCommand(CanonicalContactId: Guid.NewGuid().ToString());
        var result = await handler.Handle(command, CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be("CRM_TENANT_CONTEXT_REQUIRED");
    }

    [Fact]
    public async Task CreateAccount_DuplicateContact_ReturnsConflict()
    {
        var canonicalContactId = Guid.NewGuid();
        _accountRepository
            .GetByContactIdAsync(canonicalContactId, Arg.Any<CancellationToken>())
            .Returns(
                new CrmAccountContactRef
                {
                    Id = Guid.NewGuid(),
                    TenantId = _tenantId,
                    CanonicalContactId = canonicalContactId,
                    IsDeleted = false,
                }
            );

        var handler = new CreateAccountCommandHandler(
            _accountRepository,
            _unitOfWork,
            _currentUser,
            _idEncryption,
            _contactReadService
        );

        var command = new CreateAccountCommand(CanonicalContactId: canonicalContactId.ToString());
        var result = await handler.Handle(command, CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be("CRM_ACCOUNT_ALREADY_EXISTS");
    }

    [Fact]
    public async Task UpdateAccount_ValidRequest_UpdatesAndAdvancesRowVersion()
    {
        var accountId = Guid.NewGuid();
        var canonicalContactId = Guid.NewGuid();
        var existing = new CrmAccountContactRef
        {
            Id = accountId,
            TenantId = _tenantId,
            CanonicalContactId = canonicalContactId,
            CommercialTierCode = "Standard",
            PreferredCurrencyCode = "SAR",
            RowVersion = new byte[] { 1, 2, 3 },
        };

        _accountRepository
            .GetByIdWithTrackingAsync(accountId, Arg.Any<CancellationToken>())
            .Returns(existing);

        var handler = new UpdateAccountCommandHandler(
            _accountRepository,
            _unitOfWork,
            _visibilityPolicy,
            _currentUser,
            _idEncryption,
            _contactReadService
        );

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
        existing.RowVersion.Should().NotBeEquivalentTo(new byte[] { 1, 2, 3 });

        _accountRepository.Received(1).Update(existing);
        await _unitOfWork.SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task UpdateAccount_ConcurrencyConflict_ReturnsConflict()
    {
        var accountId = Guid.NewGuid();
        var existing = new CrmAccountContactRef
        {
            Id = accountId,
            TenantId = _tenantId,
            RowVersion = new byte[] { 1, 2, 3 },
        };

        _accountRepository
            .GetByIdWithTrackingAsync(accountId, Arg.Any<CancellationToken>())
            .Returns(existing);

        var handler = new UpdateAccountCommandHandler(
            _accountRepository,
            _unitOfWork,
            _visibilityPolicy,
            _currentUser,
            _idEncryption,
            _contactReadService
        );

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
        var canonicalContactId = Guid.NewGuid();
        var account = new CrmAccountContactRef
        {
            Id = accountId,
            TenantId = _tenantId,
            CanonicalContactId = canonicalContactId,
            CommercialTierCode = "KeyPartner",
            PreferredCurrencyCode = "AED",
        };

        _accountRepository.GetByIdAsync(accountId, Arg.Any<CancellationToken>()).Returns(account);
        _contactReadService
            .GetContactSummaryAsync(canonicalContactId, Arg.Any<CancellationToken>())
            .Returns(
                new CrmContactMaskedSummaryDto(
                    canonicalContactId,
                    "Emirates Group",
                    "مجموعة الإمارات",
                    "ORGANIZATION",
                    true
                )
            );

        // Mock 1 linked contact
        var contactId = Guid.NewGuid();
        var personContactId = Guid.NewGuid();
        var contacts = new List<CrmPersonContactRef>
        {
            new()
            {
                Id = contactId,
                TenantId = _tenantId,
                PrimaryAccountId = accountId,
                PersonContactId = personContactId,
                JobTitleSnapshot = "Commercial VP",
            },
        };
        _contactRepository
            .GetPagedAsync(
                1,
                100,
                Arg.Any<Expression<Func<CrmPersonContactRef, bool>>>(),
                ct: Arg.Any<CancellationToken>()
            )
            .Returns((contacts, 1));

        // Mock 1 linked opportunity
        var oppId = Guid.NewGuid();
        var opps = new List<CrmOpportunity>
        {
            new()
            {
                Id = oppId,
                TenantId = _tenantId,
                AccountId = accountId,
                Title = "Stadium Rights",
                StageKey = "default.proposal",
                StageLabelEnSnapshot = "Proposal",
                Status = OpportunityStatus.Open,
                EstimatedAmount = 500000m,
                CurrencyCode = "AED",
            },
        };
        _opportunityRepository
            .GetPagedAsync(
                1,
                100,
                Arg.Any<Expression<Func<CrmOpportunity, bool>>>(),
                ct: Arg.Any<CancellationToken>()
            )
            .Returns((opps, 1));

        var handler = new GetAccountByIdQueryHandler(
            _accountRepository,
            _contactRepository,
            _opportunityRepository,
            _visibilityPolicy,
            _currentUser,
            _idEncryption,
            _contactReadService,
            _restrictedFieldsResolver
        );

        var query = new GetAccountByIdQuery(accountId.ToString());
        var result = await handler.Handle(query, CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.Should().NotBeNull();
        result.Value.ContactLegalNameEn.Should().Be("Emirates Group");
        result.Value.Contacts.Should().HaveCount(1);
        result.Value.Contacts[0].JobTitle.Should().Be("Commercial VP");
        result.Value.Opportunities.Should().HaveCount(1);
        result.Value.Opportunities[0].Title.Should().Be("Stadium Rights");
        result.Value.Opportunities[0].EstimatedAmount.Should().Be(500000m);
    }

    [Fact]
    public void CreateAccountValidator_EmptyContactId_HasValidationError()
    {
        var validator = new CreateAccountCommandValidator();
        var command = new CreateAccountCommand(CanonicalContactId: "");

        var result = validator.TestValidate(command);
        result.ShouldHaveValidationErrorFor(x => x.CanonicalContactId);
    }

    // ═════════════════════════════════════════════════════════════════════════
    // 2. CONTACTS (SCRIPE-736)
    // ═════════════════════════════════════════════════════════════════════════

    [Fact]
    public async Task CreateContact_ValidRequest_CreatesContactSuccessfully()
    {
        var personContactId = Guid.NewGuid();
        var accountId = Guid.NewGuid();

        _accountRepository
            .GetByIdAsync(accountId, Arg.Any<CancellationToken>())
            .Returns(
                new CrmAccountContactRef
                {
                    Id = accountId,
                    TenantId = _tenantId,
                    IsDeleted = false,
                }
            );

        _contactReadService
            .GetContactSummaryAsync(personContactId, Arg.Any<CancellationToken>())
            .Returns(
                new CrmContactMaskedSummaryDto(
                    personContactId,
                    "Hany Ramzy",
                    "هاني رمزي",
                    "PERSON",
                    true
                )
            );

        var handler = new CreateContactCommandHandler(
            _contactRepository,
            _accountRepository,
            _unitOfWork,
            _currentUser,
            _idEncryption,
            _contactReadService
        );

        var command = new CreateContactCommand(
            PersonContactId: personContactId.ToString(),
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

        await _contactRepository
            .Received(1)
            .AddAsync(Arg.Any<CrmPersonContactRef>(), Arg.Any<CancellationToken>());
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task CreateContact_InvalidPrimaryAccount_ReturnsNotFound()
    {
        var personContactId = Guid.NewGuid();
        var invalidAccountId = Guid.NewGuid();

        _accountRepository
            .GetByIdAsync(invalidAccountId, Arg.Any<CancellationToken>())
            .Returns((CrmAccountContactRef?)null);

        var handler = new CreateContactCommandHandler(
            _contactRepository,
            _accountRepository,
            _unitOfWork,
            _currentUser,
            _idEncryption,
            _contactReadService
        );

        var command = new CreateContactCommand(
            PersonContactId: personContactId.ToString(),
            PrimaryAccountId: invalidAccountId.ToString()
        );

        var result = await handler.Handle(command, CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be("CRM_ACCOUNT_NOT_FOUND");
    }

    [Fact]
    public async Task CreateContact_DuplicatePersonContact_ReturnsConflict()
    {
        var personContactId = Guid.NewGuid();
        _contactRepository
            .GetByPersonContactIdAsync(personContactId, Arg.Any<CancellationToken>())
            .Returns(
                new CrmPersonContactRef
                {
                    Id = Guid.NewGuid(),
                    TenantId = _tenantId,
                    PersonContactId = personContactId,
                    IsDeleted = false,
                }
            );

        var handler = new CreateContactCommandHandler(
            _contactRepository,
            _accountRepository,
            _unitOfWork,
            _currentUser,
            _idEncryption,
            _contactReadService
        );

        var command = new CreateContactCommand(PersonContactId: personContactId.ToString());
        var result = await handler.Handle(command, CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be("CRM_CONTACT_ALREADY_EXISTS");
    }

    [Fact]
    public async Task UpdateContact_ValidRequest_UpdatesContactAndAdvancesRowVersion()
    {
        var contactId = Guid.NewGuid();
        var personContactId = Guid.NewGuid();
        var existing = new CrmPersonContactRef
        {
            Id = contactId,
            TenantId = _tenantId,
            PersonContactId = personContactId,
            JobTitleSnapshot = "Specialist",
            RowVersion = new byte[] { 4, 5, 6 },
        };

        _contactRepository
            .GetByIdWithTrackingAsync(contactId, Arg.Any<CancellationToken>())
            .Returns(existing);

        var handler = new UpdateContactCommandHandler(
            _contactRepository,
            _accountRepository,
            _unitOfWork,
            _visibilityPolicy,
            _currentUser,
            _idEncryption,
            _contactReadService
        );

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
        existing.RowVersion.Should().NotBeEquivalentTo(new byte[] { 4, 5, 6 });

        _contactRepository.Received(1).Update(existing);
        await _unitOfWork.SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task GetContactById_ReturnsContactContextWithPrimaryAccountAndOpportunities()
    {
        var contactId = Guid.NewGuid();
        var personContactId = Guid.NewGuid();
        var accountId = Guid.NewGuid();

        var contact = new CrmPersonContactRef
        {
            Id = contactId,
            TenantId = _tenantId,
            PersonContactId = personContactId,
            PrimaryAccountId = accountId,
            JobTitleSnapshot = "Managing Director",
        };

        _contactRepository.GetByIdAsync(contactId, Arg.Any<CancellationToken>()).Returns(contact);
        _contactReadService
            .GetContactSummaryAsync(personContactId, Arg.Any<CancellationToken>())
            .Returns(
                new CrmContactMaskedSummaryDto(
                    personContactId,
                    "Ziad Bahaa",
                    "زياد بهاء",
                    "PERSON",
                    true
                )
            );

        var account = new CrmAccountContactRef
        {
            Id = accountId,
            TenantId = _tenantId,
            CanonicalContactId = Guid.NewGuid(),
        };
        _accountRepository.GetByIdAsync(accountId, Arg.Any<CancellationToken>()).Returns(account);
        _contactReadService
            .GetContactSummaryAsync(account.CanonicalContactId, Arg.Any<CancellationToken>())
            .Returns(
                new CrmContactMaskedSummaryDto(
                    account.CanonicalContactId,
                    "Global Telecom Corp",
                    "شركة الاتصالات الدولية",
                    "ORGANIZATION",
                    true
                )
            );

        var oppId = Guid.NewGuid();
        var opps = new List<CrmOpportunity>
        {
            new()
            {
                Id = oppId,
                TenantId = _tenantId,
                AccountId = accountId,
                Title = "Telecom Kit Sponsorship",
                StageKey = "default.discovery",
                Status = OpportunityStatus.Open,
                EstimatedAmount = 750000m,
                CurrencyCode = "USD",
            },
        };
        _opportunityRepository
            .GetPagedAsync(
                1,
                50,
                Arg.Any<Expression<Func<CrmOpportunity, bool>>>(),
                ct: Arg.Any<CancellationToken>()
            )
            .Returns((opps, 1));

        var handler = new GetContactByIdQueryHandler(
            _contactRepository,
            _accountRepository,
            _opportunityRepository,
            _visibilityPolicy,
            _currentUser,
            _idEncryption,
            _contactReadService,
            _restrictedFieldsResolver
        );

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
    public void CreateContactValidator_EmptyPersonContactId_HasValidationError()
    {
        var validator = new CreateContactCommandValidator();
        var command = new CreateContactCommand(PersonContactId: "");

        var result = validator.TestValidate(command);
        result.ShouldHaveValidationErrorFor(x => x.PersonContactId);
    }

    [Fact]
    public async Task UpdateContact_ConcurrencyConflict_ReturnsConflict()
    {
        var contactId = Guid.NewGuid();
        var existing = new CrmPersonContactRef
        {
            Id = contactId,
            TenantId = _tenantId,
            RowVersion = new byte[] { 4, 5, 6 },
        };

        _contactRepository
            .GetByIdWithTrackingAsync(contactId, Arg.Any<CancellationToken>())
            .Returns(existing);

        var handler = new UpdateContactCommandHandler(
            _contactRepository,
            _accountRepository,
            _unitOfWork,
            _visibilityPolicy,
            _currentUser,
            _idEncryption,
            _contactReadService
        );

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
        var createCommand = new CreateAccountCommand("contact-1");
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
        var createCommand = new CreateContactCommand("contact-2");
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

    [Fact]
    public async Task CreateAccount_WithIdempotencyReplay_ReturnsCachedDtoWithIsReplayTrue()
    {
        var canonicalContactId = Guid.NewGuid();
        var idempotencyStore = Substitute.For<ICrmIdempotencyStore>();
        CrmIdempotencyReceipt? storedReceipt = null;
        CrmAccountContactRef? storedAccount = null;

        _accountRepository
            .When(r => r.AddAsync(Arg.Any<CrmAccountContactRef>(), Arg.Any<CancellationToken>()))
            .Do(ci => storedAccount = ci.Arg<CrmAccountContactRef>());
        _accountRepository
            .GetByIdAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>())
            .Returns(_ => storedAccount);

        idempotencyStore
            .When(s => s.AddReceipt(Arg.Any<CrmIdempotencyReceipt>()))
            .Do(ci => storedReceipt = ci.Arg<CrmIdempotencyReceipt>());
        idempotencyStore
            .GetReceiptAsync(
                _tenantId,
                "crm.accounts.create",
                Arg.Any<string>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(_ => storedReceipt);

        _contactReadService
            .GetContactSummaryAsync(canonicalContactId, Arg.Any<CancellationToken>())
            .Returns(
                new CrmContactMaskedSummaryDto(
                    canonicalContactId,
                    "Acme Corp",
                    "شركة أكمي",
                    "ORGANIZATION",
                    true
                )
            );

        var handler = new CreateAccountCommandHandler(
            _accountRepository,
            _unitOfWork,
            _currentUser,
            _idEncryption,
            _contactReadService,
            idempotencyStore
        );

        var command = new CreateAccountCommand(
            CanonicalContactId: canonicalContactId.ToString(),
            CommercialTierCode: "Strategic",
            PreferredCurrencyCode: "EGP",
            CommercialNotes: "Idempotent test",
            IdempotencyKey: "idem-account-create-001"
        );

        var first = await handler.Handle(command, CancellationToken.None);
        first.IsSuccess.Should().BeTrue();
        first.Value.IsReplay.Should().BeFalse();

        var second = await handler.Handle(command, CancellationToken.None);
        second.IsSuccess.Should().BeTrue();
        second.Value.IsReplay.Should().BeTrue();
        second.Value.Id.Should().Be(first.Value.Id);

        var mismatched = command with { CommercialTierCode = "Standard" };
        var mismatchResult = await handler.Handle(mismatched, CancellationToken.None);
        mismatchResult.IsSuccess.Should().BeFalse();
        mismatchResult.Error.Code.Should().Be("CRM_IDEMPOTENCY_KEY_PAYLOAD_MISMATCH");
    }

    [Fact]
    public async Task CreateContact_WithIdempotencyReplay_ReturnsCachedDtoWithIsReplayTrue()
    {
        var personContactId = Guid.NewGuid();
        var idempotencyStore = Substitute.For<ICrmIdempotencyStore>();
        CrmIdempotencyReceipt? storedReceipt = null;
        CrmPersonContactRef? storedContact = null;

        _contactRepository
            .When(r => r.AddAsync(Arg.Any<CrmPersonContactRef>(), Arg.Any<CancellationToken>()))
            .Do(ci => storedContact = ci.Arg<CrmPersonContactRef>());
        _contactRepository
            .GetByIdAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>())
            .Returns(_ => storedContact);

        idempotencyStore
            .When(s => s.AddReceipt(Arg.Any<CrmIdempotencyReceipt>()))
            .Do(ci => storedReceipt = ci.Arg<CrmIdempotencyReceipt>());
        idempotencyStore
            .GetReceiptAsync(
                _tenantId,
                "crm.contacts.create",
                Arg.Any<string>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(_ => storedReceipt);

        _contactReadService
            .GetContactSummaryAsync(personContactId, Arg.Any<CancellationToken>())
            .Returns(
                new CrmContactMaskedSummaryDto(
                    personContactId,
                    "Hany Ramzy",
                    "هاني رمزي",
                    "PERSON",
                    true
                )
            );

        var handler = new CreateContactCommandHandler(
            _contactRepository,
            _accountRepository,
            _unitOfWork,
            _currentUser,
            _idEncryption,
            _contactReadService,
            idempotencyStore
        );

        var command = new CreateContactCommand(
            PersonContactId: personContactId.ToString(),
            JobTitleSnapshot: "VP Sales",
            IdempotencyKey: "idem-contact-create-001"
        );

        var first = await handler.Handle(command, CancellationToken.None);
        first.IsSuccess.Should().BeTrue();
        first.Value.IsReplay.Should().BeFalse();

        var second = await handler.Handle(command, CancellationToken.None);
        second.IsSuccess.Should().BeTrue();
        second.Value.IsReplay.Should().BeTrue();
        second.Value.Id.Should().Be(first.Value.Id);

        var mismatched = command with { JobTitleSnapshot = "CEO" };
        var mismatchResult = await handler.Handle(mismatched, CancellationToken.None);
        mismatchResult.IsSuccess.Should().BeFalse();
        mismatchResult.Error.Code.Should().Be("CRM_IDEMPOTENCY_KEY_PAYLOAD_MISMATCH");
    }

    [Fact]
    public async Task CreateAccount_WithInlineOrganizationName_EnsuresOrganizationContactAndContactPoints()
    {
        var ensuredContactId = Guid.NewGuid();
        var contactWriteFacade = Substitute.For<ICrmContactDirectoryWriteFacade>();
        contactWriteFacade
            .EnsureOrganizationContactAsync(
                "Zamalek Sporting Club",
                "نادي الزمالك",
                Arg.Any<CancellationToken>()
            )
            .Returns(ensuredContactId);

        var handler = new CreateAccountCommandHandler(
            _accountRepository,
            _unitOfWork,
            _currentUser,
            _idEncryption,
            _contactReadService,
            idempotencyStore: null,
            visibilityPolicy: null,
            contactWriteFacade: contactWriteFacade
        );

        var command = new CreateAccountCommand(
            CanonicalContactId: null,
            CommercialTierCode: "Enterprise",
            PreferredCurrencyCode: "EGP",
            CommercialNotes: "Inline org creation",
            OrganizationNameEn: "Zamalek Sporting Club",
            OrganizationNameAr: "نادي الزمالك",
            Email: "partnerships@zamalek.sc",
            Phone: "+201000000001"
        );

        var result = await handler.Handle(command, CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.ContactLegalNameEn.Should().Be("Zamalek Sporting Club");
        await contactWriteFacade
            .Received(1)
            .EnsureOrganizationContactAsync(
                "Zamalek Sporting Club",
                "نادي الزمالك",
                Arg.Any<CancellationToken>()
            );
        await contactWriteFacade
            .Received(1)
            .EnsureContactPointAsync(
                ensuredContactId,
                "Email",
                "partnerships@zamalek.sc",
                true,
                Arg.Any<CancellationToken>()
            );
        await contactWriteFacade
            .Received(1)
            .EnsureContactPointAsync(
                ensuredContactId,
                "Phone",
                "+201000000001",
                true,
                Arg.Any<CancellationToken>()
            );
    }

    [Fact]
    public async Task CreateContact_WithInlinePersonNameAndPrimaryAccount_EnsuresPersonContactAndRelationship()
    {
        var ensuredPersonId = Guid.NewGuid();
        var accountId = Guid.NewGuid();
        var accountContactId = Guid.NewGuid();

        _accountRepository
            .GetByIdAsync(accountId, Arg.Any<CancellationToken>())
            .Returns(
                new CrmAccountContactRef
                {
                    Id = accountId,
                    TenantId = _tenantId,
                    CanonicalContactId = accountContactId,
                    ContactTypeSnapshot = ContactTypeSnapshot.Organization,
                    OwnerUserId = _userId,
                }
            );

        var contactWriteFacade = Substitute.For<ICrmContactDirectoryWriteFacade>();
        contactWriteFacade
            .EnsurePersonContactAsync("Tarek Selim", "طارق سليم", Arg.Any<CancellationToken>())
            .Returns(ensuredPersonId);

        var handler = new CreateContactCommandHandler(
            _contactRepository,
            _accountRepository,
            _unitOfWork,
            _currentUser,
            _idEncryption,
            _contactReadService,
            idempotencyStore: null,
            visibilityPolicy: null,
            contactWriteFacade: contactWriteFacade
        );

        var command = new CreateContactCommand(
            PersonContactId: null,
            PrimaryAccountId: accountId.ToString(),
            JobTitleSnapshot: "Sporting Director",
            DepartmentName: "Football",
            FullNameEn: "Tarek Selim",
            FullNameAr: "طارق سليم",
            Email: "tarek@ahly.com",
            Phone: "+201222222222"
        );

        var result = await handler.Handle(command, CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.PersonLegalNameEn.Should().Be("Tarek Selim");
        await contactWriteFacade
            .Received(1)
            .EnsurePersonContactAsync("Tarek Selim", "طارق سليم", Arg.Any<CancellationToken>());
        await contactWriteFacade
            .Received(1)
            .EnsureRelationshipAsync(
                accountContactId,
                ensuredPersonId,
                "PrimaryContact",
                Arg.Any<CancellationToken>()
            );
    }

    [Fact]
    public async Task LookupCandidateContacts_FiltersByCanonicalContactKindAndEncryptsContactIds()
    {
        var orgContactId = Guid.NewGuid();
        var personContactId = Guid.NewGuid();

        _contactReadService
            .FindCandidateContactsAsync(
                "Ahly",
                CrmContactDirectoryReadPurpose.AccountDirectoryAndDetail,
                "Organization",
                true,
                true,
                Arg.Any<CancellationToken>()
            )
            .Returns(
                new List<CrmContactMaskedSummaryDto>
                {
                    new(orgContactId, "Al-Ahly Sporting Club", "النادي الأهلي", "Organization", true),
                    new(personContactId, "Ahly Delegate", null, "Person", true),
                }
            );

        var handler = new CRM.Application.Queries.Accounts.LookupCandidateContactsQueryHandler(
            _contactReadService,
            _currentUser,
            _idEncryption
        );

        var result = await handler.Handle(
            new CRM.Application.Queries.Accounts.LookupCandidateContactsQuery(
                "Ahly",
                "Organization"
            ),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
        result.Value.Should().HaveCount(1);
        result.Value[0].CanonicalContactId.Should().Be(_idEncryption.Encrypt(orgContactId));
        result.Value[0].LegalNameEn.Should().Be("Al-Ahly Sporting Club");
        result.Value[0].CanonicalContactKind.Should().Be("Organization");
    }

    [Fact]
    public async Task CreateAccount_WhenConcurrentDbUpdateExceptionRace_RecoversWinningReceiptAndUpdatesReplayOnce()
    {
        var canonicalContactId = Guid.NewGuid();
        var winningAccountId = Guid.NewGuid();
        var winningReceiptId = Guid.NewGuid();
        var idempotencyStore = Substitute.For<ICrmIdempotencyStore>();

        _contactReadService
            .GetContactSummaryAsync(canonicalContactId, Arg.Any<CancellationToken>())
            .Returns(
                new CrmContactMaskedSummaryDto(
                    canonicalContactId,
                    "Al-Ahly Sporting Club",
                    "النادي الأهلي",
                    "ORGANIZATION",
                    true
                )
            );

        var winningAccount = new CrmAccountContactRef
        {
            Id = winningAccountId,
            TenantId = _tenantId,
            CanonicalContactId = canonicalContactId,
            ContactTypeSnapshot = ContactTypeSnapshot.Organization,
            CommercialTierCode = "Enterprise",
            PreferredCurrencyCode = "USD",
            OwnerUserId = _userId,
            IsDeleted = false,
        };

        CrmIdempotencyReceipt? capturedReceipt = null;
        idempotencyStore
            .When(s => s.AddReceipt(Arg.Any<CrmIdempotencyReceipt>()))
            .Do(ci => capturedReceipt = ci.Arg<CrmIdempotencyReceipt>());

        var callCount = 0;
        idempotencyStore
            .GetReceiptAsync(
                _tenantId,
                "crm.accounts.create",
                Arg.Any<string>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(_ =>
            {
                callCount++;
                if (callCount == 1)
                    return null;

                return new CrmIdempotencyReceipt
                {
                    Id = winningReceiptId,
                    TenantId = _tenantId,
                    OperationKey = "crm.accounts.create",
                    IdempotencyKeyHash = capturedReceipt!.IdempotencyKeyHash,
                    PayloadHash = capturedReceipt.PayloadHash,
                    TargetEntityId = winningAccountId,
                    StatusCode = 201,
                    ResponsePayloadJson = capturedReceipt.ResponsePayloadJson,
                    ExpiresAtUtc = DateTime.UtcNow.AddHours(24),
                };
            });

        _accountRepository
            .GetByIdAsync(winningAccountId, Arg.Any<CancellationToken>())
            .Returns(winningAccount);
        _visibilityPolicy
            .CanViewRecordAsync(
                winningAccount,
                _tenantId,
                _userId,
                Arg.Any<IReadOnlyCollection<Guid>>(),
                Arg.Any<DateTime>(),
                Arg.Any<CrmGrantEntityType>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(true);

        _unitOfWork
            .SaveChangesAsync(Arg.Any<CancellationToken>())
            .Returns<int>(_ =>
                throw new Microsoft.EntityFrameworkCore.DbUpdateException(
                    "Concurrent unique constraint violation"
                )
            );

        var handler = new CreateAccountCommandHandler(
            _accountRepository,
            _unitOfWork,
            _currentUser,
            _idEncryption,
            _contactReadService,
            idempotencyStore,
            _visibilityPolicy
        );

        var command = new CreateAccountCommand(
            CanonicalContactId: canonicalContactId.ToString(),
            CommercialTierCode: "Enterprise",
            PreferredCurrencyCode: "USD",
            IdempotencyKey: "idem-account-race-001"
        );

        var result = await handler.Handle(command, CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.IsReplay.Should().BeTrue();
        result.Value.Id.Should().Be(_idEncryption.Encrypt(winningAccountId));
        idempotencyStore.Received(1).DiscardTrackedChangesAfterFailedSave();
        await idempotencyStore
            .Received(1)
            .UpdateReplayAsync(winningReceiptId, Arg.Any<DateTime>(), Arg.Any<CancellationToken>());
    }
}
