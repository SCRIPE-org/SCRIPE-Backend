using System.Text.RegularExpressions;
using AstraFlow.Mapper;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Idempotency;
using Core.Application.Localization;
using FluentValidation;
using Hrms.Application.Abstractions;
using Hrms.Application.Common;
using Hrms.Application.DTOs;
using Hrms.Application.Mapping;
using Hrms.Domain.Entities;
using Hrms.Domain.Enums;
using Hrms.Domain.Interfaces;

namespace Hrms.Application.Commands.PersonalRecords;

public sealed record UpsertStaffPersonalRecordCommand(
    string StaffMemberId,
    UpsertStaffPersonalRecordRequest Request
)
    : ICommand<StaffPersonalRecordResponse>,
        IRequireFeature,
        IIdempotentCommand,
        IContainsSecretsInResponse
{
    public string RequiredFeatureName => "Hrms.Enabled";
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
}

public sealed class UpsertStaffPersonalRecordCommandValidator
    : AbstractValidator<UpsertStaffPersonalRecordCommand>
{
    public UpsertStaffPersonalRecordCommandValidator()
    {
        RuleFor(x => x.StaffMemberId).NotEmpty().WithMessage("Staff member ID is required.");

        When(
            x => !string.IsNullOrEmpty(x.Request.NationalId),
            () =>
            {
                RuleFor(x => x.Request.NationalId!)
                    .MaximumLength(50)
                    .WithMessage("National ID cannot exceed 50 characters.")
                    .Must(id => !string.IsNullOrWhiteSpace(id))
                    .WithMessage("National ID cannot be blank spaces.");

                When(
                    x => PersonalRecordMaskingHelper.IsMaskedPlaceholder(x.Request.NationalId),
                    () =>
                    {
                        RuleFor(x => x.Request.NationalId!)
                            .Must(PersonalRecordMaskingHelper.IsValidMaskedShape)
                            .WithMessage(
                                "Masked placeholder characters ('*') cannot be saved as National ID."
                            );
                    }
                );

                When(
                    x =>
                        !PersonalRecordMaskingHelper.IsMaskedPlaceholder(x.Request.NationalId)
                        && Core.Domain.Utilities.EgyptPhoneAndNationalIdValidator.IsEgyptianNationality(
                            x.Request.Nationality
                        ),
                    () =>
                    {
                        RuleFor(x => x.Request.NationalId!)
                            .Must(id =>
                                Core.Domain.Utilities.EgyptPhoneAndNationalIdValidator.IsValidEgyptianNationalId(
                                    id
                                )
                            )
                            .WithMessage(
                                "Invalid Egyptian National ID. Must be 14 digits with a valid century (2 or 3), calendar date of birth, and recognized governorate code."
                            );
                    }
                );
            }
        );

        When(
            x => PersonalRecordMaskingHelper.IsMaskedPlaceholder(x.Request.SocialInsuranceNumber),
            () =>
            {
                RuleFor(x => x.Request.SocialInsuranceNumber!)
                    .Must(PersonalRecordMaskingHelper.IsValidMaskedShape)
                    .WithMessage(
                        "Masked placeholder characters ('*') cannot be saved as Social Insurance Number."
                    );
            }
        );

        When(
            x => PersonalRecordMaskingHelper.IsMaskedPlaceholder(x.Request.TaxId),
            () =>
            {
                RuleFor(x => x.Request.TaxId!)
                    .Must(PersonalRecordMaskingHelper.IsValidMaskedShape)
                    .WithMessage("Masked placeholder characters ('*') cannot be saved as Tax ID.");
            }
        );

        When(
            x => PersonalRecordMaskingHelper.IsMaskedPlaceholder(x.Request.BankAccountNumber),
            () =>
            {
                RuleFor(x => x.Request.BankAccountNumber!)
                    .Must(PersonalRecordMaskingHelper.IsValidMaskedShape)
                    .WithMessage(
                        "Masked placeholder characters ('*') cannot be saved as Bank Account Number."
                    );
            }
        );

        When(
            x => PersonalRecordMaskingHelper.IsMaskedPlaceholder(x.Request.Iban),
            () =>
            {
                RuleFor(x => x.Request.Iban!)
                    .Must(PersonalRecordMaskingHelper.IsValidMaskedShape)
                    .WithMessage("Masked placeholder characters ('*') cannot be saved as IBAN.");
            }
        );

        When(
            x => !string.IsNullOrEmpty(x.Request.EmergencyContactPhone),
            () =>
            {
                RuleFor(x => x.Request.EmergencyContactPhone!)
                    .MaximumLength(50)
                    .Must(phone =>
                        Core.Domain.Utilities.EgyptPhoneAndNationalIdValidator.IsValidPhone(phone)
                    )
                    .WithMessage(
                        "Invalid emergency contact phone number. Egyptian mobiles must be 11 digits starting with 010, 011, 012, or 015 (or +201...); international numbers must use a valid country code."
                    );
            }
        );

        When(
            x => x.Request.DateOfBirth.HasValue,
            () =>
            {
                RuleFor(x => x.Request.DateOfBirth!.Value)
                    .LessThan(DateTime.UtcNow.Date)
                    .WithMessage("Date of birth must be in the past.");
            }
        );

        RuleFor(x => x.Request.DependentsCount)
            .GreaterThanOrEqualTo(0)
            .WithMessage("Dependents count cannot be negative.");

        When(
            x => !string.IsNullOrWhiteSpace(x.Request.MilitaryStatus),
            () =>
            {
                RuleFor(x => x.Request.MilitaryStatus!)
                    .Must(status => Enum.TryParse<MilitaryStatus>(status, true, out _))
                    .WithMessage("Invalid military status.");
            }
        );

        When(
            x => !string.IsNullOrWhiteSpace(x.Request.MedicalFitnessStatus),
            () =>
            {
                RuleFor(x => x.Request.MedicalFitnessStatus!)
                    .Must(status => Enum.TryParse<MedicalFitnessStatus>(status, true, out _))
                    .WithMessage("Invalid medical fitness status.");
            }
        );

        When(
            x => !string.IsNullOrWhiteSpace(x.Request.Iban),
            () =>
            {
                RuleFor(x => x.Request.Iban!)
                    .MaximumLength(34)
                    .WithMessage("IBAN cannot exceed 34 characters.");
            }
        );
    }
}

