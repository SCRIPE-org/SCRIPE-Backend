using AstraFlow.Assertions;
using AstraFlow.Mapper;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Domain.Utilities;
using Core.Infrastructure.Database;
using Hrms.Application.Abstractions;
using Hrms.Application.Commands;
using Hrms.Application.Commands.PersonalRecords;
using Hrms.Application.Commands.Recruitment;
using Hrms.Application.Common;
using Hrms.Application.DTOs;
using Hrms.Domain.Entities;
using Hrms.Domain.Interfaces;
using Hrms.Infrastructure.Persistence;
using Hrms.Infrastructure.Persistence.Repositories;
using Microsoft.EntityFrameworkCore;
using NSubstitute;
using Xunit;

namespace Hrms.Application.Tests.Commands;

public sealed class EgyptPhoneAndNationalIdValidatorTests
{
    [Theory]
    [InlineData("01012345678", "+201012345678")]
    [InlineData("01112345678", "+201112345678")]
    [InlineData("01212345678", "+201212345678")]
    [InlineData("01512345678", "+201512345678")]
    [InlineData("+201012345678", "+201012345678")]
    [InlineData("+20 10 1234 5678", "+201012345678")]
    [InlineData("00201012345678", "+201012345678")]
    [InlineData("+20 010 1234 5678", "+201012345678")]
    [InlineData("0225551234", "+20225551234")]
    [InlineData("+20225551234", "+20225551234")]
    [InlineData("+447911123456", "+447911123456")]
    [InlineData("+966501234567", "+966501234567")]
    [InlineData("+14155552671", "+14155552671")]
    public void ValidateAndNormalizePhone_ValidInputs_ShouldPassAndNormalize(
        string input,
        string expectedNormalized
    )
    {
        var result = EgyptPhoneAndNationalIdValidator.ValidateAndNormalizePhone(input);
        result.IsValid.Should().BeTrue($"'{input}' should be valid");
        result.Normalized.Should().Be(expectedNormalized);
    }

    [Theory]
    [InlineData("   ")]
    [InlineData("0101234567")] // 10 digits
    [InlineData("010123456789")] // 12 digits
    [InlineData("+20101234567")] // 10 national digits
    [InlineData("+2010123456789")] // 12 national digits
    [InlineData("01312345678")] // Invalid EG prefix 013
    [InlineData("01412345678")] // Invalid EG prefix 014
    [InlineData("01612345678")] // Invalid EG prefix 016
    [InlineData("01912345678")] // Invalid EG prefix 019
    [InlineData("+201912345678")] // Invalid EG prefix via +20
    [InlineData("010abc45678")] // Letters
    [InlineData("12345")] // Too short
    [InlineData("+20001012345678")] // Double trunk 0
    [InlineData("010-1234+5678")] // Mid '+'
    public void ValidateAndNormalizePhone_InvalidInputs_ShouldFail(string input)
    {
        var result = EgyptPhoneAndNationalIdValidator.ValidateAndNormalizePhone(input);
        result.IsValid.Should().BeFalse($"'{input}' must be rejected");
    }

    [Theory]
    [InlineData("29005150101234")] // 1990-05-15 Cairo
    [InlineData("28802290201235")] // 1988-02-29 leap year Alexandria
    [InlineData("30112318800019")] // 2001-12-31 Abroad
    public void ValidateEgyptianNationalId_ValidIds_ShouldPass(string nationalId)
    {
        var res = EgyptPhoneAndNationalIdValidator.ValidateEgyptianNationalId(
            nationalId,
            new DateTime(2026, 11, 26)
        );
        res.IsValid.Should().BeTrue();
    }

    [Theory]
    [InlineData("19005150101234")] // Invalid century '1'
    [InlineData("40005150101234")] // Invalid century '4'
    [InlineData("29002300101234")] // Impossible Feb 30
    [InlineData("29102290101234")] // Impossible Feb 29 non-leap 1991
    [InlineData("29013010101234")] // Month 13
    [InlineData("29000150101234")] // Month 00
    [InlineData("29005000101234")] // Day 00
    [InlineData("29005159901234")] // Unrecognized governorate 99
    [InlineData("29005150001234")] // Unrecognized governorate 00
    [InlineData("39901010101234")] // Future DOB 2099
    [InlineData("2900515010123A")] // Contains letter
    [InlineData("2900515010123")] // 13 digits
    [InlineData("290051501012345")] // 15 digits
    public void ValidateEgyptianNationalId_InvalidIds_ShouldFail(string nationalId)
    {
        var res = EgyptPhoneAndNationalIdValidator.ValidateEgyptianNationalId(
            nationalId,
            new DateTime(2026, 11, 26)
        );
        res.IsValid.Should().BeFalse($"'{nationalId}' must be rejected");
    }

