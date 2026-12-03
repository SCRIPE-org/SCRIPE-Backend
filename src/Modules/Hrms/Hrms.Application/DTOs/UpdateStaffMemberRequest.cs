using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;

namespace Hrms.Application.DTOs;

/// <summary>
/// Update staffMember (Employee Profile edit) request DTO.
/// Contract:
/// - Omitted fields (absent from JSON payload) preserve existing persisted values via <see cref="ProvidedFields"/>.
/// - Explicitly supplied <c>null</c> / <c>""</c> / <c>[]</c> or entries in <see cref="ClearFields"/> clear nullable fields
///   (including <c>Email = null</c>, subject to FLS restrictions).
/// </summary>
public sealed class UpdateStaffMemberRequest
{
    private readonly HashSet<string> _providedFields = new(StringComparer.OrdinalIgnoreCase);

    private string? _fullName;
    private string? _firstName;
    private string? _lastName;
    private string? _employeeCode;
    private string? _email;
    private string? _phone;
    private string? _jobTitle;
    private DateTime? _hireDate;
    private string? _homeBranchId;
    private string? _primaryDepartmentId;
    private List<string>? _additionalDepartmentIds;
    private string? _jobDefinitionId;
    private string? _jobGradeId;
    private string? _directManagerId;
    private string? _identityUserId;
    private bool? _isActive;
    private string? _status;

    [MaxLength(300)]
    public string? FullName
    {
        get => _fullName;
        set
        {
            _fullName = value;
            _providedFields.Add(nameof(FullName));
        }
    }

    [MaxLength(200)]
    public string? FirstName
    {
        get => _firstName;
        set
        {
            _firstName = value;
            _providedFields.Add(nameof(FirstName));
        }
    }

    [MaxLength(200)]
    public string? LastName
    {
        get => _lastName;
        set
        {
            _lastName = value;
            _providedFields.Add(nameof(LastName));
        }
    }

    [MaxLength(50)]
    public string? EmployeeCode
    {
        get => _employeeCode;
        set
        {
            _employeeCode = value;
            _providedFields.Add(nameof(EmployeeCode));
        }
    }

    [MaxLength(320)]
    public string? Email
    {
        get => _email;
        set
        {
            _email = value;
            _providedFields.Add(nameof(Email));
        }
    }

    [MaxLength(50)]
    public string? Phone
    {
        get => _phone;
        set
        {
            _phone = value;
            _providedFields.Add(nameof(Phone));
        }
    }

    [MaxLength(200)]
    public string? JobTitle
    {
        get => _jobTitle;
        set
        {
            _jobTitle = value;
            _providedFields.Add(nameof(JobTitle));
        }
    }

    public DateTime? HireDate
    {
        get => _hireDate;
        set
        {
            _hireDate = value;
            _providedFields.Add(nameof(HireDate));
        }
    }

    public string? HomeBranchId
    {
        get => _homeBranchId;
        set
        {
            _homeBranchId = value;
            _providedFields.Add(nameof(HomeBranchId));
        }
    }

    public string? PrimaryDepartmentId
    {
        get => _primaryDepartmentId;
        set
        {
            _primaryDepartmentId = value;
            _providedFields.Add(nameof(PrimaryDepartmentId));
        }
    }

    public List<string>? AdditionalDepartmentIds
    {
        get => _additionalDepartmentIds;
        set
        {
            _additionalDepartmentIds = value;
            _providedFields.Add(nameof(AdditionalDepartmentIds));
        }
    }

    public string? JobDefinitionId
    {
        get => _jobDefinitionId;
        set
        {
            _jobDefinitionId = value;
            _providedFields.Add(nameof(JobDefinitionId));
        }
    }

    public string? JobGradeId
    {
        get => _jobGradeId;
        set
        {
            _jobGradeId = value;
            _providedFields.Add(nameof(JobGradeId));
        }
    }

    public string? DirectManagerId
    {
        get => _directManagerId;
        set
        {
            _directManagerId = value;
            _providedFields.Add(nameof(DirectManagerId));
        }
    }

    public string? IdentityUserId
    {
        get => _identityUserId;
        set
        {
            _identityUserId = value;
            _providedFields.Add(nameof(IdentityUserId));
        }
    }

    public bool? IsActive
    {
        get => _isActive;
        set
        {
            _isActive = value;
            _providedFields.Add(nameof(IsActive));
        }
    }

    public string? Status
    {
        get => _status;
        set
        {
            _status = value;
            _providedFields.Add(nameof(Status));
        }
    }

    /// <summary>
    /// Optional explicit list of nullable fields to clear (e.g. "Email", "Phone", "PrimaryDepartmentId").
    /// </summary>
    public IReadOnlyList<string>? ClearFields { get; set; }

    /// <summary>
    /// Tracks which properties were present in the deserialized JSON body so omitted fields are preserved.
    /// </summary>
    [JsonIgnore]
    public IReadOnlySet<string> ProvidedFields => _providedFields;

    /// <summary>
    /// Concurrency token for optimistic concurrency control.
    /// </summary>
    public byte[]? RowVersion { get; set; }
}