public sealed class UpsertStaffPersonalRecordCommandHandler
    : IRequestHandler<UpsertStaffPersonalRecordCommand, Result<StaffPersonalRecordResponse>>
{
    private readonly IStaffMemberRepository _staffRepository;
    private readonly IStaffPersonalRecordRepository _personalRecordRepository;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IHrmsUnitOfWork _unitOfWork;
    private readonly SecureIdMapper _ids;
    private readonly ICurrentUser _currentUser;

    public UpsertStaffPersonalRecordCommandHandler(
        IStaffMemberRepository staffRepository,
        IStaffPersonalRecordRepository personalRecordRepository,
        IIdEncryptionService idEncryption,
        IHrmsUnitOfWork unitOfWork,
        SecureIdMapper ids,
        ICurrentUser currentUser
    )
    {
        _staffRepository = staffRepository;
        _personalRecordRepository = personalRecordRepository;
        _idEncryption = idEncryption;
        _unitOfWork = unitOfWork;
        _ids = ids;
        _currentUser = currentUser;
    }

    public async Task<Result<StaffPersonalRecordResponse>> Handle(
        UpsertStaffPersonalRecordCommand command,
        CancellationToken ct
    )
    {
        var staffId = _idEncryption.TryDecrypt(command.StaffMemberId);
        if (!staffId.HasValue || staffId == Guid.Empty)
        {
            return Error.Validation("InvalidId", "Invalid staff member ID.");
        }

        var staff = await _staffRepository.GetByIdAsync(staffId.Value, ct);
        if (staff is null)
        {
            return Error.NotFound("StaffNotFound", "Staff member not found.");
        }

        if (_currentUser.TenantId.HasValue)
        {
            if (staff.TenantId != _currentUser.TenantId)
                return Error.Forbidden(
                    ErrorCodes.TenantAccessDenied,
                    "Cross-tenant access forbidden."
                );
        }
        else if (!_currentUser.IsSuperAdmin)
        {
            return Error.Forbidden(ErrorCodes.TenantAccessDenied, "Cross-tenant access forbidden.");
        }

        var req = command.Request;
        var canViewSensitive =
            _currentUser.IsSuperAdmin
            || _currentUser.HasPermission("personal-records.view-sensitive");
        var existing = await _personalRecordRepository.GetByStaffMemberIdAsync(staff.Id, ct);

        if (
            !PersonalRecordMaskingHelper.TryResolveSensitiveField(
                req.NationalId,
                existing?.NationalId,
                PersonalRecordMaskingHelper.MaskNationalId,
                canViewSensitive,
                "National ID",
                out var resolvedNationalId,
                out var nidError
            )
        )
        {
            return nidError!;
        }

        if (
            !PersonalRecordMaskingHelper.TryResolveSensitiveField(
                req.SocialInsuranceNumber,
                existing?.SocialInsuranceNumber,
                v => PersonalRecordMaskingHelper.MaskGeneric(v, visibleTail: 3),
                canViewSensitive,
                "Social Insurance Number",
                out var resolvedSocialInsurance,
                out var sinError
            )
        )
        {
            return sinError!;
        }

        if (
            !PersonalRecordMaskingHelper.TryResolveSensitiveField(
                req.TaxId,
                existing?.TaxId,
                v => PersonalRecordMaskingHelper.MaskGeneric(v, visibleTail: 3),
                canViewSensitive,
                "Tax ID",
                out var resolvedTaxId,
                out var taxError
            )
        )
        {
            return taxError!;
        }

        if (
            !PersonalRecordMaskingHelper.TryResolveSensitiveField(
                req.BankAccountNumber,
                existing?.BankAccountNumber,
                v => PersonalRecordMaskingHelper.MaskGeneric(v, visibleTail: 4),
                canViewSensitive,
                "Bank Account Number",
                out var resolvedBankAccount,
                out var bankError
            )
        )
        {
            return bankError!;
        }

        if (
            !PersonalRecordMaskingHelper.TryResolveSensitiveField(
                req.Iban,
                existing?.Iban,
                PersonalRecordMaskingHelper.MaskIban,
                canViewSensitive,
                "IBAN",
                out var resolvedIban,
                out var ibanError
            )
        )
        {
            return ibanError!;
        }

        var normalizedEmergencyPhone =
            Core.Domain.Utilities.EgyptPhoneAndNationalIdValidator.NormalizePhoneOrTrim(
                req.EmergencyContactPhone
            );

        if (resolvedNationalId != null && staff.TenantId.HasValue)
        {
            var duplicateNationalId = await _personalRecordRepository.ExistsByNationalIdAsync(
                staff.TenantId.Value,
                resolvedNationalId,
                excludeStaffMemberId: staff.Id,
                ct
            );
            if (duplicateNationalId)
            {
                return Error.Conflict(
                    "DuplicateNationalId",
                    "An employee with this National ID already exists in this organization."
                );
            }
        }

        MilitaryStatus militaryStatus = MilitaryStatus.NotApplicable;
        if (
            !string.IsNullOrWhiteSpace(req.MilitaryStatus)
            && Enum.TryParse<MilitaryStatus>(req.MilitaryStatus, true, out var parsedMil)
        )
        {
            militaryStatus = parsedMil;
        }

        MedicalFitnessStatus fitnessStatus = MedicalFitnessStatus.NotSpecified;
        if (
            !string.IsNullOrWhiteSpace(req.MedicalFitnessStatus)
            && Enum.TryParse<MedicalFitnessStatus>(
                req.MedicalFitnessStatus,
                true,
                out var parsedFit
            )
        )
        {
            fitnessStatus = parsedFit;
        }

        StaffPersonalRecord record;
        if (existing is null)
        {
            record = new StaffPersonalRecord
            {
                StaffMemberId = staff.Id,
                TenantId = staff.TenantId,
                DateOfBirth = req.DateOfBirth,
                Gender = req.Gender,
                Nationality = req.Nationality,
                MaritalStatus = req.MaritalStatus,
                MilitaryStatus = militaryStatus,
                NationalId = resolvedNationalId,
                SocialInsuranceNumber = resolvedSocialInsurance,
                TaxId = resolvedTaxId,
                EmergencyContactName = req.EmergencyContactName?.Trim(),
                EmergencyContactRelationship = req.EmergencyContactRelationship?.Trim(),
                EmergencyContactPhone = normalizedEmergencyPhone,
                DependentsCount = req.DependentsCount,
                BankName = req.BankName,
                BankAccountNumber = resolvedBankAccount,
                Iban = resolvedIban,
                SwiftCode = req.SwiftCode,
                MedicalFitnessStatus = fitnessStatus,
                MedicalCertificateExpiryDate = req.MedicalCertificateExpiryDate,
                MedicalRestrictions = req.MedicalRestrictions,
                Notes = req.Notes,
            };

            await _personalRecordRepository.AddAsync(record, ct);
        }
        else
        {
            record = existing;
            record.DateOfBirth = req.DateOfBirth;
            record.Gender = req.Gender;
            record.Nationality = req.Nationality;
            record.MaritalStatus = req.MaritalStatus;
            record.MilitaryStatus = militaryStatus;
            record.NationalId = resolvedNationalId;
            record.SocialInsuranceNumber = resolvedSocialInsurance;
            record.TaxId = resolvedTaxId;
            record.EmergencyContactName = req.EmergencyContactName?.Trim();
            record.EmergencyContactRelationship = req.EmergencyContactRelationship?.Trim();
            record.EmergencyContactPhone = normalizedEmergencyPhone;
            record.DependentsCount = req.DependentsCount;
            record.BankName = req.BankName;
            record.BankAccountNumber = resolvedBankAccount;
            record.Iban = resolvedIban;
            record.SwiftCode = req.SwiftCode;
            record.MedicalFitnessStatus = fitnessStatus;
            record.MedicalCertificateExpiryDate = req.MedicalCertificateExpiryDate;
            record.MedicalRestrictions = req.MedicalRestrictions;
            record.Notes = req.Notes;

            _personalRecordRepository.Update(record);
        }

        await _unitOfWork.SaveChangesAsync(ct);

        var dto = record.ToResponse(_ids);
        return Result.Success(PersonalRecordMaskingHelper.ApplyMasking(dto, canViewSensitive));
    }
}
