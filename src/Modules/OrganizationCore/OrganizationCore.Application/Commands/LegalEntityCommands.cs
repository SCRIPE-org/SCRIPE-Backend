using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Caching;

namespace OrganizationCore.Application.Commands;

/// <summary>
/// Create a new legalEntity
/// </summary>
public sealed record CreateLegalEntityCommand(
string Name,
string? RegistrationNumber,
string Country,
string? DefaultTimeZone
) : ICommand<string>, IInvalidatesCache, IRequireFeature
{
    public string RequiredFeatureName => "OrganizationCore.Enabled";
    public string[] CachePrefixesToInvalidate => ["LegalEntities:"];
}

/// <summary>
/// Update an existing legalEntity
/// </summary>
public sealed record UpdateLegalEntityCommand(
    string Id,
    string Name,
    string? RegistrationNumber,
    string Country,
    string? DefaultTimeZone
) : ICommand, IInvalidatesCache, IRequireFeature
{
    public string RequiredFeatureName => "OrganizationCore.Enabled";
    public string[] CachePrefixesToInvalidate => ["LegalEntities:"];
}

/// <summary>
/// Delete a legalEntity (soft delete)
/// </summary>
public sealed record DeleteLegalEntityCommand(string Id) : ICommand, IInvalidatesCache, IRequireFeature
{
    public string RequiredFeatureName => "OrganizationCore.Enabled";
    public string[] CachePrefixesToInvalidate => ["LegalEntities:"];
}
