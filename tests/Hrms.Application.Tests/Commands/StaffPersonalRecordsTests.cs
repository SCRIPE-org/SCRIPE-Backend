using AstraFlow.Assertions;
using AstraFlow.Mapper;
using Core.Application.Abstractions;
using Core.Application.Security;
using Hrms.Application.Abstractions;
using Hrms.Application.Commands.PersonalRecords;
using Hrms.Application.Commands.StaffDocuments;
using Hrms.Application.Common;
using Hrms.Application.DTOs;
using Hrms.Application.Queries;
using Hrms.Domain.Entities;
using Hrms.Domain.Enums;
using Hrms.Domain.Interfaces;
using NSubstitute;
using Xunit;

namespace Hrms.Application.Tests.Commands;

public class StaffPersonalRecordsTests
{
    private readonly IStaffMemberRepository _staffRepository =
        Substitute.For<IStaffMemberRepository>();
    private readonly IStaffPersonalRecordRepository _personalRecordRepository =
        Substitute.For<IStaffPersonalRecordRepository>();
    private readonly IStaffDocumentRepository _documentRepository =
        Substitute.For<IStaffDocumentRepository>();
    private readonly IIdEncryptionService _idEncryption = Substitute.For<IIdEncryptionService>();
    private readonly IHrmsUnitOfWork _unitOfWork = Substitute.For<IHrmsUnitOfWork>();
    private readonly ICurrentUser _currentUser = Substitute.For<ICurrentUser>();
    private readonly SecureIdMapper _ids;
    private readonly IDownloadService _downloadService = Substitute.For<IDownloadService>();
    private readonly IOperationalScopeAccessResolver _scopeResolver =
        Substitute.For<IOperationalScopeAccessResolver>();

    private readonly Guid _tenantId = Guid.NewGuid();
    private readonly Guid _staffId = Guid.NewGuid();
    private readonly string _staffEncryptedId = "enc-staff-s3";

    public StaffPersonalRecordsTests()
    {
        _currentUser.TenantId.Returns(_tenantId);
        _currentUser.IsSuperAdmin.Returns(false);
        _scopeResolver
            .HasTenantWideScopeAsync(
                _tenantId,
                "branches.scope-override",
                Arg.Any<CancellationToken>()
            )
            .Returns(true);
        _idEncryption.TryDecrypt(_staffEncryptedId).Returns(_staffId);
        _idEncryption.Encrypt(Arg.Any<Guid>()).Returns(ci => $"enc-{ci.Arg<Guid>()}");
        _ids = new SecureIdMapper(new ScripeSecureIdCodec(_idEncryption));
        _downloadService
            .CreateDownloadSessionAsync(
                Arg.Any<string>(),
                Arg.Any<TimeSpan>(),
                Arg.Any<CancellationToken>()
            )
            .Returns("sess-test-session-123");
    }

