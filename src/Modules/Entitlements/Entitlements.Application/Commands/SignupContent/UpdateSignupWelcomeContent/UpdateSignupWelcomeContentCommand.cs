using Core.Application.Caching;
using AstraFlow.Mediator;
using Core.Application.Common;

namespace Entitlements.Application.Commands.SignupContent.UpdateSignupWelcomeContent;

/// <summary>
/// Upserts the "default" welcome content row.
/// All fields are required (no partial update) to keep the screen consistent.
/// </summary>
public sealed record UpdateSignupWelcomeContentCommand(
    string HeadlineEn,
    string HeadlineAr,
    string SubcopyEn,
    string SubcopyAr,
    string CtaLabelEn,
    string CtaLabelAr,
    int TrustedByCount,
    string TrustedByLabelEn,
    string TrustedByLabelAr
) : ICommand, IInvalidatesCache
{
    public byte[]? RowVersion { get; set; }

    public string[] CachePrefixesToInvalidate => ["SignupWelcomeContent:"];
}
