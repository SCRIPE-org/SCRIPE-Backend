using System.Linq.Expressions;
using System.Text.Json;
using AstraFlow.Assertions;
using Core.Application.Abstractions;
using Core.Application.Common;
using CRM.Application.Abstractions;
using CRM.Application.Authorization;
using CRM.Application.Commands.Leads;
using CRM.Application.DTOs.Leads;
using CRM.Application.Mapping;
using CRM.Application.Queries.Leads;
using CRM.Domain.Entities;
using CRM.Domain.Enums;
using CRM.Domain.Interfaces;
using CRM.Infrastructure.Services;
using FluentValidation.TestHelper;
using NSubstitute;
using Xunit;

namespace CRM.Application.Tests;

/// <summary>
/// Unit tests for SCRIPE-733 Lead Intake vertical slice:
/// Covers creation, D1=B identity validation, D4 owner assignment, idempotency replay/conflict,
/// optimistic concurrency, terminal status guard, search, and visibility boundaries.
/// </summary>
public class LeadIntakeTests
{
    private readonly Guid _tenantId = Guid.NewGuid();
    private readonly Guid _userId = Guid.NewGuid();
    private readonly Guid _teamId = Guid.NewGuid();
    private readonly ICurrentUser _currentUser;
    private readonly ICrmLeadRepository _leadRepository;
    private readonly ICRMUnitOfWork _unitOfWork;
    private readonly ICrmIdempotencyStore _idempotencyStore;
    private readonly ICrmRecordVisibilityPolicy _visibilityPolicy;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IRestrictedFieldsResolver _restrictedFieldsResolver;
    private readonly CreateLeadCommandValidator _createValidator;

