using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Entitlements.Application.DTOs.Onboarding;
using Entitlements.Domain.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace Entitlements.Application.Queries.Onboarding.Questions.GetOnboardingQuestionById;

/// <summary>
/// Handler for retrieving the full details of a single OnboardingQuestion, including its answer options.
/// </summary>
public sealed class GetOnboardingQuestionByIdQueryHandler
    : IRequestHandler<GetOnboardingQuestionByIdQuery, Result<AdminOnboardingQuestionResponse>>
{
    private readonly IOnboardingQuestionRepository _questionRepo;
    private readonly IIdEncryptionService _idEncryption;
    private readonly ILocalizer _l;

    public GetOnboardingQuestionByIdQueryHandler(
        IOnboardingQuestionRepository questionRepo,
        IIdEncryptionService idEncryption,
        ILocalizer localizer
    )
    {
        _questionRepo = questionRepo;
        _idEncryption = idEncryption;
        _l = localizer;
    }

    public async Task<Result<AdminOnboardingQuestionResponse>> Handle(
        GetOnboardingQuestionByIdQuery request,
        CancellationToken ct
    )
    {
        // 1. Decrypt ID
        var decryptedId = _idEncryption.TryDecrypt(request.Id);
        if (decryptedId is null || decryptedId == Guid.Empty)
        {
            return Error.NotFound(
                ErrorCodes.InvalidId,
                _l["entity.invalidId", new { entity = _l.Entity("onboarding question") }]
            );
        }
        var id = decryptedId.Value;

        // 2. Load with options (no-tracking read)
        var entity = await _questionRepo
            .AsNoTracking()
            .Include(q => q.Options)
            .FirstOrDefaultAsync(q => q.Id == id && !q.IsDeleted, ct);

        if (entity is null)
        {
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("onboarding question"));
        }

        // 3. Map to response DTO
        var options = entity
            .Options.Where(o => !o.IsDeleted)
            .OrderBy(o => o.SortOrder)
            .Select(o => new AdminAnswerOptionResponse(
                Id: _idEncryption.Encrypt(o.Id),
                Value: o.Value,
                LabelEn: o.LabelEn,
                LabelAr: o.LabelAr,
                SublabelEn: o.SublabelEn,
                SublabelAr: o.SublabelAr,
                IconKey: o.IconKey,
                SortOrder: o.SortOrder,
                SignalWeight: o.SignalWeight,
                IsActive: o.IsActive
            ))
            .ToList();

        var response = new AdminOnboardingQuestionResponse(
            Id: _idEncryption.Encrypt(entity.Id),
            Key: entity.Key,
            EditionCategoryId: entity.EditionCategoryId.HasValue
                ? _idEncryption.Encrypt(entity.EditionCategoryId.Value)
                : null,
            QuestionType: entity.QuestionType.ToString(),
            MinSelections: entity.MinSelections,
            MaxSelections: entity.MaxSelections,
            IsRequired: entity.IsRequired,
            SortOrder: entity.SortOrder,
            DependsOnQuestionKey: entity.DependsOnQuestionKey,
            DependsOnAnswerValue: entity.DependsOnAnswerValue,
            LabelEn: entity.LabelEn,
            LabelAr: entity.LabelAr,
            HintEn: entity.HintEn,
            HintAr: entity.HintAr,
            IconKey: entity.IconKey,
            IsSystem: entity.IsSystem,
            IsActive: entity.IsActive,
            CreatedAt: entity.CreatedAt,
            ModifiedAt: entity.ModifiedAt,
            Options: options
        );

        return response;
    }
}
