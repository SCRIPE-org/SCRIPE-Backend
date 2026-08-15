using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Caching;

namespace Hrms.Application.Commands;

/// <summary>
/// Create a new certification
/// </summary>
public sealed record CreateCertificationCommand(
string StaffMemberId,
string Name,
string? Issuer,
DateTime IssuedOn,
DateTime? ExpiresOn
) : ICommand<string>, IInvalidatesCache, IRequireFeature
{
    public string RequiredFeatureName => "Hrms.Enabled";
    public string[] CachePrefixesToInvalidate => ["Certifications:"];
}

/// <summary>
/// Update an existing certification
/// </summary>
public sealed record UpdateCertificationCommand(
    string Id,
    string StaffMemberId,
    string Name,
    string? Issuer,
    DateTime IssuedOn,
    DateTime? ExpiresOn
) : ICommand, IInvalidatesCache, IRequireFeature
{
    public string RequiredFeatureName => "Hrms.Enabled";
    public string[] CachePrefixesToInvalidate => ["Certifications:"];
}

/// <summary>
/// Delete a certification (soft delete)
/// </summary>
public sealed record DeleteCertificationCommand(string Id) : ICommand, IInvalidatesCache, IRequireFeature
{
    public string RequiredFeatureName => "Hrms.Enabled";
    public string[] CachePrefixesToInvalidate => ["Certifications:"];
}
