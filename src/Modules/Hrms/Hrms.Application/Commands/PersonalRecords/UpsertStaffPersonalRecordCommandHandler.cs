using AstraFlow.Mapper;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Hrms.Application.Abstractions;
using Hrms.Application.Common;
using Hrms.Application.DTOs;
using Hrms.Application.Mapping;
using Hrms.Application.Services;
using Hrms.Domain.Entities;
using Hrms.Domain.Enums;
using Hrms.Domain.Interfaces;

namespace Hrms.Application.Commands.PersonalRecords;

/// <summary>
/// Handler for <see cref="UpsertStaffPersonalRecordCommand"/> enforcing fail-closed branch scope
/// and field-level sensitivity controls.
/// </summary>
public sealed class UpsertStaffPersonalRecordCommandHandler
    : IRequestHandler<UpsertStaffPersonalRecordCommand, Result<StaffPersonalRecordResponse>>
{
    private readonly IStaffMemberRepository _staffRepository;
    private readonly IStaffPersonalRecordRepository _personalRecordRepository;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IHrmsUnitOfWork _unitOfWork;
    private readonly SecureIdMapper _ids;
    private readonly ICurrentUser _currentUser;
    private readonly IOperationalScopeAccessResolver? _scopeResolver;

    public UpsertStaffPersonalRecordCommandHandler(
        IStaffMemberRepository staffRepository,
        IStaffPersonalRecordRepository personalRecordRepository,
        IIdEncryptionService idEncryption,
        IHrmsUnitOfWork unitOfWork,
        SecureIdMapper ids,
        ICurrentUser currentUser,
        IOperationalScopeAccessResolver? scopeResolver = null
    )
    {
        _staffRepository = staffRepository;
        _personalRecordRepository = personalRecordRepository;
        _idEncryption = idEncryption;
        _unitOfWork = unitOfWork;
        _ids = ids;
        _currentUser = currentUser;
        _scopeResolver = scopeResolver;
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
        if (staff is null || staff.IsDeleted)
        {
            return Error.NotFound("StaffNotFound", "Staff member not found.");
        }

        if (_currentUser.TenantId.HasValue)
        {
            var tenantError = HrmsBranchScopeHelper.VerifyTenantOwnership(
                _currentUser,
                staff.TenantId
            );
            if (tenantError is not null)
            {
                return Error.Forbidden(tenantError.Code, tenantError.Message);
            }
        }
        else if (!_currentUser.IsSuperAdmin || _currentUser.IsPersonalAccessToken)
        {
            return Error.Forbidden(ErrorCodes.TenantAccessDenied, "Cross-tenant access forbidden.");
        }

        if (
            !await HrmsBranchScopeHelper.CanAccessStaffBranchAsync(
                _scopeResolver,
                _currentUser,
                staff.HomeBranchId,
                ct,
                staff.TenantId
            )
        )
        {
            return Error.Forbidden(
                ErrorCodes.Forbidden,
                "Operational branch scope denies modifying this staff member's personal record."
            );
        }

        var req = command.Request;
        var canViewSensitive =
            _currentUser.IsSuperAdmin
            || _currentUser.HasPermission("personal-records.view-sensitive");
        var existing = await _personalRecordRepository.GetByStaffMemberIdAsync(staff.Id, ct);

        static bool IsExplicitClear(UpsertStaffPersonalRecordRequest r, string fieldName) =>
            r.ClearFields?.Contains(fieldName, StringComparer.OrdinalIgnoreCase) == true;

        if (
            !PersonalRecordMaskingHelper.TryResolveSensitiveField(
                req.NationalId,
                existing?.NationalId,
                PersonalRecordMaskingHelper.MaskNationalId,
                canViewSensitive,
                "National ID",
                out var resolvedNationalId,
                out var nidError,
                isFieldProvided: req.ProvidedFields.Contains(nameof(req.NationalId)),
                isExplicitClear: IsExplicitClear(req, nameof(req.NationalId))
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
                out var sinError,
                isFieldProvided: req.ProvidedFields.Contains(nameof(req.SocialInsuranceNumber)),
                isExplicitClear: IsExplicitClear(req, nameof(req.SocialInsuranceNumber))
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
                out var taxError,
                isFieldProvided: req.ProvidedFields.Contains(nameof(req.TaxId)),
                isExplicitClear: IsExplicitClear(req, nameof(req.TaxId))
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
                out var bankError,
                isFieldProvided: req.ProvidedFields.Contains(nameof(req.BankAccountNumber)),
                isExplicitClear: IsExplicitClear(req, nameof(req.BankAccountNumber))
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
                out var ibanError,
                isFieldProvided: req.ProvidedFields.Contains(nameof(req.Iban)),
                isExplicitClear: IsExplicitClear(req, nameof(req.Iban))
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

        var militaryStatus =
            !string.IsNullOrWhiteSpace(req.MilitaryStatus)
            && Enum.TryParse<MilitaryStatus>(req.MilitaryStatus, true, out var parsedMil)
                ? parsedMil
                : MilitaryStatus.NotApplicable;

        var fitnessStatus =
            !string.IsNullOrWhiteSpace(req.MedicalFitnessStatus)
            && Enum.TryParse<MedicalFitnessStatus>(
                req.MedicalFitnessStatus,
                true,
                out var parsedFit
            )
                ? parsedFit
                : MedicalFitnessStatus.NotSpecified;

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
            if (req.ProvidedFields.Contains(nameof(req.DateOfBirth)))
                record.DateOfBirth = req.DateOfBirth;
            if (req.ProvidedFields.Contains(nameof(req.Gender)))
                record.Gender = req.Gender;
            if (req.ProvidedFields.Contains(nameof(req.Nationality)))
                record.Nationality = req.Nationality;
            if (req.ProvidedFields.Contains(nameof(req.MaritalStatus)))
                record.MaritalStatus = req.MaritalStatus;
            if (req.ProvidedFields.Contains(nameof(req.MilitaryStatus)))
                record.MilitaryStatus = militaryStatus;
            record.NationalId = resolvedNationalId;
            record.SocialInsuranceNumber = resolvedSocialInsurance;
            record.TaxId = resolvedTaxId;
            if (req.ProvidedFields.Contains(nameof(req.EmergencyContactName)))
                record.EmergencyContactName = req.EmergencyContactName?.Trim();
            if (req.ProvidedFields.Contains(nameof(req.EmergencyContactRelationship)))
                record.EmergencyContactRelationship = req.EmergencyContactRelationship?.Trim();
            if (req.ProvidedFields.Contains(nameof(req.EmergencyContactPhone)))
                record.EmergencyContactPhone = normalizedEmergencyPhone;
            if (req.ProvidedFields.Contains(nameof(req.DependentsCount)))
                record.DependentsCount = req.DependentsCount;
            if (req.ProvidedFields.Contains(nameof(req.BankName)))
                record.BankName = req.BankName;
            record.BankAccountNumber = resolvedBankAccount;
            record.Iban = resolvedIban;
            if (req.ProvidedFields.Contains(nameof(req.SwiftCode)))
                record.SwiftCode = req.SwiftCode;
            if (req.ProvidedFields.Contains(nameof(req.MedicalFitnessStatus)))
                record.MedicalFitnessStatus = fitnessStatus;
            if (req.ProvidedFields.Contains(nameof(req.MedicalCertificateExpiryDate)))
                record.MedicalCertificateExpiryDate = req.MedicalCertificateExpiryDate;
            if (req.ProvidedFields.Contains(nameof(req.MedicalRestrictions)))
                record.MedicalRestrictions = req.MedicalRestrictions;
            if (req.ProvidedFields.Contains(nameof(req.Notes)))
                record.Notes = req.Notes;

            _personalRecordRepository.Update(record);
        }

        await _unitOfWork.SaveChangesAsync(ct);

        var dto = record.ToResponse(_ids);
        return Result.Success(PersonalRecordMaskingHelper.ApplyMasking(dto, canViewSensitive));
    }
}
