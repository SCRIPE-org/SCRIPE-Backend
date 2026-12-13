using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Caching;

namespace Finance.Application.Commands;

/// <summary>Creates a new fiscal accounting period under a legal entity.</summary>
public sealed record CreateAccountingPeriodCommand(
    string LegalEntityId,
    string Code,
    string NameEn,
    string NameAr,
    int FiscalYear,
    int PeriodNumber,
    DateOnly StartDate,
    DateOnly EndDate
) : ICommand<string>, IInvalidatesCache, IRequireFeature
{
    public string RequiredFeatureName => "Finance.Enabled";
    public string[] CachePrefixesToInvalidate => ["AccountingPeriods:"];
}

/// <summary>Updates metadata or dates of an open accounting period.</summary>
public sealed record UpdateAccountingPeriodCommand(
    string Id,
    string Code,
    string NameEn,
    string NameAr,
    int FiscalYear,
    int PeriodNumber,
    DateOnly StartDate,
    DateOnly EndDate,
    long RowVersion = 0
) : ICommand, IInvalidatesCache, IRequireFeature
{
    public string RequiredFeatureName => "Finance.Enabled";
    public string[] CachePrefixesToInvalidate => ["AccountingPeriods:"];
}

/// <summary>Closes an open accounting period.</summary>
public sealed record CloseAccountingPeriodCommand(string Id, long? RowVersion = null)
    : ICommand,
        IInvalidatesCache,
        IRequireFeature
{
    public string RequiredFeatureName => "Finance.Enabled";
    public string[] CachePrefixesToInvalidate => ["AccountingPeriods:"];
}

/// <summary>Reopens a closed accounting period.</summary>
public sealed record ReopenAccountingPeriodCommand(string Id, long? RowVersion = null)
    : ICommand,
        IInvalidatesCache,
        IRequireFeature
{
    public string RequiredFeatureName => "Finance.Enabled";
    public string[] CachePrefixesToInvalidate => ["AccountingPeriods:"];
}

/// <summary>Permanently locks an open or closed accounting period.</summary>
public sealed record LockAccountingPeriodCommand(string Id, long? RowVersion = null)
    : ICommand,
        IInvalidatesCache,
        IRequireFeature
{
    public string RequiredFeatureName => "Finance.Enabled";
    public string[] CachePrefixesToInvalidate => ["AccountingPeriods:"];
}
