using AstraFlow.Mediator;
using Core.Application.Common;
using Entitlements.Application.Abstractions;
using Entitlements.Domain.Entities;
using Entitlements.Domain.Interfaces;

namespace Entitlements.Application.Commands.SignupContent.UpdateSignupWelcomeContent;

/// <summary>
/// Executes the business operations for processing the <see cref="UpdateSignupWelcomeContent"/> command.
/// Integrates with atomic database tracking changes to validate rules, update records, and persist changes.
/// </summary>
public sealed class UpdateSignupWelcomeContentCommandHandler
    : IRequestHandler<UpdateSignupWelcomeContentCommand, Result>
{
    private readonly ISignupWelcomeContentRepository _repo;
    private readonly IEntitlementsUnitOfWork _unitOfWork;

    public UpdateSignupWelcomeContentCommandHandler(
        ISignupWelcomeContentRepository repo,
        IEntitlementsUnitOfWork unitOfWork
    )
    {
        _repo = repo;
        _unitOfWork = unitOfWork;
    }

    public async Task<Result> Handle(
        UpdateSignupWelcomeContentCommand request,
        CancellationToken ct
    )
    {
        var existing = await _repo.GetByKeyAsync("default", ct);

        if (existing is null)
        {
            // First-time create
            var content = new SignupWelcomeContent
            {
                Id = Guid.NewGuid(),
                Key = "default",
                HeadlineEn = request.HeadlineEn.Trim(),
                HeadlineAr = request.HeadlineAr.Trim(),
                SubcopyEn = request.SubcopyEn.Trim(),
                SubcopyAr = request.SubcopyAr.Trim(),
                CtaLabelEn = request.CtaLabelEn.Trim(),
                CtaLabelAr = request.CtaLabelAr.Trim(),
                TrustedByCount = request.TrustedByCount,
                TrustedByLabelEn = request.TrustedByLabelEn.Trim(),
                TrustedByLabelAr = request.TrustedByLabelAr.Trim(),
                IsSystem = false,
            };
            await _repo.AddAsync(content, ct);
        }
        else
        {
            existing.HeadlineEn = request.HeadlineEn.Trim();
            existing.HeadlineAr = request.HeadlineAr.Trim();
            existing.SubcopyEn = request.SubcopyEn.Trim();
            existing.SubcopyAr = request.SubcopyAr.Trim();
            existing.CtaLabelEn = request.CtaLabelEn.Trim();
            existing.CtaLabelAr = request.CtaLabelAr.Trim();
            existing.TrustedByCount = request.TrustedByCount;
            existing.TrustedByLabelEn = request.TrustedByLabelEn.Trim();
            existing.TrustedByLabelAr = request.TrustedByLabelAr.Trim();
        }

        await _unitOfWork.SaveChangesAsync(ct);
        return Result.Success();
    }
}