    public LeadIntakeTests()
    {
        _currentUser = Substitute.For<ICurrentUser>();
        _currentUser.Id.Returns(_userId);
        _currentUser.EffectiveTenantId.Returns(_tenantId);
        _currentUser.IsAuthenticated.Returns(true);
        _currentUser.HasPermission("crm.leads.read").Returns(true);
        _currentUser.HasPermission("crm.leads.create").Returns(true);
        _currentUser.HasPermission("crm.leads.update").Returns(true);
        _currentUser.HasPermission("crm.leads.qualify").Returns(true);
        _currentUser.HasPermission("crm.leads.stage").Returns(true);
        _currentUser.HasPermission("crm.records.assign").Returns(true);

        _leadRepository = Substitute.For<ICrmLeadRepository>();
        _unitOfWork = Substitute.For<ICRMUnitOfWork>();
        _idempotencyStore = Substitute.For<ICrmIdempotencyStore>();
        _visibilityPolicy = Substitute.For<ICrmRecordVisibilityPolicy>();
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
            .CanViewRecordAsync(
                Arg.Any<CrmLead>(),
                Arg.Any<Guid>(),
                Arg.Any<Guid>(),
                Arg.Any<IReadOnlyCollection<Guid>>(),
                Arg.Any<DateTime>(),
                Arg.Any<CrmGrantEntityType?>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(true);

        _visibilityPolicy
            .BuildVisibilityPredicate<CrmLead>(
                Arg.Any<Guid>(),
                Arg.Any<Guid>(),
                Arg.Any<IReadOnlyCollection<Guid>>(),
                Arg.Any<CrmActiveGrants>()
            )
            .Returns(x => true);

        _idEncryption = Substitute.For<IIdEncryptionService>();
        _idEncryption.Encrypt(Arg.Any<Guid>()).Returns(ci => "enc_" + ci.Arg<Guid>().ToString("N"));
        _idEncryption
            .TryDecrypt(Arg.Any<string>())
            .Returns(ci =>
            {
                var input = ci.Arg<string>();
                if (string.IsNullOrEmpty(input))
                    return null;
                if (input.StartsWith("enc_") && Guid.TryParse(input[4..], out var g))
                    return g;
                if (Guid.TryParse(input, out var directGuid))
                    return directGuid;
                return null;
            });

        _restrictedFieldsResolver = Substitute.For<IRestrictedFieldsResolver>();
        _restrictedFieldsResolver
            .GetRestrictedFieldsAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(new HashSet<string>());

        _createValidator = new CreateLeadCommandValidator();
    }

    [Fact]
    public async Task CreateLead_WithCompanyOnly_ShouldSucceed_AndAssignCallerAsD4Owner()
    {
        // Arrange (D1=B rule: Company only is valid)
        var handler = new CreateLeadCommandHandler(
            _leadRepository,
            _unitOfWork,
            _idempotencyStore,
            _currentUser,
            _visibilityPolicy,
            _idEncryption,
            _restrictedFieldsResolver
        );

        var command = new CreateLeadCommand(
            Title: "Al-Hilal FC Lead",
            CompanyName: "Al-Hilal FC",
            Email: "info@alhilal.sa",
            EstimatedValue: 150000m,
            Currency: "SAR",
            AssignedTeamId: _teamId,
            IdempotencyKey: "idem-key-company-only"
        );

        // Act
        var result = await handler.Handle(command, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeTrue();
        result.Value.Should().NotBeNull();
        result.Value.Title.Should().Be("Al-Hilal FC Lead");
        result.Value.OwnerUserId.Should().Be("enc_" + _userId.ToString("N"));
        result.Value.OwnerTeamId.Should().Be("enc_" + _teamId.ToString("N"));
        result.Value.Status.Should().Be(LeadStatus.New);
        result.Value.EstimatedValue.Should().Be(150000m);
        result.Value.Currency.Should().Be("SAR");

        await _leadRepository
            .Received(1)
            .AddAsync(
                Arg.Is<CrmLead>(l =>
                    l.CompanyName == "Al-Hilal FC"
                    && l.OwnerUserId == _userId
                    && l.OwnerTeamId == _teamId
                    && l.TenantId == _tenantId
                ),
                Arg.Any<CancellationToken>()
            );

        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task CreateLead_WithContactOnly_ShouldSucceed()
    {
        // Arrange (D1=B rule: Contact only is valid)
        var handler = new CreateLeadCommandHandler(
            _leadRepository,
            _unitOfWork,
            _idempotencyStore,
            _currentUser,
            _visibilityPolicy,
            _idEncryption,
            _restrictedFieldsResolver
        );

        var command = new CreateLeadCommand(
            FirstName: "Sami",
            LastName: "Al-Jaber",
            Email: "sami@example.sa",
            IdempotencyKey: "idem-key-contact-only"
        );

        // Act
        var result = await handler.Handle(command, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeTrue();
        result.Value.FullName.Should().Be("Sami Al-Jaber");
    }

    [Fact]
    public async Task CreateLead_WithoutIdempotencyKey_ShouldReturnValidationError()
    {
        var handler = new CreateLeadCommandHandler(
            _leadRepository,
            _unitOfWork,
            _idempotencyStore,
            _currentUser,
            _visibilityPolicy,
            _idEncryption,
            _restrictedFieldsResolver
        );

        var command = new CreateLeadCommand(CompanyName: "Acme Corp");

        var result = await handler.Handle(command, CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be("CRM_IDEMPOTENCY_KEY_REQUIRED");
    }

    [Fact]
    public void CreateLeadValidator_WithoutCompanyAndWithoutContact_ShouldFailWithIdentityRequiredError()
    {
        // Arrange (D1=B violation: neither company nor contact supplied)
        var command = new CreateLeadCommand(Title: "Orphan Lead", Email: "orphan@example.com");

        // Act
        var validationResult = _createValidator.TestValidate(command);

        // Assert
        validationResult
            .ShouldHaveValidationErrorFor(x => x)
            .WithErrorCode("CRM_LEAD_IDENTITY_REQUIRED");
    }

    [Fact]
    public async Task CreateLead_WithoutTenantContext_ShouldReturnForbidden403()
    {
        // Arrange
        _currentUser.EffectiveTenantId.Returns((Guid?)null);
        var handler = new CreateLeadCommandHandler(
            _leadRepository,
            _unitOfWork,
            _idempotencyStore,
            _currentUser,
            _visibilityPolicy,
            _idEncryption,
            _restrictedFieldsResolver
        );

        var command = new CreateLeadCommand(CompanyName: "Acme Corp");

        // Act
        var result = await handler.Handle(command, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be("CRM_TENANT_CONTEXT_REQUIRED");
    }

    [Fact]
    public async Task CreateLead_WithoutAuthenticatedUser_ShouldReturnUnauthorized401()
    {
        // Arrange
        _currentUser.Id.Returns((Guid?)null);
        var handler = new CreateLeadCommandHandler(
            _leadRepository,
            _unitOfWork,
            _idempotencyStore,
            _currentUser,
            _visibilityPolicy,
            _idEncryption,
            _restrictedFieldsResolver
        );

        var command = new CreateLeadCommand(CompanyName: "Acme Corp");

        // Act
        var result = await handler.Handle(command, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be("NotAuthenticated");
    }

    [Fact]
    public async Task CreateLead_WithIdempotencyReplay_WithIdenticalPayload_ShouldReplayResult()
    {
        // Arrange
        var leadId = Guid.NewGuid();
        var existingLead = new CrmLead
        {
            Id = leadId,
            TenantId = _tenantId,
            OwnerUserId = _userId,
            CompanyName = "Riyadh Sports LLC",
            Status = LeadStatus.New,
        };

        var cachedDto = CrmLeadDtoMapper.MapToDto(
            existingLead,
            new HashSet<string>(),
            _idEncryption,
            isReplay: false
        );

        var command = new CreateLeadCommand(
            CompanyName: "Riyadh Sports LLC",
            IdempotencyKey: "idem-key-test-12345"
        );

        var expectedHash = ComputePayloadHash(command);

        var existingReceipt = new CrmIdempotencyReceipt
        {
            Id = Guid.NewGuid(),
            TenantId = _tenantId,
            OperationKey = "crm.leads.create",
            IdempotencyKeyHash = ComputeSha256(command.IdempotencyKey!),
            PayloadHash = expectedHash,
            TargetEntityId = leadId,
            ResponsePayloadJson = JsonSerializer.Serialize(cachedDto),
        };

        _idempotencyStore
            .GetReceiptAsync(
                _tenantId,
                "crm.leads.create",
                Arg.Any<string>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(existingReceipt);
        _leadRepository.GetByIdAsync(leadId, Arg.Any<CancellationToken>()).Returns(existingLead);

        var handler = new CreateLeadCommandHandler(
            _leadRepository,
            _unitOfWork,
            _idempotencyStore,
            _currentUser,
            _visibilityPolicy,
            _idEncryption,
            _restrictedFieldsResolver
        );

        // Act
        var result = await handler.Handle(command, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeTrue();
        result.Value.CompanyName.Should().Be("Riyadh Sports LLC");
        result.Value.IsReplay.Should().BeTrue();

        await _idempotencyStore
            .Received(1)
            .UpdateReplayAsync(
                existingReceipt.Id,
                Arg.Any<DateTime>(),
                Arg.Any<CancellationToken>()
            );
        await _leadRepository
            .DidNotReceive()
            .AddAsync(Arg.Any<CrmLead>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task CreateLead_WithIdempotencyReplay_WithMismatchedPayload_ShouldReturnConflict409()
    {
        // Arrange: Existing receipt has different payload hash
        var existingReceipt = new CrmIdempotencyReceipt
        {
            Id = Guid.NewGuid(),
            TenantId = _tenantId,
            OperationKey = "crm.leads.create",
            IdempotencyKeyHash = "somehash",
            PayloadHash = "DIFFERENT_HASH_VALUE",
            TargetEntityId = Guid.NewGuid(),
            ResponsePayloadJson = "{}",
        };

        _idempotencyStore
            .GetReceiptAsync(
                _tenantId,
                "crm.leads.create",
                Arg.Any<string>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(existingReceipt);

        var handler = new CreateLeadCommandHandler(
            _leadRepository,
            _unitOfWork,
            _idempotencyStore,
            _currentUser,
            _visibilityPolicy,
            _idEncryption,
            _restrictedFieldsResolver
        );

        var command = new CreateLeadCommand(
            CompanyName: "Different Company",
            IdempotencyKey: "idem-key-test-12345"
        );

        // Act
        var result = await handler.Handle(command, CancellationToken.None);

        // Assert: 409 conflict
        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be("CRM_IDEMPOTENCY_KEY_PAYLOAD_MISMATCH");
    }

    [Fact]
    public async Task CreateLead_WithIdempotencyReplay_WhenCallerCannotSeeRecord_ShouldReturnNotFound404()
    {
        // Arrange
        var leadId = Guid.NewGuid();
        var existingLead = new CrmLead
        {
            Id = leadId,
            TenantId = _tenantId,
            OwnerUserId = Guid.NewGuid(),
            CompanyName = "Confidential Corp",
        };

        var command = new CreateLeadCommand(
            CompanyName: "Confidential Corp",
            IdempotencyKey: "idem-key-test-12345"
        );

        var expectedHash = ComputePayloadHash(command);

        var existingReceipt = new CrmIdempotencyReceipt
        {
            Id = Guid.NewGuid(),
            TenantId = _tenantId,
            OperationKey = "crm.leads.create",
            IdempotencyKeyHash = ComputeSha256(command.IdempotencyKey!),
            PayloadHash = expectedHash,
            TargetEntityId = leadId,
            ResponsePayloadJson = "{}",
        };

        _idempotencyStore
            .GetReceiptAsync(
                _tenantId,
                "crm.leads.create",
                Arg.Any<string>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(existingReceipt);
        _leadRepository.GetByIdAsync(leadId, Arg.Any<CancellationToken>()).Returns(existingLead);

        // Visibility check refuses access:
        _visibilityPolicy
            .CanViewRecordAsync(
                existingLead,
                Arg.Any<Guid>(),
                _userId,
                Arg.Any<IReadOnlyCollection<Guid>>(),
                Arg.Any<DateTime>(),
                CrmGrantEntityType.Lead,
                Arg.Any<CancellationToken>()
            )
            .Returns(false);

        var handler = new CreateLeadCommandHandler(
            _leadRepository,
            _unitOfWork,
            _idempotencyStore,
            _currentUser,
            _visibilityPolicy,
            _idEncryption,
            _restrictedFieldsResolver
        );

        // Act
        var result = await handler.Handle(command, CancellationToken.None);

        // Assert: 404 to avoid enumeration / leakage of other callers' data
        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be("NotFound");
    }

    [Fact]
    public async Task UpdateLead_WithMatchingRowVersion_ShouldSucceed()
    {
        // Arrange
        var leadId = Guid.NewGuid();
        var rowVersion = new byte[] { 1, 2, 3, 4, 5, 6, 7, 8 };
        var lead = new CrmLead
        {
            Id = leadId,
            TenantId = _tenantId,
            OwnerUserId = _userId,
            CompanyName = "Old Company",
            Status = LeadStatus.New,
            RowVersion = rowVersion,
        };

        _leadRepository.GetByIdAsync(leadId, Arg.Any<CancellationToken>()).Returns(lead);

        var handler = new UpdateLeadCommandHandler(
            _leadRepository,
            _unitOfWork,
            _currentUser,
            _visibilityPolicy,
            _idEncryption,
            _restrictedFieldsResolver
        );

        var command = new UpdateLeadCommand(
            LeadId: "enc_" + leadId.ToString("N"),
            CompanyName: "Updated Company Name",
            ExpectedRowVersion: Convert.ToBase64String(rowVersion)
        );

        // Act
        var result = await handler.Handle(command, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeTrue();
        lead.CompanyName.Should().Be("Updated Company Name");
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task UpdateLead_WithStaleRowVersion_ShouldReturnConcurrencyConflict409()
    {
        // Arrange
        var leadId = Guid.NewGuid();
        var currentRowVersion = new byte[] { 1, 2, 3, 4, 5, 6, 7, 8 };
        var staleRowVersion = new byte[] { 8, 7, 6, 5, 4, 3, 2, 1 };
        var lead = new CrmLead
        {
            Id = leadId,
            TenantId = _tenantId,
            OwnerUserId = _userId,
            CompanyName = "Old Company",
            Status = LeadStatus.New,
            RowVersion = currentRowVersion,
        };

        _leadRepository.GetByIdAsync(leadId, Arg.Any<CancellationToken>()).Returns(lead);

        var handler = new UpdateLeadCommandHandler(
            _leadRepository,
            _unitOfWork,
            _currentUser,
            _visibilityPolicy,
            _idEncryption,
            _restrictedFieldsResolver
        );

        var command = new UpdateLeadCommand(
            LeadId: "enc_" + leadId.ToString("N"),
            CompanyName: "Updated Company",
            ExpectedRowVersion: Convert.ToBase64String(staleRowVersion)
        );

        // Act
        var result = await handler.Handle(command, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be("CRM_CONCURRENCY_CONFLICT");
    }

    [Fact]
    public async Task UpdateLead_WhenLeadIsTerminal_ShouldReturnConflict409()
    {
        // Arrange: Converted or Disqualified lead is terminal
        var leadId = Guid.NewGuid();
        var rowVersion = new byte[] { 1, 2, 3, 4, 5, 6, 7, 8 };
        var lead = new CrmLead
        {
            Id = leadId,
            TenantId = _tenantId,
            OwnerUserId = _userId,
            Status = LeadStatus.Converted,
            RowVersion = rowVersion,
        };

        _leadRepository.GetByIdAsync(leadId, Arg.Any<CancellationToken>()).Returns(lead);

        var handler = new UpdateLeadCommandHandler(
            _leadRepository,
            _unitOfWork,
            _currentUser,
            _visibilityPolicy,
            _idEncryption,
            _restrictedFieldsResolver
        );

        var command = new UpdateLeadCommand(
            LeadId: "enc_" + leadId.ToString("N"),
            CompanyName: "Updated Company",
            ExpectedRowVersion: Convert.ToBase64String(rowVersion)
        );

        // Act
        var result = await handler.Handle(command, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be("CRM_LEAD_ALREADY_TERMINAL");
    }

    [Fact]
    public async Task AssignLeadOwner_ShouldSucceed_AndAssignNewOwner()
    {
        // Arrange
        var leadId = Guid.NewGuid();
        var newOwnerId = Guid.NewGuid();
        var rowVersion = new byte[] { 1, 2, 3, 4, 5, 6, 7, 8 };
        var lead = new CrmLead
        {
            Id = leadId,
            TenantId = _tenantId,
            OwnerUserId = _userId,
            Status = LeadStatus.New,
            RowVersion = rowVersion,
        };

        _leadRepository.GetByIdAsync(leadId, Arg.Any<CancellationToken>()).Returns(lead);

        var handler = new AssignLeadOwnerCommandHandler(
            _leadRepository,
            _unitOfWork,
            _currentUser,
            _visibilityPolicy,
            _idEncryption,
            _restrictedFieldsResolver
        );

        var command = new AssignLeadOwnerCommand(
            LeadId: "enc_" + leadId.ToString("N"),
            OwnerUserId: "enc_" + newOwnerId.ToString("N"),
            ExpectedRowVersion: Convert.ToBase64String(rowVersion)
        );

        // Act
        var result = await handler.Handle(command, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeTrue();
        lead.OwnerUserId.Should().Be(newOwnerId);
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task GetLeadsQuery_ShouldReturnPagedRecordsPassingVisibilityFilter()
    {
        // Arrange
        var leadId = Guid.NewGuid();
        var myLead = new CrmLead
        {
            Id = leadId,
            TenantId = _tenantId,
            OwnerUserId = _userId,
            Title = "My Personal Lead",
            FirstName = "First",
            LastName = "Last",
            Status = LeadStatus.New,
        };

        _leadRepository
            .GetPagedAsync(
                1,
                20,
                Arg.Any<Expression<Func<CrmLead, bool>>>(),
                Arg.Any<string?>(),
                Arg.Any<LeadStatus?>(),
                Arg.Any<bool>(),
                Arg.Any<bool>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(((IReadOnlyList<CrmLead>)[myLead], 1));

        var handler = new GetLeadsQueryHandler(
            _leadRepository,
            _visibilityPolicy,
            _currentUser,
            _idEncryption,
            _restrictedFieldsResolver
        );

        var query = new GetLeadsQuery(Page: 1, PageSize: 20);

        // Act
        var result = await handler.Handle(query, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeTrue();
        result.Value.TotalCount.Should().Be(1);
        result.Value.Items.Should().ContainSingle(x => x.Id == "enc_" + leadId.ToString("N"));
    }

    [Fact]
    public async Task GetLeadById_WhenCallerAuthorized_ShouldReturnLeadDto()
    {
        // Arrange
        var leadId = Guid.NewGuid();
        var lead = new CrmLead
        {
            Id = leadId,
            TenantId = _tenantId,
            OwnerUserId = _userId,
            Title = "Accessible Lead",
            FirstName = "Sami",
            LastName = "Al-Jaber",
            Status = LeadStatus.New,
        };

        _leadRepository.GetByIdAsync(leadId, Arg.Any<CancellationToken>()).Returns(lead);

        var handler = new GetLeadByIdQueryHandler(
            _leadRepository,
            _visibilityPolicy,
            _currentUser,
            _idEncryption,
            _restrictedFieldsResolver
        );

        var query = new GetLeadByIdQuery("enc_" + leadId.ToString("N"));

        // Act
        var result = await handler.Handle(query, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeTrue();
        result.Value.Id.Should().Be("enc_" + leadId.ToString("N"));
        result.Value.FullName.Should().Be("Sami Al-Jaber");
    }

    [Fact]
    public async Task GetLeadById_WhenCallerNotAuthorized_ShouldReturnIndistinguishableNotFound()
    {
        // Arrange
        var otherUserId = Guid.NewGuid();
        var leadId = Guid.NewGuid();
        var inaccessibleLead = new CrmLead
        {
            Id = leadId,
            TenantId = _tenantId,
            OwnerUserId = otherUserId,
            Title = "Inaccessible Lead",
            FirstName = "Priv",
            LastName = "User",
            Status = LeadStatus.New,
        };

        _leadRepository
            .GetByIdAsync(leadId, Arg.Any<CancellationToken>())
            .Returns(inaccessibleLead);

        _visibilityPolicy
            .CanViewRecordAsync(
                inaccessibleLead,
                Arg.Any<Guid>(),
                _userId,
                Arg.Any<IReadOnlyCollection<Guid>>(),
                Arg.Any<DateTime>(),
                CrmGrantEntityType.Lead,
                Arg.Any<CancellationToken>()
            )
            .Returns(false);

        var handler = new GetLeadByIdQueryHandler(
            _leadRepository,
            _visibilityPolicy,
            _currentUser,
            _idEncryption,
            _restrictedFieldsResolver
        );

        var query = new GetLeadByIdQuery("enc_" + leadId.ToString("N"));

        // Act
        var result = await handler.Handle(query, CancellationToken.None);

        // Assert: 404 returned (not 403) to prevent intra-tenant enumeration
        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be("NotFound");
    }

    [Fact]
    public async Task UpdateLead_WithTargetStatusRollbackFromQualifiedToWorking_ShouldSucceed()
    {
        // Arrange
        var leadId = Guid.NewGuid();
        var rowVersion = new byte[] { 1, 2, 3, 4, 5, 6, 7, 8 };
        var lead = new CrmLead
        {
            Id = leadId,
            TenantId = _tenantId,
            OwnerUserId = _userId,
            CompanyName = "Riyadh Padel Arena",
            Status = LeadStatus.Qualified,
            RowVersion = rowVersion,
        };

        _leadRepository.GetByIdAsync(leadId, Arg.Any<CancellationToken>()).Returns(lead);

        var handler = new UpdateLeadCommandHandler(
            _leadRepository,
            _unitOfWork,
            _currentUser,
            _visibilityPolicy,
            _idEncryption,
            _restrictedFieldsResolver
        );

        var command = new UpdateLeadCommand(
            LeadId: "enc_" + leadId.ToString("N"),
            TargetStatus: LeadStatus.Working,
            ExpectedRowVersion: Convert.ToBase64String(rowVersion)
        );

        // Act
        var result = await handler.Handle(command, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeTrue();
        lead.Status.Should().Be(LeadStatus.Working);
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task UpdateLead_WithTargetStatusRollbackFromWorkingToNew_ShouldSucceed()
    {
        // Arrange
        var leadId = Guid.NewGuid();
        var rowVersion = new byte[] { 1, 2, 3, 4, 5, 6, 7, 8 };
        var lead = new CrmLead
        {
            Id = leadId,
            TenantId = _tenantId,
            OwnerUserId = _userId,
            CompanyName = "Jeddah Yacht Club",
            Status = LeadStatus.Working,
            RowVersion = rowVersion,
        };

        _leadRepository.GetByIdAsync(leadId, Arg.Any<CancellationToken>()).Returns(lead);

        var handler = new UpdateLeadCommandHandler(
            _leadRepository,
            _unitOfWork,
            _currentUser,
            _visibilityPolicy,
            _idEncryption,
            _restrictedFieldsResolver
        );

        var command = new UpdateLeadCommand(
            LeadId: "enc_" + leadId.ToString("N"),
            TargetStatus: LeadStatus.New,
            ExpectedRowVersion: Convert.ToBase64String(rowVersion)
        );

        // Act
        var result = await handler.Handle(command, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeTrue();
        lead.Status.Should().Be(LeadStatus.New);
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    private static string ComputePayloadHash(CreateLeadCommand request)
    {
        var canonical = new
        {
            Title = request.Title?.Trim(),
            FirstName = request.FirstName?.Trim(),
            LastName = request.LastName?.Trim(),
            SubmissionCompanyName = request.SubmissionCompanyName?.Trim(),
            SubmissionContactName = request.SubmissionContactName?.Trim(),
            CompanyName = request.CompanyName?.Trim(),
            Email = request.Email?.Trim().ToLowerInvariant(),
            SubmissionEmail = request.SubmissionEmail?.Trim().ToLowerInvariant(),
            Phone = request.Phone?.Trim(),
            SubmissionPhone = request.SubmissionPhone?.Trim(),
            SubmissionMessage = request.SubmissionMessage?.Trim(),
            Source = request.Source?.Trim(),
            SourceCode = request.SourceCode?.Trim(),
            SourceReference = request.SourceReference?.Trim(),
            request.EstimatedValue,
            Currency = request.Currency?.Trim().ToUpperInvariant(),
            Notes = request.Notes?.Trim(),
            request.AssignedTeamId,
            request.OwnerUserId,
            request.OwnerTeamId,
        };
        var json = JsonSerializer.Serialize(canonical);
        return ComputeSha256(json);
    }

    private static string ComputeSha256(string input)
    {
        var bytes = System.Security.Cryptography.SHA256.HashData(
            System.Text.Encoding.UTF8.GetBytes(input)
        );
        return Convert.ToHexString(bytes).ToLowerInvariant();
    }
}
