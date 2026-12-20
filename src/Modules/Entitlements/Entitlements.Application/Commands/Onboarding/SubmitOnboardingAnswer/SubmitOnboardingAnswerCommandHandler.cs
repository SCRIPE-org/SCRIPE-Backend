using System.Text.Json;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.RowLevelSecurity;
using Core.Domain.RowLevelSecurity;
using Entitlements.Application.Abstractions;
using Entitlements.Domain.Interfaces;

namespace Entitlements.Application.Commands.Onboarding.SubmitOnboardingAnswer;

/// <summary>
/// Executes the business operations for processing the <see cref="SubmitOnboardingAnswer"/> command.
/// Integrates with atomic database tracking changes to validate rules, update records, and persist changes.
/// </summary>
public sealed class SubmitOnboardingAnswerCommandHandler
    : IRequestHandler<SubmitOnboardingAnswerCommand, Result>
{
    private readonly ISignupSessionAnswerRepository _answerRepository;
    private readonly IEntitlementsUnitOfWork _unitOfWork;
    private readonly ICurrentUser? _currentUser;
    private readonly IRlsElevationScope? _rlsElevation;

    public SubmitOnboardingAnswerCommandHandler(
        ISignupSessionAnswerRepository answerRepository,
        IEntitlementsUnitOfWork unitOfWork,
        ICurrentUser? currentUser = null,
        IRlsElevationScope? rlsElevation = null
    )
    {
        _answerRepository = answerRepository;
        _unitOfWork = unitOfWork;
        _currentUser = currentUser;
        _rlsElevation = rlsElevation;
    }

    public async Task<Result> Handle(SubmitOnboardingAnswerCommand request, CancellationToken ct)
    {
        // Basic JSON validity check before persisting
        try
        {
            JsonDocument.Parse(request.ValueJson);
        }
        catch
        {
            return Error.Validation("invalid_value_json", "ValueJson must be valid JSON.");
        }

        // SignupSessionAnswer is PlatformOnly under DB-RLS; elevate strictly for anonymous
        // pre-signup onboarding questionnaire submissions.
        using var rlsScope =
            _currentUser?.IsAuthenticated == true
                ? null
                : _rlsElevation?.Begin(
                    RlsElevationReason.PreAuthLookup,
                    "SubmitOnboardingAnswerCommandHandler.Handle"
                );

        await _answerRepository.UpsertAnswerAsync(
            request.SessionRef,
            request.QuestionKey,
            request.ValueJson,
            DateTime.UtcNow,
            ct
        );

        await _unitOfWork.SaveChangesAsync(ct);
        return Result.Success();
    }
}