    [Fact]
    public async Task UpsertPersonalRecord_WhenValid_WithoutSensitivePermission_ShouldMaskPII()
    {
        var staff = new StaffMember
        {
            Id = _staffId,
            TenantId = _tenantId,
            FirstName = "Tarek",
            LastName = "Zaki",
        };
        _staffRepository.GetByIdAsync(_staffId, Arg.Any<CancellationToken>()).Returns(staff);
        _personalRecordRepository
            .GetByStaffMemberIdAsync(_staffId, Arg.Any<CancellationToken>())
            .Returns((StaffPersonalRecord?)null);
        _currentUser.HasPermission("personal-records.view-sensitive").Returns(false);

        var handler = new UpsertStaffPersonalRecordCommandHandler(
            _staffRepository,
            _personalRecordRepository,
            _idEncryption,
            _unitOfWork,
            _ids,
            _currentUser,
            _scopeResolver
        );

        var req = new UpsertStaffPersonalRecordRequest(
            DateOfBirth: new DateTime(1990, 5, 15, 0, 0, 0, DateTimeKind.Utc),
            Gender: "Male",
            Nationality: "Egyptian",
            MaritalStatus: "Married",
            MilitaryStatus: "Completed",
            NationalId: "29005150101234",
            SocialInsuranceNumber: "123456789",
            TaxId: "987654321",
            EmergencyContactName: "Sara Zaki",
            EmergencyContactRelationship: "Spouse",
            EmergencyContactPhone: "+201001234567",
            DependentsCount: 2,
            BankName: "National Bank of Egypt",
            BankAccountNumber: "1234567890123456",
            Iban: "EG120000000012345678901234",
            SwiftCode: "NBEGEGCX",
            MedicalFitnessStatus: "Fit",
            MedicalCertificateExpiryDate: DateTime.UtcNow.AddYears(1),
            MedicalRestrictions: null,
            Notes: "Verified"
        );

        var result = await handler.Handle(
            new UpsertStaffPersonalRecordCommand(_staffEncryptedId, req),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
        result.Value.Should().NotBeNull();
        result.Value!.IsMasked.Should().BeTrue();
        result.Value.NationalId.Should().Be("**********1234");
        result.Value.BankAccountNumber.Should().EndWith("3456");
        result.Value.Iban.Should().StartWith("EG12");
        result.Value.Iban.Should().EndWith("1234");
        result.Value.SocialInsuranceNumber.Should().Be("******789");

        await _personalRecordRepository
            .Received(1)
            .AddAsync(Arg.Any<StaffPersonalRecord>(), Arg.Any<CancellationToken>());
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task UpsertPersonalRecord_WithSensitivePermission_ShouldReturnUnmaskedPII()
    {
        var staff = new StaffMember
        {
            Id = _staffId,
            TenantId = _tenantId,
            FirstName = "Tarek",
            LastName = "Zaki",
        };
        _staffRepository.GetByIdAsync(_staffId, Arg.Any<CancellationToken>()).Returns(staff);
        _personalRecordRepository
            .GetByStaffMemberIdAsync(_staffId, Arg.Any<CancellationToken>())
            .Returns((StaffPersonalRecord?)null);
        _currentUser.HasPermission("personal-records.view-sensitive").Returns(true);

        var handler = new UpsertStaffPersonalRecordCommandHandler(
            _staffRepository,
            _personalRecordRepository,
            _idEncryption,
            _unitOfWork,
            _ids,
            _currentUser,
            _scopeResolver
        );

        var req = new UpsertStaffPersonalRecordRequest(
            DateOfBirth: new DateTime(1990, 5, 15, 0, 0, 0, DateTimeKind.Utc),
            Gender: "Male",
            Nationality: "Egyptian",
            MaritalStatus: "Married",
            MilitaryStatus: "Completed",
            NationalId: "29005150101234",
            SocialInsuranceNumber: "123456789",
            TaxId: "987654321",
            EmergencyContactName: "Sara Zaki",
            EmergencyContactRelationship: "Spouse",
            EmergencyContactPhone: "+201001234567",
            DependentsCount: 2,
            BankName: "National Bank of Egypt",
            BankAccountNumber: "1234567890123456",
            Iban: "EG120000000012345678901234",
            SwiftCode: "NBEGEGCX",
            MedicalFitnessStatus: "Fit",
            MedicalCertificateExpiryDate: DateTime.UtcNow.AddYears(1),
            MedicalRestrictions: null,
            Notes: "Verified"
        );

        var result = await handler.Handle(
            new UpsertStaffPersonalRecordCommand(_staffEncryptedId, req),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
        result.Value!.IsMasked.Should().BeFalse();
        result.Value.NationalId.Should().Be("29005150101234");
        result.Value.BankAccountNumber.Should().Be("1234567890123456");
        result.Value.SocialInsuranceNumber.Should().Be("123456789");
    }

    [Fact]
    public void Validator_WhenEgyptianNationalIdNot14Digits_ShouldFail()
    {
        var validator = new UpsertStaffPersonalRecordCommandValidator();
        var req = new UpsertStaffPersonalRecordRequest(
            null,
            null,
            "Egyptian",
            null,
            null,
            "12345", // Invalid length
            null,
            null,
            null,
            null,
            null,
            0,
            null,
            null,
            null,
            null,
            null,
            null,
            null,
            null
        );

        var result = validator.Validate(
            new UpsertStaffPersonalRecordCommand(_staffEncryptedId, req)
        );
        result.IsValid.Should().BeFalse();
        result.Errors.Should().Contain(e => e.PropertyName.Contains("NationalId"));
    }

    [Fact]
    public async Task GetPersonalRecord_WhenMasked_ShouldMaskSensitiveData()
    {
        var staff = new StaffMember
        {
            Id = _staffId,
            TenantId = _tenantId,
            FirstName = "Tarek",
            LastName = "Zaki",
        };
        var record = new StaffPersonalRecord
        {
            Id = Guid.NewGuid(),
            StaffMemberId = _staffId,
            NationalId = "29005150101234",
            SocialInsuranceNumber = "123456789",
            TaxId = "987654321",
            BankAccountNumber = "1234567890123456",
            Iban = "EG120000000012345678901234",
        };

        _staffRepository.GetByIdAsync(_staffId, Arg.Any<CancellationToken>()).Returns(staff);
        _personalRecordRepository
            .GetByStaffMemberIdAsync(_staffId, Arg.Any<CancellationToken>())
            .Returns(record);
        _currentUser.HasPermission("personal-records.view-sensitive").Returns(false);

        var handler = new GetStaffPersonalRecordQueryHandler(
            _staffRepository,
            _personalRecordRepository,
            _idEncryption,
            _ids,
            _currentUser
        );

        var result = await handler.Handle(
            new GetStaffPersonalRecordQuery(_staffEncryptedId),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
        result.Value!.IsMasked.Should().BeTrue();
        result.Value.NationalId.Should().Be("**********1234");
        result.Value.BankAccountNumber.Should().EndWith("3456");
    }

    [Fact]
    public async Task CreateStaffDocument_WhenValid_ShouldPersistDocument()
    {
        var staff = new StaffMember
        {
            Id = _staffId,
            TenantId = _tenantId,
            FirstName = "Tarek",
            LastName = "Zaki",
        };
        _staffRepository.GetByIdAsync(_staffId, Arg.Any<CancellationToken>()).Returns(staff);

        var handler = new CreateStaffDocumentCommandHandler(
            _staffRepository,
            _documentRepository,
            _idEncryption,
            _unitOfWork,
            _ids,
            _currentUser,
            _scopeResolver
        );

        var req = new CreateStaffDocumentRequest(
            StaffMemberId: _staffEncryptedId,
            DocumentType: "NationalId",
            Title: "National ID Card Scan",
            DocumentMediaId: "media-uuid-1234",
            FileName: "national_id.pdf",
            FileSize: 1024000,
            MimeType: "application/pdf",
            IssueDate: DateTime.UtcNow.AddYears(-2),
            ExpiryDate: DateTime.UtcNow.AddYears(5),
            IsConfidential: true,
            Notes: "Verified copy"
        );

        var result = await handler.Handle(
            new CreateStaffDocumentCommand(req),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
        result.Value.Should().NotBeNull();
        result.Value!.Title.Should().Be("National ID Card Scan");
        result.Value.DocumentType.Should().Be("NationalId");

        await _documentRepository
            .Received(1)
            .AddAsync(Arg.Any<StaffDocument>(), Arg.Any<CancellationToken>());
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task DeleteStaffDocument_WhenExists_ShouldDelete()
    {
        var docId = Guid.NewGuid();
        var encDocId = "enc-doc-99";
        _idEncryption.TryDecrypt(encDocId).Returns(docId);

        var doc = new StaffDocument
        {
            Id = docId,
            TenantId = _tenantId,
            StaffMemberId = _staffId,
            Title = "Old Document",
        };
        _staffRepository
            .GetByIdAsync(_staffId, Arg.Any<CancellationToken>())
            .Returns(new StaffMember { Id = _staffId, TenantId = _tenantId });
        _documentRepository.GetByIdAsync(docId, Arg.Any<CancellationToken>()).Returns(doc);

        var handler = new DeleteStaffDocumentCommandHandler(
            _documentRepository,
            _idEncryption,
            _unitOfWork,
            _staffRepository,
            _currentUser,
            _scopeResolver
        );
        var result = await handler.Handle(
            new DeleteStaffDocumentCommand(encDocId),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
        _documentRepository.Received(1).Delete(doc);
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task GetStaffDocuments_WhenStaffBelongsToDifferentTenantOrNotFound_ShouldFailClosed()
    {
        // When staff repository returns null (e.g. cross-tenant filter active)
        _staffRepository
            .GetByIdAsync(_staffId, Arg.Any<CancellationToken>())
            .Returns((StaffMember?)null);

        var handler = new GetStaffDocumentsByStaffMemberQueryHandler(
            _staffRepository,
            _documentRepository,
            _idEncryption,
            _ids,
            _currentUser,
            _scopeResolver
        );

        var result = await handler.Handle(
            new GetStaffDocumentsByStaffMemberQuery(_staffEncryptedId),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be("StaffNotFound");
    }

    [Fact]
    public async Task CreateStaffDocument_WhenStaffBelongsToDifferentTenantOrNotFound_ShouldFailClosed()
    {
        // Cross-tenant attempt: staff not found in caller's tenant
        _staffRepository
            .GetByIdAsync(_staffId, Arg.Any<CancellationToken>())
            .Returns((StaffMember?)null);

        var handler = new CreateStaffDocumentCommandHandler(
            _staffRepository,
            _documentRepository,
            _idEncryption,
            _unitOfWork,
            _ids,
            _currentUser,
            _scopeResolver
        );

        var req = new CreateStaffDocumentRequest(
            StaffMemberId: _staffEncryptedId,
            DocumentType: "NationalId",
            Title: "Unauthorized Access Test",
            DocumentMediaId: "media-rogue-1",
            FileName: "test.pdf",
            FileSize: 1024,
            MimeType: "application/pdf",
            IssueDate: null,
            ExpiryDate: null,
            IsConfidential: true,
            Notes: null
        );

        var result = await handler.Handle(
            new CreateStaffDocumentCommand(req),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be("StaffNotFound");
        await _documentRepository
            .DidNotReceive()
            .AddAsync(Arg.Any<StaffDocument>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public void PersonalRecordMaskingHelper_ComprehensivelyMasksAllConfidentialFields()
    {
        var response = new StaffPersonalRecordResponse(
            Id: "rec-1",
            StaffMemberId: _staffEncryptedId,
            DateOfBirth: new DateTime(1985, 3, 20),
            Gender: "Male",
            Nationality: "Egyptian",
            MaritalStatus: "Married",
            MilitaryStatus: "Completed",
            NationalId: "28503201234567",
            SocialInsuranceNumber: "123456789",
            TaxId: "987-654-321",
            EmergencyContactName: "Nadia Zaki",
            EmergencyContactRelationship: "Sister",
            EmergencyContactPhone: "+201012345678",
            DependentsCount: 3,
            BankName: "Banque Misr",
            BankAccountNumber: "1234567890123456",
            Iban: "EG120000000012345678901234",
            SwiftCode: "BMISEGCX",
            MedicalFitnessStatus: "Fit",
            MedicalCertificateExpiryDate: new DateTime(2027, 1, 1),
            MedicalRestrictions: "No heavy overhead lifting",
            Notes: "Confidential HR notes",
            IsMasked: false,
            CreatedAt: DateTime.UtcNow,
            ModifiedAt: null
        );

        var masked = PersonalRecordMaskingHelper.ApplyMasking(response, false);

        masked.IsMasked.Should().BeTrue();
        masked.NationalId.Should().Be("**********4567"); // 10 asterisks + last 4 digits (zero prefix digits exposed)
        masked.BankAccountNumber.Should().Be("************3456"); // Masked except last 4
        masked.Iban.Should().StartWith("EG12");
        masked.Iban.Should().EndWith("1234");
        masked.Iban.Should().HaveLength(26);
        masked.Iban![4..^4].Should().Be(new string('*', 18));
        masked.TaxId.Should().Be("********321");
        masked.SocialInsuranceNumber.Should().Be("******789");

        // Non-PII fields remain accessible
        masked.Nationality.Should().Be("Egyptian");
        masked.MilitaryStatus.Should().Be("Completed");
        masked.MedicalFitnessStatus.Should().Be("Fit");
        masked.MedicalRestrictions.Should().Be("No heavy overhead lifting");
    }

    [Theory]
    [InlineData("28503201234567", "**********4567")] // 20th century, 1985-03-20, Gov 12
    [InlineData("30101010109999", "**********9999")] // 21st century, 2001-01-01, Gov 01
    [InlineData("29912319988776", "**********8776")] // 20th century, 1999-12-31
    [InlineData("12345", "*2345")] // Short non-standard identifier: zero prefix exposed
    public void PersonalRecordMaskingHelper_MaskNationalId_NeverExposesCenturyOrDateOfBirthPrefixes(
        string rawNationalId,
        string expectedMasked
    )
    {
        var masked = PersonalRecordMaskingHelper.MaskNationalId(rawNationalId);

        masked.Should().Be(expectedMasked);

        if (rawNationalId.Length >= 7)
        {
            // Verify that the prefix (century + DOB: e.g. "2850320" or "3010101") is NOT present anywhere in the masked output
            var prefix = rawNationalId[..7];
            masked.Should().NotContain(prefix);
        }
    }

    [Fact]
    public async Task GetStaffDocuments_WhenConfidentialAndUnauthorized_ShouldRedactDocumentMediaId()
    {
        var staff = new StaffMember
        {
            Id = _staffId,
            TenantId = _tenantId,
            FirstName = "Tarek",
            LastName = "Zaki",
        };
        _staffRepository.GetByIdAsync(_staffId, Arg.Any<CancellationToken>()).Returns(staff);

        var doc = new StaffDocument
        {
            Id = Guid.NewGuid(),
            StaffMemberId = _staffId,
            Title = "Confidential Background Check",
            DocumentMediaId = "sensitive-media-uuid-5555",
            IsConfidential = true,
        };
        _documentRepository
            .GetByStaffMemberIdAsync(_staffId, Arg.Any<CancellationToken>())
            .Returns(new[] { doc });

        _currentUser.HasPermission("employee-documents.view-confidential").Returns(false);
        _currentUser.HasPermission("personal-records.view-sensitive").Returns(false);
        _currentUser.IsSuperAdmin.Returns(false);

        var handler = new GetStaffDocumentsByStaffMemberQueryHandler(
            _staffRepository,
            _documentRepository,
            _idEncryption,
            _ids,
            _currentUser,
            _scopeResolver
        );

        var result = await handler.Handle(
            new GetStaffDocumentsByStaffMemberQuery(_staffEncryptedId),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
        result.Value.Should().HaveCount(1);
        result.Value![0].DocumentMediaId.Should().Be("[Protected]");
    }

    [Fact]
    public async Task GetStaffDocuments_WhenConfidentialAndAuthorized_ShouldPreserveDocumentMediaId()
    {
        var staff = new StaffMember
        {
            Id = _staffId,
            TenantId = _tenantId,
            FirstName = "Tarek",
            LastName = "Zaki",
        };
        _staffRepository.GetByIdAsync(_staffId, Arg.Any<CancellationToken>()).Returns(staff);

        var doc = new StaffDocument
        {
            Id = Guid.NewGuid(),
            StaffMemberId = _staffId,
            Title = "Confidential Salary Slips",
            DocumentMediaId = "sensitive-media-uuid-7777",
            IsConfidential = true,
        };
        _documentRepository
            .GetByStaffMemberIdAsync(_staffId, Arg.Any<CancellationToken>())
            .Returns(new[] { doc });

        _currentUser.HasPermission("employee-documents.view-confidential").Returns(true);

        var handler = new GetStaffDocumentsByStaffMemberQueryHandler(
            _staffRepository,
            _documentRepository,
            _idEncryption,
            _ids,
            _currentUser,
            _scopeResolver
        );

        var result = await handler.Handle(
            new GetStaffDocumentsByStaffMemberQuery(_staffEncryptedId),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
        result.Value.Should().HaveCount(1);
        result.Value![0].DocumentMediaId.Should().Be("sensitive-media-uuid-7777");
    }

    [Fact]
    public async Task CreateStaffDocumentDownloadSession_WhenConfidentialAndUnauthorized_ShouldFailForbidden()
    {
        var docId = Guid.NewGuid();
        var encDocId = "enc-doc-conf-99";
        _idEncryption.TryDecrypt(encDocId).Returns(docId);

        var doc = new StaffDocument
        {
            Id = docId,
            StaffMemberId = _staffId,
            Title = "Confidential Contract Annex",
            DocumentMediaId = "conf-media-8888",
            IsConfidential = true,
        };
        _documentRepository.GetByIdAsync(docId, Arg.Any<CancellationToken>()).Returns(doc);

        var staff = new StaffMember
        {
            Id = _staffId,
            TenantId = _tenantId,
            FirstName = "Tarek",
            LastName = "Zaki",
        };
        _staffRepository.GetByIdAsync(_staffId, Arg.Any<CancellationToken>()).Returns(staff);

        _currentUser.HasPermission("employee-documents.view-confidential").Returns(false);
        _currentUser.HasPermission("personal-records.view-sensitive").Returns(false);
        _currentUser.IsSuperAdmin.Returns(false);

        var handler = new CreateStaffDocumentDownloadSessionCommandHandler(
            _documentRepository,
            _staffRepository,
            _idEncryption,
            _downloadService,
            _currentUser,
            _scopeResolver
        );

        var result = await handler.Handle(
            new CreateStaffDocumentDownloadSessionCommand(encDocId),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be("ConfidentialDocumentAccessDenied");
        await _downloadService
            .DidNotReceive()
            .CreateDownloadSessionAsync(
                Arg.Any<string>(),
                Arg.Any<TimeSpan>(),
                Arg.Any<CancellationToken>()
            );
    }

    [Fact]
    public async Task CreateStaffDocumentDownloadSession_WhenConfidentialAndAuthorized_ShouldReturnSessionUrl()
    {
        var docId = Guid.NewGuid();
        var encDocId = "enc-doc-conf-100";
        _idEncryption.TryDecrypt(encDocId).Returns(docId);

        var doc = new StaffDocument
        {
            Id = docId,
            StaffMemberId = _staffId,
            Title = "Confidential Contract Annex",
            DocumentMediaId = "conf-media-8888",
            IsConfidential = true,
        };
        _documentRepository.GetByIdAsync(docId, Arg.Any<CancellationToken>()).Returns(doc);

        var staff = new StaffMember
        {
            Id = _staffId,
            TenantId = _tenantId,
            FirstName = "Tarek",
            LastName = "Zaki",
        };
        _staffRepository.GetByIdAsync(_staffId, Arg.Any<CancellationToken>()).Returns(staff);

        _currentUser.HasPermission("employee-documents.view-confidential").Returns(true);

        var handler = new CreateStaffDocumentDownloadSessionCommandHandler(
            _documentRepository,
            _staffRepository,
            _idEncryption,
            _downloadService,
            _currentUser,
            _scopeResolver
        );

        var result = await handler.Handle(
            new CreateStaffDocumentDownloadSessionCommand(encDocId),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
        result.Value.Should().NotBeNull();
        result.Value!.SessionId.Should().Be("sess-test-session-123");
        result.Value.DownloadUrl.Should().Be("/api/v1/downloads/session/sess-test-session-123");
        await _downloadService
            .Received(1)
            .CreateDownloadSessionAsync(
                "conf-media-8888",
                TimeSpan.FromMinutes(10),
                Arg.Any<CancellationToken>()
            );
    }

    [Fact]
    public async Task CreateStaffDocumentDownloadSession_WhenDocumentNotFound_ShouldFailNotFound()
    {
        var docId = Guid.NewGuid();
        var encDocId = "enc-doc-missing";
        _idEncryption.TryDecrypt(encDocId).Returns(docId);
        _documentRepository
            .GetByIdAsync(docId, Arg.Any<CancellationToken>())
            .Returns((StaffDocument?)null);

        var handler = new CreateStaffDocumentDownloadSessionCommandHandler(
            _documentRepository,
            _staffRepository,
            _idEncryption,
            _downloadService,
            _currentUser,
            _scopeResolver
        );

        var result = await handler.Handle(
            new CreateStaffDocumentDownloadSessionCommand(encDocId),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be("DocumentNotFound");
    }

    [Fact]
    public async Task CreateStaffDocumentDownloadSession_WhenStaffBelongsToDifferentTenantOrNotFound_ShouldFailNotFound()
    {
        var docId = Guid.NewGuid();
        var encDocId = "enc-doc-cross";
        _idEncryption.TryDecrypt(encDocId).Returns(docId);

        var doc = new StaffDocument
        {
            Id = docId,
            StaffMemberId = _staffId,
            Title = "Foreign Document",
            DocumentMediaId = "foreign-media-1",
            IsConfidential = false,
        };
        _documentRepository.GetByIdAsync(docId, Arg.Any<CancellationToken>()).Returns(doc);
        // Cross-tenant: staff query returns null
        _staffRepository
            .GetByIdAsync(_staffId, Arg.Any<CancellationToken>())
            .Returns((StaffMember?)null);

        var handler = new CreateStaffDocumentDownloadSessionCommandHandler(
            _documentRepository,
            _staffRepository,
            _idEncryption,
            _downloadService,
            _currentUser,
            _scopeResolver
        );

        var result = await handler.Handle(
            new CreateStaffDocumentDownloadSessionCommand(encDocId),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be("StaffNotFound");
    }

    [Fact]
    public async Task UpsertPersonalRecord_WhenMaskedUserSendsMaskedEchoAndEditsNotes_ShouldPreserveOriginalSensitiveValues()
    {
        var staff = new StaffMember
        {
            Id = _staffId,
            TenantId = _tenantId,
            FirstName = "Hana",
            LastName = "Nabil",
        };
        const string originalNid = "29005150101234";
        const string originalSin = "123456789";
        const string originalTax = "987654321";
        const string originalAcct = "1234567890123456";
        const string originalIban = "EG120000000012345678901234";

        var existingRecord = new StaffPersonalRecord
        {
            Id = Guid.NewGuid(),
            StaffMemberId = _staffId,
            TenantId = _tenantId,
            Nationality = "Egyptian",
            NationalId = originalNid,
            SocialInsuranceNumber = originalSin,
            TaxId = originalTax,
            BankAccountNumber = originalAcct,
            Iban = originalIban,
            EmergencyContactName = "Old Contact",
            EmergencyContactPhone = "+201012345678",
            Notes = "Initial notes",
        };

        _staffRepository.GetByIdAsync(_staffId, Arg.Any<CancellationToken>()).Returns(staff);
        _personalRecordRepository
            .GetByStaffMemberIdAsync(_staffId, Arg.Any<CancellationToken>())
            .Returns(existingRecord);
        _currentUser.HasPermission("personal-records.view-sensitive").Returns(false);

        var handler = new UpsertStaffPersonalRecordCommandHandler(
            _staffRepository,
            _personalRecordRepository,
            _idEncryption,
            _unitOfWork,
            _ids,
            _currentUser,
            _scopeResolver
        );

        var maskedIban = PersonalRecordMaskingHelper.MaskIban(originalIban);
        var req = new UpsertStaffPersonalRecordRequest(
            DateOfBirth: new DateTime(1990, 5, 15, 0, 0, 0, DateTimeKind.Utc),
            Gender: "Female",
            Nationality: "Egyptian",
            MaritalStatus: "Married",
            MilitaryStatus: "NotApplicable",
            NationalId: "**********1234",
            SocialInsuranceNumber: "******789",
            TaxId: "******321",
            EmergencyContactName: "Updated Emergency Contact",
            EmergencyContactRelationship: "Sibling",
            EmergencyContactPhone: "+201112223344",
            DependentsCount: 1,
            BankName: "CIB",
            BankAccountNumber: "************3456",
            Iban: maskedIban,
            SwiftCode: "CIBEEGCX",
            MedicalFitnessStatus: "Fit",
            MedicalCertificateExpiryDate: null,
            MedicalRestrictions: null,
            Notes: "Updated notes while masked"
        );

        var cmd = new UpsertStaffPersonalRecordCommand(_staffEncryptedId, req);
        var validation = new UpsertStaffPersonalRecordCommandValidator().Validate(cmd);
        validation.IsValid.Should().BeTrue();

        var result = await handler.Handle(cmd, CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        existingRecord.NationalId.Should().Be(originalNid);
        existingRecord.SocialInsuranceNumber.Should().Be(originalSin);
        existingRecord.TaxId.Should().Be(originalTax);
        existingRecord.BankAccountNumber.Should().Be(originalAcct);
        existingRecord.Iban.Should().Be(originalIban);
        existingRecord.EmergencyContactName.Should().Be("Updated Emergency Contact");
        existingRecord.EmergencyContactPhone.Should().Be("+201112223344");
        existingRecord.Notes.Should().Be("Updated notes while masked");

        // Returned DTO remains masked to unauthorized caller
        result.Value!.IsMasked.Should().BeTrue();
        result.Value.NationalId.Should().Be("**********1234");
    }

    [Fact]
    public async Task UpsertPersonalRecord_WhenMaskedUserLeavesBlank_ShouldPreserveOriginalSensitiveValues()
    {
        var staff = new StaffMember
        {
            Id = _staffId,
            TenantId = _tenantId,
            FirstName = "Hana",
            LastName = "Nabil",
        };
        const string originalNid = "29005150101234";
        const string originalIban = "EG120000000012345678901234";

        var existingRecord = new StaffPersonalRecord
        {
            Id = Guid.NewGuid(),
            StaffMemberId = _staffId,
            TenantId = _tenantId,
            Nationality = "Egyptian",
            NationalId = originalNid,
            Iban = originalIban,
            Notes = "Before",
        };

        _staffRepository.GetByIdAsync(_staffId, Arg.Any<CancellationToken>()).Returns(staff);
        _personalRecordRepository
            .GetByStaffMemberIdAsync(_staffId, Arg.Any<CancellationToken>())
            .Returns(existingRecord);
        _currentUser.HasPermission("personal-records.view-sensitive").Returns(false);

        var handler = new UpsertStaffPersonalRecordCommandHandler(
            _staffRepository,
            _personalRecordRepository,
            _idEncryption,
            _unitOfWork,
            _ids,
            _currentUser,
            _scopeResolver
        );

        var req = new UpsertStaffPersonalRecordRequest(
            null,
            "Female",
            "Egyptian",
            "Single",
            "NotApplicable",
            NationalId: null,
            SocialInsuranceNumber: null,
            TaxId: null,
            EmergencyContactName: "Mona",
            EmergencyContactRelationship: "Mother",
            EmergencyContactPhone: "+201099887766",
            DependentsCount: 0,
            BankName: null,
            BankAccountNumber: null,
            Iban: null,
            SwiftCode: null,
            MedicalFitnessStatus: "Fit",
            MedicalCertificateExpiryDate: null,
            MedicalRestrictions: null,
            Notes: "Updated safely"
        );

        var result = await handler.Handle(
            new UpsertStaffPersonalRecordCommand(_staffEncryptedId, req),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
        existingRecord.NationalId.Should().Be(originalNid);
        existingRecord.Iban.Should().Be(originalIban);
        existingRecord.Notes.Should().Be("Updated safely");
    }

    [Fact]
    public async Task UpsertPersonalRecord_WhenForgedAsteriskNationalIdSubmitted_ShouldRejectAndLeaveDbUnchanged()
    {
        var staff = new StaffMember
        {
            Id = _staffId,
            TenantId = _tenantId,
            FirstName = "Hana",
            LastName = "Nabil",
        };
        const string originalNid = "29005150101234";
        var existingRecord = new StaffPersonalRecord
        {
            Id = Guid.NewGuid(),
            StaffMemberId = _staffId,
            TenantId = _tenantId,
            Nationality = "Egyptian",
            NationalId = originalNid,
        };

        _staffRepository.GetByIdAsync(_staffId, Arg.Any<CancellationToken>()).Returns(staff);
        _personalRecordRepository
            .GetByStaffMemberIdAsync(_staffId, Arg.Any<CancellationToken>())
            .Returns(existingRecord);

        var handler = new UpsertStaffPersonalRecordCommandHandler(
            _staffRepository,
            _personalRecordRepository,
            _idEncryption,
            _unitOfWork,
            _ids,
            _currentUser,
            _scopeResolver
        );

        var req = new UpsertStaffPersonalRecordRequest(
            null,
            null,
            "Egyptian",
            null,
            null,
            NationalId: "**********9999", // Forged tail not matching 1234
            null,
            null,
            null,
            null,
            null,
            0,
            null,
            null,
            null,
            null,
            null,
            null,
            null,
            null
        );

        var result = await handler.Handle(
            new UpsertStaffPersonalRecordCommand(_staffEncryptedId, req),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be("InvalidMaskedValue");
        existingRecord.NationalId.Should().Be(originalNid);
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task UpsertPersonalRecord_WhenSensitiveFieldOmittedFromJson_EvenWithSensitivePermission_ShouldPreserveStoredValue()
    {
        var staff = new StaffMember
        {
            Id = _staffId,
            TenantId = _tenantId,
            FirstName = "Omar",
            LastName = "Sami",
        };
        const string originalNid = "29105150101234";
        const string originalIban = "EG120000000012345678901234";
        var existingRecord = new StaffPersonalRecord
        {
            Id = Guid.NewGuid(),
            StaffMemberId = _staffId,
            TenantId = _tenantId,
            Nationality = "Egyptian",
            NationalId = originalNid,
            Iban = originalIban,
            Notes = "Before",
        };

        _staffRepository.GetByIdAsync(_staffId, Arg.Any<CancellationToken>()).Returns(staff);
        _personalRecordRepository
            .GetByStaffMemberIdAsync(_staffId, Arg.Any<CancellationToken>())
            .Returns(existingRecord);
        _currentUser.HasPermission("personal-records.view-sensitive").Returns(true);

        var json = """{"nationality":"Egyptian","dependentsCount":1,"notes":"After omit"}""";
        var req = System.Text.Json.JsonSerializer.Deserialize<UpsertStaffPersonalRecordRequest>(
            json,
            new System.Text.Json.JsonSerializerOptions { PropertyNameCaseInsensitive = true }
        )!;

        req.ProvidedFields.Should().NotContain(nameof(UpsertStaffPersonalRecordRequest.NationalId));
        req.ProvidedFields.Should().NotContain(nameof(UpsertStaffPersonalRecordRequest.Iban));

        var handler = new UpsertStaffPersonalRecordCommandHandler(
            _staffRepository,
            _personalRecordRepository,
            _idEncryption,
            _unitOfWork,
            _ids,
            _currentUser,
            _scopeResolver
        );

        var result = await handler.Handle(
            new UpsertStaffPersonalRecordCommand(_staffEncryptedId, req),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
        existingRecord.NationalId.Should().Be(originalNid);
        existingRecord.Iban.Should().Be(originalIban);
        existingRecord.Notes.Should().Be("After omit");
    }

    [Fact]
    public async Task UpsertPersonalRecord_WhenExplicitClearFieldsSent_ShouldRequireSensitivePermission()
    {
        var staff = new StaffMember
        {
            Id = _staffId,
            TenantId = _tenantId,
            FirstName = "Nadia",
            LastName = "Adel",
        };
        const string originalNid = "29205150101234";
        var existingRecord = new StaffPersonalRecord
        {
            Id = Guid.NewGuid(),
            StaffMemberId = _staffId,
            TenantId = _tenantId,
            Nationality = "Egyptian",
            NationalId = originalNid,
        };

        _staffRepository.GetByIdAsync(_staffId, Arg.Any<CancellationToken>()).Returns(staff);
        _personalRecordRepository
            .GetByStaffMemberIdAsync(_staffId, Arg.Any<CancellationToken>())
            .Returns(existingRecord);

        var handler = new UpsertStaffPersonalRecordCommandHandler(
            _staffRepository,
            _personalRecordRepository,
            _idEncryption,
            _unitOfWork,
            _ids,
            _currentUser,
            _scopeResolver
        );

        var json = """{"nationality":"Egyptian","clearFields":["nationalId"]}""";
        var options = new System.Text.Json.JsonSerializerOptions { PropertyNameCaseInsensitive = true };

        // 1. Without view-sensitive permission -> 403 Forbidden
        _currentUser.HasPermission("personal-records.view-sensitive").Returns(false);
        var forbiddenReq = System.Text.Json.JsonSerializer.Deserialize<UpsertStaffPersonalRecordRequest>(json, options)!;
        var forbiddenResult = await handler.Handle(
            new UpsertStaffPersonalRecordCommand(_staffEncryptedId, forbiddenReq),
            CancellationToken.None
        );
        forbiddenResult.IsSuccess.Should().BeFalse();
        forbiddenResult.Error.Code.Should().Be("SensitiveFieldClearForbidden");
        existingRecord.NationalId.Should().Be(originalNid);

        // 2. With view-sensitive permission -> clears cleanly
        _currentUser.HasPermission("personal-records.view-sensitive").Returns(true);
        var allowedReq = System.Text.Json.JsonSerializer.Deserialize<UpsertStaffPersonalRecordRequest>(json, options)!;
        var allowedResult = await handler.Handle(
            new UpsertStaffPersonalRecordCommand(_staffEncryptedId, allowedReq),
            CancellationToken.None
        );
        allowedResult.IsSuccess.Should().BeTrue();
        existingRecord.NationalId.Should().BeNull();
    }

    [Fact]
    public void StaffMemberMaps_ToListResponse_ShouldIncludeProbationFields()
    {
        var start = new DateTime(2026, 12, 1, 0, 0, 0, DateTimeKind.Utc);
        var end = new DateTime(2027, 3, 1, 0, 0, 0, DateTimeKind.Utc);
        var entity = new StaffMember
        {
            Id = _staffId,
            TenantId = _tenantId,
            EmployeeCode = "EMP-PROB-01",
            FirstName = "Karim",
            LastName = "Hassan",
            HireDate = start,
            IsActive = true,
            ProbationStartDate = start,
            ProbationEndDate = end,
            ProbationOutcome = "Extended",
        };

        var listDto = Hrms.Application.Mapping.StaffMemberMaps.ToListResponse(entity, _ids);

        listDto.ProbationStartDate.Should().Be(start);
        listDto.ProbationEndDate.Should().Be(end);
        listDto.ProbationOutcome.Should().Be("Extended");
    }
}
