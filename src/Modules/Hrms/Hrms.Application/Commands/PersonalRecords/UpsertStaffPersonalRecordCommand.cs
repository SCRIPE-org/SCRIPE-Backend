using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Idempotency;
using FluentValidation;
using Hrms.Application.Common;
using Hrms.Application.DTOs;
using Hrms.Domain.Enums;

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
