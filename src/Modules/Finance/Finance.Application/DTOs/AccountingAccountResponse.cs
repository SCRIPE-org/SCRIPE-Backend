namespace Finance.Application.DTOs;

/// <summary>
      /// AccountingAccount detail response DTO
      /// </summary>
public sealed record AccountingAccountResponse(
string Id,
string Code,
string NameEn,
string NameAr,
string LegalEntityId,
string? ParentAccountId,
int AccountType,
int NormalBalance,
bool IsPostable,
DateTime CreatedAt,
DateTime? ModifiedAt,
bool IsActive = true,
long RowVersion = 0
);
