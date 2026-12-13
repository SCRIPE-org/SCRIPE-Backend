using System.ComponentModel.DataAnnotations;

namespace Finance.Application.DTOs;

/// <summary>
/// Create accountingAccount request DTO
/// </summary>
public sealed class CreateAccountingAccountRequest
{
    [Required]
    public string Code { get; set; } = null!;

    [Required]
    public string NameEn { get; set; } = null!;

    [Required]
    public string NameAr { get; set; } = null!;

    [Required]
    public string LegalEntityId { get; set; } = null!;

    public string? ParentAccountId { get; set; }

    [Required]
    public int AccountType { get; set; }

    [Required]
    public int NormalBalance { get; set; }

    public bool IsPostable { get; set; }

}