    [Fact]
    public void UpsertPersonalRecordValidator_NonEgyptianNationality_ShouldNotApplyEgyptianNationalIdRules()
    {
        var validator = new UpsertStaffPersonalRecordCommandValidator();
        var req = new UpsertStaffPersonalRecordRequest(
            null,
            null,
            "British",
            null,
            null,
            "00123456789012", // 14 digits with leading zeros, not matching EG century/gov rules
            null,
            null,
            null,
            null,
            "+447911123456",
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

        var result = validator.Validate(new UpsertStaffPersonalRecordCommand("enc-1", req));
        result.IsValid.Should().BeTrue();
    }

    [Fact]
    public void UpsertPersonalRecordValidator_InvalidEmergencyPhone_ShouldFail()
    {
        var validator = new UpsertStaffPersonalRecordCommandValidator();
        var req = new UpsertStaffPersonalRecordRequest(
            null,
            null,
            "Egyptian",
            null,
            null,
            "29005150101234",
            null,
            null,
            "Ali",
            "Brother",
            "01912345678",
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

        var result = validator.Validate(new UpsertStaffPersonalRecordCommand("enc-1", req));
        result.IsValid.Should().BeFalse();
        result.Errors.Should().Contain(e => e.PropertyName.Contains("EmergencyContactPhone"));
    }

    [Fact]
    public async Task UpsertPersonalRecordHandler_DuplicateNationalIdWithinSameTenant_ShouldReturnConflict()
    {
        var tenantId = Guid.NewGuid();
        var staffId = Guid.NewGuid();
        var staffRepo = Substitute.For<IStaffMemberRepository>();
        staffRepo
            .GetByIdAsync(staffId, Arg.Any<CancellationToken>())
            .Returns(new StaffMember { Id = staffId, TenantId = tenantId });

        var personalRepo = Substitute.For<IStaffPersonalRecordRepository>();
        personalRepo
            .ExistsByNationalIdAsync(
                tenantId,
                "29005150101234",
                staffId,
                Arg.Any<CancellationToken>()
            )
            .Returns(true);

        var enc = Substitute.For<IIdEncryptionService>();
        enc.TryDecrypt("enc-staff").Returns(staffId);

        var user = Substitute.For<ICurrentUser>();
        user.TenantId.Returns(tenantId);
        var scopeResolver = Substitute.For<IOperationalScopeAccessResolver>();
        scopeResolver
            .HasTenantWideScopeAsync(
                tenantId,
                "branches.scope-override",
                Arg.Any<CancellationToken>()
            )
            .Returns(true);

        var handler = new UpsertStaffPersonalRecordCommandHandler(
            staffRepo,
            personalRepo,
            enc,
            Substitute.For<IHrmsUnitOfWork>(),
            new AstraFlow.Mapper.SecureIdMapper(new AstraFlow.Testing.TestSecureIdCodec()),
            user,
            scopeResolver
        );

        var req = new UpsertStaffPersonalRecordRequest(
            null,
            null,
            "Egyptian",
            null,
            null,
            "29005150101234",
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

        var res = await handler.Handle(
            new UpsertStaffPersonalRecordCommand("enc-staff", req),
            CancellationToken.None
        );
        res.IsSuccess.Should().BeFalse();
        res.Error.Code.Should().Be("DuplicateNationalId");
    }

    [Fact]
    public void CreateStaffMemberAndCandidateValidators_InvalidEgyptMobile_ShouldFail()
    {
        var staffValidator = new CreateStaffMemberCommandValidator();
        staffValidator
            .Validate(
                new CreateStaffMemberCommand(
                    null,
                    "Ahmed",
                    "Ali",
                    Email: null,
                    Phone: "01912345678"
                )
            )
            .IsValid.Should()
            .BeFalse();
        staffValidator
            .Validate(
                new CreateStaffMemberCommand(
                    null,
                    "Ahmed",
                    "Ali",
                    Email: null,
                    Phone: "01012345678"
                )
            )
            .IsValid.Should()
            .BeTrue();
        staffValidator
            .Validate(
                new CreateStaffMemberCommand(
                    null,
                    "John",
                    "Doe",
                    Email: null,
                    Phone: "+447911123456"
                )
            )
            .IsValid.Should()
            .BeTrue();

        var candValidator = new CreateCandidateCommandValidator();
        candValidator
            .Validate(new CreateCandidateCommand("Sara", Phone: "0101234567"))
            .IsValid.Should()
            .BeFalse();
        candValidator
            .Validate(new CreateCandidateCommand("Sara", Phone: "+201512345678"))
            .IsValid.Should()
            .BeTrue();
    }

    [Fact]
    public void GetEquivalentPhoneCandidates_EgyptianAndInternational_ReturnsExpectedVariants()
    {
        var egCandidates = EgyptPhoneAndNationalIdValidator.GetEquivalentPhoneCandidates(
            "01112345678"
        );
        egCandidates.Should().Contain("+201112345678");
        egCandidates.Should().Contain("01112345678");
        egCandidates.Should().Contain("00201112345678");
        egCandidates.Should().Contain("+2001112345678");
        egCandidates.Should().Contain("201112345678");

        var intlCandidates = EgyptPhoneAndNationalIdValidator.GetEquivalentPhoneCandidates(
            "+971501112201"
        );
        intlCandidates.Should().BeEquivalentTo(new[] { "+971501112201" });

        EgyptPhoneAndNationalIdValidator.GetEquivalentPhoneCandidates("   ").Should().BeEmpty();
        EgyptPhoneAndNationalIdValidator.GetEquivalentPhoneCandidates(null).Should().BeEmpty();
    }

    [Theory]
    [InlineData("+201112345678", "01112345678")]
    [InlineData("+201112345678", "00201112345678")]
    [InlineData("+201112345678", "+2001112345678")]
    [InlineData("+201112345678", "+201112345678")]
    [InlineData("01112345678", "+201112345678")]
    public async Task StaffMemberRepository_ExistsByPhoneAsync_DetectsDuplicatesAcrossFormats(
        string storedPhone,
        string queriedPhone
    )
    {
        var tenantId = Guid.NewGuid();
        var otherTenantId = Guid.NewGuid();
        var tenantUser = Substitute.For<ICurrentUser>();
        tenantUser.TenantId.Returns(tenantId);

        var options = new DbContextOptionsBuilder<PostgreSqlHrmsDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;
        using var context = new PostgreSqlHrmsDbContext(
            options,
            new DatabaseOptions { Provider = "PostgreSql" },
            tenantUser
        );

        var existing = new StaffMember
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            EmployeeCode = "EMP-000101",
            FirstName = "Omar",
            LastName = "Ali",
            Phone = storedPhone,
            IsActive = true,
            IsDeleted = false,
        };
        var deletedSamePhone = new StaffMember
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            EmployeeCode = "EMP-000102",
            FirstName = "Deleted",
            LastName = "User",
            Phone = storedPhone,
            IsActive = false,
            IsDeleted = true,
        };
        await context.StaffMembers.AddRangeAsync(existing, deletedSamePhone);
        await context.SaveChangesAsync();

        var repo = new StaffMemberRepository(context);

        (await repo.ExistsByPhoneAsync(tenantId, queriedPhone)).Should().BeTrue();
        (await repo.ExistsByPhoneAsync(tenantId, queriedPhone, existing.Id)).Should().BeFalse();
        (await repo.ExistsByPhoneAsync(otherTenantId, queriedPhone)).Should().BeFalse();
    }

    [Theory]
    [InlineData("01112345678")]
    [InlineData("+2001112345678")]
    public async Task CreateStaffMemberCommandHandler_NormalizesEgyptianPhoneToCanonicalE164(
        string inputPhone
    )
    {
        var tenantId = Guid.NewGuid();
        var repo = Substitute.For<IStaffMemberRepository>();
        var enc = Substitute.For<IIdEncryptionService>();
        enc.Encrypt(Arg.Any<Guid>()).Returns("enc-new");
        repo.GetNextEmployeeCodeAsync(tenantId, Arg.Any<CancellationToken>())
            .Returns("EMP-000010");
        repo.ExistsByPhoneAsync(tenantId, "+201112345678", null, Arg.Any<CancellationToken>())
            .Returns(false);

        StaffMember? captured = null;
        await repo.AddAsync(
            Arg.Do<StaffMember>(s => captured = s),
            Arg.Any<CancellationToken>()
        );

        var user = Substitute.For<ICurrentUser>();
        user.TenantId.Returns(tenantId);
        var fc = Substitute.For<IFeatureChecker>();
        fc.GetLimitAsync(tenantId, "Hrms.Staff.MaxPerTenant", Arg.Any<CancellationToken>())
            .Returns(-1);
        var scope = Substitute.For<IOperationalScopeAccessResolver>();
        scope
            .HasTenantWideScopeAsync(
                tenantId,
                "branches.scope-override",
                Arg.Any<CancellationToken>()
            )
            .Returns(true);

        var handler = new CreateStaffMemberCommandHandler(
            repo,
            enc,
            Substitute.For<IHrmsUnitOfWork>(),
            Substitute.For<IAdminReader>(),
            Substitute.For<ICustomerAccountReader>(),
            Substitute.For<IBranchReader>(),
            Substitute.For<IDepartmentReader>(),
            Substitute.For<IJobDefinitionRepository>(),
            Substitute.For<IJobGradeRepository>(),
            Substitute.For<ILocalizer>(),
            user,
            fc,
            scopeResolver: scope
        );

        var res = await handler.Handle(
            new CreateStaffMemberCommand(
                null,
                "Mona",
                "Hassan",
                Email: null,
                Phone: inputPhone,
                IsActive: true
            ),
            CancellationToken.None
        );

        res.IsSuccess.Should().BeTrue();
        captured.Should().NotBeNull();
        captured!.Phone.Should().Be("+201112345678");
    }

    [Fact]
    public async Task CreateStaffMemberCommandHandler_RejectsDuplicateEgyptianPhoneInLocalFormat()
    {
        var tenantId = Guid.NewGuid();
        var repo = Substitute.For<IStaffMemberRepository>();
        repo.GetNextEmployeeCodeAsync(tenantId, Arg.Any<CancellationToken>())
            .Returns("EMP-000011");
        repo.ExistsByPhoneAsync(tenantId, "+201112345678", null, Arg.Any<CancellationToken>())
            .Returns(true);

        var user = Substitute.For<ICurrentUser>();
        user.TenantId.Returns(tenantId);
        var fc = Substitute.For<IFeatureChecker>();
        fc.GetLimitAsync(tenantId, "Hrms.Staff.MaxPerTenant", Arg.Any<CancellationToken>())
            .Returns(-1);
        var scope = Substitute.For<IOperationalScopeAccessResolver>();
        scope
            .HasTenantWideScopeAsync(
                tenantId,
                "branches.scope-override",
                Arg.Any<CancellationToken>()
            )
            .Returns(true);

        var handler = new CreateStaffMemberCommandHandler(
            repo,
            Substitute.For<IIdEncryptionService>(),
            Substitute.For<IHrmsUnitOfWork>(),
            Substitute.For<IAdminReader>(),
            Substitute.For<ICustomerAccountReader>(),
            Substitute.For<IBranchReader>(),
            Substitute.For<IDepartmentReader>(),
            Substitute.For<IJobDefinitionRepository>(),
            Substitute.For<IJobGradeRepository>(),
            Substitute.For<ILocalizer>(),
            user,
            fc,
            scopeResolver: scope
        );

        var res = await handler.Handle(
            new CreateStaffMemberCommand(
                null,
                "Mona",
                "Hassan",
                Email: null,
                Phone: "01112345678",
                IsActive: true
            ),
            CancellationToken.None
        );

        res.IsFailure.Should().BeTrue();
        res.Error.Code.Should().Be(ErrorCodes.AlreadyExists);
    }

    [Theory]
    [InlineData("01112345678")]
    [InlineData("+2001112345678")]
    public async Task UpdateStaffMemberCommandHandler_NormalizesEgyptianPhoneToCanonicalE164(
        string inputPhone
    )
    {
        var tenantId = Guid.NewGuid();
        var staffId = Guid.NewGuid();
        var existing = new StaffMember
        {
            Id = staffId,
            TenantId = tenantId,
            EmployeeCode = "EMP-000012",
            FirstName = "Nader",
            LastName = "Sami",
            Phone = "+201000000001",
            IsActive = true,
        };

        var repo = Substitute.For<IStaffMemberRepository>();
        repo.GetByIdAsync(staffId, Arg.Any<CancellationToken>()).Returns(existing);
        repo.ExistsByPhoneAsync(
                tenantId,
                "+201112345678",
                staffId,
                Arg.Any<CancellationToken>()
            )
            .Returns(false);

        var enc = Substitute.For<IIdEncryptionService>();
        enc.TryDecrypt("enc-staff").Returns(staffId);

        var user = Substitute.For<ICurrentUser>();
        user.TenantId.Returns(tenantId);
        var scope = Substitute.For<IOperationalScopeAccessResolver>();
        scope
            .HasTenantWideScopeAsync(
                tenantId,
                "branches.scope-override",
                Arg.Any<CancellationToken>()
            )
            .Returns(true);

        var handler = new UpdateStaffMemberCommandHandler(
            repo,
            enc,
            Substitute.For<IHrmsUnitOfWork>(),
            Substitute.For<IAdminReader>(),
            Substitute.For<ICustomerAccountReader>(),
            Substitute.For<IBranchReader>(),
            Substitute.For<IDepartmentReader>(),
            Substitute.For<IJobDefinitionRepository>(),
            Substitute.For<IJobGradeRepository>(),
            Substitute.For<ILocalizer>(),
            user,
            scopeResolver: scope
        );

        var res = await handler.Handle(
            new UpdateStaffMemberCommand(
                "enc-staff",
                null,
                "Nader",
                "Sami",
                Email: null,
                Phone: inputPhone,
                IsActive: true
            ),
            CancellationToken.None
        );

        res.IsSuccess.Should().BeTrue();
        existing.Phone.Should().Be("+201112345678");
    }
}
