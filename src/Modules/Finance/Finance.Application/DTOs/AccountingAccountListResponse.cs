namespace Finance.Application.DTOs;

/// <summary>
      /// AccountingAccount list response DTO (used in paginated lists)
      /// </summary>
public sealed record AccountingAccountListResponse(
string Id,
string Code,
string NameEn,
string NameAr,
string LegalEntityId,
string? ParentAccountId,
int AccountType,
int NormalBalance,
bool IsPostable,
bool IsActive,
long RowVersion
);
