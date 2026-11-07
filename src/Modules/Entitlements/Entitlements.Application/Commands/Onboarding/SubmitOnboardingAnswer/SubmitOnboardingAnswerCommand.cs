using AstraFlow.Mediator;
using Core.Application.Common;
using Core.Application.Idempotency;

namespace Entitlements.Application.Commands.Onboarding.SubmitOnboardingAnswer;

/// <summary>
/// Persists a single onboarding answer for resume and lead-analytics purposes.
/// Idempotent — calling twice with the same session+key updates the answer in place.
/// </summary>
public sealed record SubmitOnboardingAnswerCommand(
    /// <summary>Session reference string (from signup wizard state, not a DB FK).</summary>
    string SessionRef,

    /// <summary>The stable question Key slug (e.g. "industry", "team_size").</summary>
    string QuestionKey,

    /// <summary>JSON array of selected option Values, e.g. ["51-200"] or ["compliance","erp"].</summary>
    string ValueJson
) : ICommand, IIdempotentCommand
{
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
}
